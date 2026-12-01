using Catalog.Domain.Entities;

namespace Catalog.Application.Products;

public sealed record ProductListItemDto(
    Guid Id, string Name, string Slug, decimal Price, string Currency, string? MainImageUrl,
    double RatingAverage, int RatingCount, bool InStock, Guid CategoryId, Guid? SubcategoryId);

public sealed record ProductDto(
    Guid Id, string Name, string Slug, string? Description, decimal Price, string Currency,
    int Stock, bool InStock, bool IsActive, Guid CategoryId, Guid? SubcategoryId,
    IReadOnlyList<string> ImageUrls, double RatingAverage, int RatingCount, DateTime CreatedAt, DateTime UpdatedAt);

/// <summary>Каталог шукає загально (текст + головна категорія). Пошук за параметрами — завдання Subcatalog.</summary>
public sealed record ProductSearchCriteria(IReadOnlyList<string> Terms, Guid? CategoryId, int Page, int PageSize);

internal static class ProductMapper
{
    public static ProductListItemDto ToListItem(Product p) => new(
        p.Id, p.Name, p.Slug, p.Price, p.Currency, p.ImageUrls.FirstOrDefault(),
        p.RatingAverage, p.RatingCount, p.Stock > 0, p.CategoryId, p.SubcategoryId);

    public static ProductDto ToDto(Product p) => new(
        p.Id, p.Name, p.Slug, p.Description, p.Price, p.Currency, p.Stock, p.Stock > 0, p.IsActive,
        p.CategoryId, p.SubcategoryId, p.ImageUrls, p.RatingAverage, p.RatingCount, p.CreatedAt, p.UpdatedAt);
}
