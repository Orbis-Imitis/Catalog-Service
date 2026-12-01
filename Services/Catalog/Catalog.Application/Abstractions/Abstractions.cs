using Catalog.Application.Common;
using Catalog.Application.Inventory;
using Catalog.Application.Products;
using Catalog.Domain.Entities;

namespace Catalog.Application.Abstractions;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface ICategoryRepository
{
    Task<IReadOnlyList<Category>> GetAllAsync(CancellationToken ct);
    /// <summary>Лише категорії, в яких є хоча б один доступний товар (активний, не видалений, залишок &gt; 0).</summary>
    Task<IReadOnlyList<Category>> GetWithAvailableProductsAsync(CancellationToken ct);
    Task<Category?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<bool> ExistsAsync(Guid id, CancellationToken ct);
    Task<bool> SlugExistsAsync(string slug, CancellationToken ct);
    Task<bool> HasProductsAsync(Guid id, CancellationToken ct);
    Task AddAsync(Category category, CancellationToken ct);
    void Remove(Category category);
}

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken ct);       // не видалені, tracking
    /// <summary>Тільки доступні товари (активні, не видалені, залишок &gt; 0).</summary>
    Task<IReadOnlyList<Product>> GetAvailableByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task AddAsync(Product product, CancellationToken ct);
    Task<PagedResult<Product>> SearchAsync(ProductSearchCriteria criteria, CancellationToken ct);
    Task<IReadOnlyList<Product>> GetPopularAsync(Guid? categoryId, int take, CancellationToken ct);
}

public interface IInventoryRepository
{
    /// <summary>
    /// Атомарно і ідемпотентно списує залишки за замовленням.
    /// Повертає false, якщо це замовлення вже було оброблено (повторна доставка події).
    /// Кидає InsufficientStockException (з відкотом усієї транзакції), якщо будь-якої позиції не вистачає.
    /// </summary>
    Task<bool> DeductAsync(Guid orderId, IReadOnlyList<OrderLine> lines, CancellationToken ct);
}
