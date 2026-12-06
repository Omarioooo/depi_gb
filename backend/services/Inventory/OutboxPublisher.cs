using System.Text;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;

namespace Inventory;

/// <summary>
/// Sends committed outbox events to RabbitMQ. If the broker is down the events simply wait in the
/// table, so a broker failure never affects a stock change that has already committed.
/// shortcut: polls every 2 seconds and opens a connection per batch; two instances may publish the
/// same event twice, which consumers tolerate by deduplicating on EventId. Upgrade to a long-lived
/// connection if volume grows.
/// </summary>
public sealed class OutboxPublisher(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    public const string Exchange = "depi.events";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:Host"]!,
            Port = configuration.GetValue("RabbitMq:Port", 5672),
            UserName = configuration["RabbitMq:User"] ?? "guest",
            Password = configuration["RabbitMq:Password"] ?? "guest"
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishPendingAsync(factory, stoppingToken);
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Outbox publish failed; pending events stay queued and will be retried.");
                await Task.Delay(TimeSpan.FromSeconds(5), CancellationToken.None);
            }
        }
    }

    private async Task PublishPendingAsync(ConnectionFactory factory, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();

        var pending = await db.OutboxMessages
            .Where(m => m.PublishedAt == null)
            .OrderBy(m => m.OccurredAt)
            .Take(50)
            .ToListAsync(cancellationToken);
        if (pending.Count == 0) return;

        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);

        foreach (var message in pending)
        {
            var properties = new BasicProperties
            {
                MessageId = message.Id.ToString(),
                Type = message.EventType,
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent
            };

            // Awaiting the publish waits for the broker confirm, so a message is only marked
            // published once RabbitMQ has accepted it.
            await channel.BasicPublishAsync(
                Exchange, message.EventType, mandatory: false, properties,
                Encoding.UTF8.GetBytes(message.Payload), cancellationToken);

            message.PublishedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
