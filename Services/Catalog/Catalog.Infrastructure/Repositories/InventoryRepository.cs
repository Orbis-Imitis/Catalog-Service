using Catalog.Application.Abstractions;
using Catalog.Application.Common;
using Catalog.Application.Inventory;
using Catalog.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Catalog.Infrastructure.Repositories;

internal sealed class InventoryRepository(CatalogDbContext db, ILogger<InventoryRepository> logger) : IInventoryRepository
{
    public async Task<bool> DeductAsync(Guid orderId, IReadOnlyList<OrderLine> lines, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        if (await db.ProcessedOrderEvents.AnyAsync(e => e.OrderId == orderId, ct))
        {
            logger.LogInformation("Order {OrderId} already processed, skipping.", orderId);
            return false;
        }

        var now = DateTime.UtcNow;
        foreach (var line in lines)
        {
            var id = line.ProductId;
            var qty = line.Quantity;

            // Атомарне списання в одному UPDATE: умова Stock >= qty захищає від мінусу при паралельних подіях.
            var affected = await db.Products
                .Where(p => p.Id == id && p.Stock >= qty)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Stock, p => p.Stock - qty)
                    .SetProperty(p => p.SalesCount, p => p.SalesCount + qty)
                    .SetProperty(p => p.UpdatedAt, now), ct);

            if (affected == 0)
            {
                // вихід без Commit → відкат усіх попередніх позицій цього замовлення
                logger.LogError("Cannot deduct {Qty} of product {ProductId} for order {OrderId}: not found or insufficient stock.",
                    qty, id, orderId);
                throw new InsufficientStockException(id, qty);
            }
        }

        db.ProcessedOrderEvents.Add(new ProcessedOrderEvent { OrderId = orderId, ProcessedAtUtc = now });
        await db.SaveChangesAsync(ct); // PK на OrderId захищає від гонки двох однакових подій
        await tx.CommitAsync(ct);
        return true;
    }
}
