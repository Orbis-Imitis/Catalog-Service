using Catalog.Application.Abstractions;
using Catalog.Domain.Entities;
using Catalog.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Infrastructure.Repositories;

internal sealed class CategoryRepository(CatalogDbContext db) : ICategoryRepository
{
    public async Task<IReadOnlyList<Category>> GetAllAsync(CancellationToken ct)
        => await db.Categories.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<Category>> GetWithAvailableProductsAsync(CancellationToken ct)
        => await db.Categories.AsNoTracking()
            .Where(c => db.Products.Any(p => p.CategoryId == c.Id && !p.IsDeleted && p.IsActive && p.Stock > 0))
            .ToListAsync(ct);

    public Task<Category?> GetByIdAsync(Guid id, CancellationToken ct)
        => db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => db.Categories.AnyAsync(c => c.Id == id, ct);
    public Task<bool> SlugExistsAsync(string slug, CancellationToken ct) => db.Categories.AnyAsync(c => c.Slug == slug, ct);
    public Task<bool> HasProductsAsync(Guid id, CancellationToken ct) => db.Products.AnyAsync(p => p.CategoryId == id, ct);

    public async Task AddAsync(Category category, CancellationToken ct) => await db.Categories.AddAsync(category, ct);
    public void Remove(Category category) => db.Categories.Remove(category);
}
