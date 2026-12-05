using System.Text.Json;
using DepiGb.Shared;
using Prometheus;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Notification;

/// <summary>
/// Reads Inventory's stock-changed events from a durable queue. A message is acknowledged only after
/// its alert change commits. A failed message is retried up to Notification:MaxDeliveries times, then
/// moved to the dead-letter queue. Nothing here can touch Inventory's committed data.
/// </summary>
public sealed class EventConsumer(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<EventConsumer> logger)
    : BackgroundService
{
    public const string Exchange = "depi.events";
    public const string Queue = "notification.stock-changed";
    public const string DeadLetterExchange = "depi.events.dead-letter";
    public const string DeadLetterQueue = "notification.stock-changed.dead-letter";
    private const string AttemptsHeader = "x-attempts";

    private static readonly Counter Processed = Metrics.CreateCounter(
        "notification_events_processed_total", "Stock events handled, by outcome.", "result");
    private static readonly Counter Failures = Metrics.CreateCounter(
        "notification_event_failures_total", "Stock events that failed to process (each attempt).");
    private static readonly Counter Retries = Metrics.CreateCounter(
        "notification_event_retries_total", "Stock events queued for another attempt after a failure.");
    private static readonly Counter DeadLettered = Metrics.CreateCounter(
        "notification_events_dead_lettered_total", "Stock events sent to the dead-letter queue.");
    public static readonly Gauge ActiveAlerts = Metrics.CreateGauge(
        "notification_active_alerts", "Alerts waiting to be acknowledged.");

    private int MaxDeliveries => configuration.GetValue("Notification:MaxDeliveries", 5);
    private TimeSpan RetryDelay => TimeSpan.FromSeconds(configuration.GetValue("Notification:RetryDelaySeconds", 2));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:Host"] ?? throw new InvalidOperationException("Configure RabbitMq:Host for the Notification service."),
            Port = configuration.GetValue("RabbitMq:Port", 5672),
            UserName = configuration["RabbitMq:User"] ?? "guest",
            Password = configuration["RabbitMq:Password"] ?? "guest"
        };

        // Keep trying until the broker is reachable; the queue holds events meanwhile.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(factory, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "RabbitMQ connection failed; retrying in 5 seconds.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task ConsumeAsync(ConnectionFactory factory, CancellationToken stoppingToken)
    {
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        // Confirms make a retry copy count as queued only once the broker has it, before the original is acked.
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            stoppingToken);

        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: stoppingToken);
        await channel.ExchangeDeclareAsync(DeadLetterExchange, ExchangeType.Fanout, durable: true, cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
        await channel.QueueBindAsync(DeadLetterQueue, DeadLetterExchange, "", cancellationToken: stoppingToken);

        // The delivery limit is a backstop for redeliveries after a dropped connection; RabbitMQ 4 does not
        // count nack-requeues toward it, so HandleAsync counts failed attempts itself in the x-attempts header.
        await channel.QueueDeclareAsync(Queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-queue-type"] = "quorum",
                ["x-delivery-limit"] = MaxDeliveries,
                ["x-dead-letter-exchange"] = DeadLetterExchange
            }, cancellationToken: stoppingToken);
        await channel.QueueBindAsync(Queue, Exchange, EventTypes.StockChanged, cancellationToken: stoppingToken);
        await channel.BasicQosAsync(0, 1, false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, message) => HandleAsync(channel, message, stoppingToken);
        await channel.BasicConsumeAsync(Queue, autoAck: false, consumer, stoppingToken);
        logger.LogInformation("Consuming {Queue}.", Queue);

        var closed = new TaskCompletionSource();
        connection.ConnectionShutdownAsync += (_, _) => { closed.TrySetResult(); return Task.CompletedTask; };
        await closed.Task.WaitAsync(stoppingToken);
        throw new InvalidOperationException("RabbitMQ connection closed.");
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs message, CancellationToken ct)
    {
        EventEnvelope<StockChanged>? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<EventEnvelope<StockChanged>>(message.Body.Span);
        }
        catch (JsonException)
        {
            envelope = null;
        }
        if (envelope?.Payload is null)
        {
            // Retrying cannot fix an unreadable message, so it goes straight to the dead-letter queue.
            logger.LogError("Unreadable message {MessageId} sent to the dead-letter queue.", message.BasicProperties.MessageId);
            Failures.Inc();
            DeadLettered.Inc();
            await channel.BasicNackAsync(message.DeliveryTag, multiple: false, requeue: false, ct);
            return;
        }

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var alerts = scope.ServiceProvider.GetRequiredService<AlertService>();
            var result = await alerts.HandleStockChangedAsync(envelope, ct);
            ActiveAlerts.Set(await alerts.CountActiveAsync(ct));
            await channel.BasicAckAsync(message.DeliveryTag, multiple: false, ct);
            Processed.WithLabels(result.ToString()).Inc();
            logger.LogInformation("Event {EventId} for stock item {StockItemId}: {Result}.",
                envelope.EventId, envelope.Payload.StockItemId, result);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            Failures.Inc();
            var attempts = Attempts(message.BasicProperties) + 1;
            if (attempts >= MaxDeliveries)
            {
                logger.LogError(exception, "Event {EventId} failed {Attempts} times; sent to the dead-letter queue.", envelope.EventId, attempts);
                DeadLettered.Inc();
                await channel.BasicNackAsync(message.DeliveryTag, multiple: false, requeue: false, ct);
                return;
            }

            logger.LogWarning(exception, "Event {EventId} failed (attempt {Attempts} of {Max}); retrying.", envelope.EventId, attempts, MaxDeliveries);
            await Task.Delay(RetryDelay, ct);
            // Re-queue a copy that carries the attempt count, then drop the original. If the service
            // stops in between, the event arrives twice and the second copy is skipped as a duplicate.
            var properties = new BasicProperties(message.BasicProperties)
            {
                Headers = new Dictionary<string, object?>(message.BasicProperties.Headers ?? new Dictionary<string, object?>())
                {
                    [AttemptsHeader] = attempts
                }
            };
            await channel.BasicPublishAsync("", Queue, mandatory: true, properties, message.Body, ct);
            await channel.BasicAckAsync(message.DeliveryTag, multiple: false, ct);
            Retries.Inc();
        }
    }

    private static int Attempts(IReadOnlyBasicProperties properties) =>
        properties.Headers?.TryGetValue(AttemptsHeader, out var value) == true ? Convert.ToInt32(value) : 0;
}
