using Inventory.DTOs;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Inventory.Services;

public sealed class LocationService(InventoryDbContext db)
{
    public Task<List<StorageLocation>> ListAsync(CancellationToken cancellationToken) =>
        db.Locations.OrderBy(l => l.Code).ToListAsync(cancellationToken);

    // shortcut: no rename or delete; stock rows and movement history refer to codes as text. Add them
    // together with a rule for what happens to stock held at a removed location.
    public async Task<(StorageLocation? Location, ApiError? Error)> CreateAsync(string code, CancellationToken cancellationToken)
    {
        var wanted = code.ToLower();
        if (await db.Locations.AnyAsync(l => l.Code.ToLower() == wanted, cancellationToken)) return (null, Exists(code));

        var location = new StorageLocation { Code = code };
        db.Locations.Add(location);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two requests added the same code at once; the unique key kept only one.
            return (null, Exists(code));
        }

        return (location, null);
    }

    private static ApiError Exists(string code) => new("location_exists", $"Location '{code}' already exists.");
}
