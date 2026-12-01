using Catalog.Application.Abstractions;
using Catalog.Application.Common;
using Catalog.Application.Products;
using Catalog.Domain.Entities;
using Catalog.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Infrastructure.Repositories;

internal sealed class ProductRepository(CatalogDbContext db) : IProductRepository
{
    private const string Esc = "\\";

    private IQueryable<Product> Alive() => db.Products.Where(p => !p.IsDeleted);

    /// <summary>Те, що бачить покупець: активні, не видалені, є на складі.</summary>
    private IQueryable<Product> Available() => Alive().Where(p => p.IsActive && p.Stock > 0);

    public Task<Product?> GetByIdAsync(Guid id, CancellationToken ct)
        => Alive().FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<Product>> GetAvailableByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var list = ids.ToList();
        return await Available().AsNoTracking().Where(p => list.Contains(p.Id)).ToListAsync(ct);
    }

    public async Task AddAsync(Product product, CancellationToken ct) => await db.Products.AddAsync(product, ct);

    public async Task<PagedResult<Product>> SearchAsync(ProductSearchCriteria c, CancellationToken ct)
    {
        var q = Available().AsNoTracking();

        foreach (var term in c.Terms) // кожне слово має збігтися в назві або ключових словах (AND)
        {
            var pattern = $"%{EscapeLike(term)}%";
            q = q.Where(p => EF.Functions.ILike(p.Name, pattern, Esc)
                             || (p.Keywords != null && EF.Functions.ILike(p.Keywords, pattern, Esc)));
        }
        if (c.CategoryId is { } cat) q = q.Where(p => p.CategoryId == cat);

        var total = await q.LongCountAsync(ct);

        IOrderedQueryable<Product> ordered;
        if (c.Terms.Count > 0)
        {
            var first = $"%{EscapeLike(c.Terms[0])}%"; // спочатку збіг першого слова в назві
            ordered = q.OrderByDescending(p => EF.Functions.ILike(p.Name, first, Esc)).ThenByDescending(p => p.SalesCount);
        }
        else
        {
            ordered = q.OrderByDescending(p => p.SalesCount).ThenByDescending(p => p.RatingAverage);
        }

        var items = await ordered.ThenBy(p => p.Id)
            .Skip((c.Page - 1) * c.PageSize).Take(c.PageSize).ToListAsync(ct);
        return new PagedResult<Product>(items, c.Page, c.PageSize, total);
    }

    public async Task<IReadOnlyList<Product>> GetPopularAsync(Guid? categoryId, int take, CancellationToken ct)
    {
        var q = Available().AsNoTracking();
        if (categoryId is { } cat) q = q.Where(p => p.CategoryId == cat);

        return await q.OrderByDescending(p => p.SalesCount)
            .ThenByDescending(p => p.RatingAverage)
            .ThenBy(p => p.Id)
            .Take(take).ToListAsync(ct);
    }

    private static string EscapeLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
