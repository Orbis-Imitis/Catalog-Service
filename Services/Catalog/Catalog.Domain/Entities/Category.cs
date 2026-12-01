using Catalog.Domain.Common;

namespace Catalog.Domain.Entities;

/// <summary>Головний розділ каталогу (відображається в Header). Підкатегорії належать сервісу Subcatalog.</summary>
public sealed class Category : Entity
{
    private Category() { }

    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public string? ImageUrl { get; private set; }

    public static Category Create(string name, string slug, int sortOrder, string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Category name is required.");
        if (string.IsNullOrWhiteSpace(slug)) throw new DomainException("Category slug is required.");
        return new Category { Name = name.Trim(), Slug = slug, SortOrder = sortOrder, ImageUrl = imageUrl };
    }

    public void Update(string name, int sortOrder, string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Category name is required.");
        Name = name.Trim();
        SortOrder = sortOrder;
        ImageUrl = imageUrl;
    }
}
