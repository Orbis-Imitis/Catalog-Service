using Catalog.Domain.Common;

namespace Catalog.Domain.Entities;

public sealed class Product : Entity
{
    public const int MaxImages = 10;

    private readonly List<string> _imageUrls = new();

    private Product() { }

    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public string? Description { get; private set; }
    public string? Keywords { get; private set; }
    public decimal Price { get; private set; }
    public string Currency { get; private set; } = "UAH";
    public int Stock { get; private set; }
    public bool IsActive { get; private set; }

    public Guid CategoryId { get; private set; }
    /// <summary>Id підкатегорії із сервісу Subcatalog. Зв'язок між сервісами логічний (без FK).</summary>
    public Guid? SubcategoryId { get; private set; }

    public double RatingAverage { get; private set; }
    public int RatingCount { get; private set; }
    /// <summary>Кількість проданих одиниць; оновлюється при OrderPlacedIntegrationEvent. Основа "популярних".</summary>
    public int SalesCount { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public bool IsDeleted { get; private set; }

    public IReadOnlyList<string> ImageUrls => _imageUrls;

    public static Product Create(
        string name, string slugBase, string? description, string? keywords, decimal price, string currency,
        int stock, Guid categoryId, Guid? subcategoryId, IEnumerable<string>? imageUrls, bool isActive)
    {
        var now = DateTime.UtcNow;
        var p = new Product { CreatedAt = now, UpdatedAt = now };
        p.Slug = $"{slugBase}-{p.Id.ToString("N")[..8]}";
        p.Apply(name, description, keywords, price, currency, stock, categoryId, subcategoryId, imageUrls, isActive);
        return p;
    }

    public void Update(
        string name, string? description, string? keywords, decimal price, string currency,
        int stock, Guid categoryId, Guid? subcategoryId, IEnumerable<string>? imageUrls, bool isActive)
        => Apply(name, description, keywords, price, currency, stock, categoryId, subcategoryId, imageUrls, isActive);

    private void Apply(
        string name, string? description, string? keywords, decimal price, string currency,
        int stock, Guid categoryId, Guid? subcategoryId, IEnumerable<string>? imageUrls, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Product name is required.");
        if (price <= 0) throw new DomainException("Price must be greater than zero.");
        if (stock < 0) throw new DomainException("Stock cannot be negative.");
        var images = imageUrls?.Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u.Trim()).ToList() ?? [];
        if (images.Count > MaxImages) throw new DomainException($"A product can have at most {MaxImages} images.");

        Name = name.Trim();
        Description = description?.Trim();
        Keywords = keywords?.Trim();
        Price = price;
        Currency = currency.ToUpperInvariant();
        Stock = stock;
        CategoryId = categoryId;
        SubcategoryId = subcategoryId;
        IsActive = isActive;
        _imageUrls.Clear();
        _imageUrls.AddRange(images);
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetStock(int stock)
    {
        if (stock < 0) throw new DomainException("Stock cannot be negative.");
        Stock = stock;
        UpdatedAt = DateTime.UtcNow;
    }

    public void Delete()
    {
        IsDeleted = true;
        IsActive = false;
        UpdatedAt = DateTime.UtcNow;
    }
}
