using System.Text.Json.Serialization;
using Catalog.Application.Abstractions;
using Catalog.Application.Common;
using Catalog.Domain.Entities;
using FluentValidation;
using MediatR;

namespace Catalog.Application.Products;

public interface IProductFields
{
    string Name { get; }
    string? Description { get; }
    string? Keywords { get; }
    decimal Price { get; }
    string Currency { get; }
    int Stock { get; }
    Guid CategoryId { get; }
    Guid? SubcategoryId { get; }
    IReadOnlyList<string>? ImageUrls { get; }
}

public sealed record CreateProductCommand(
    string Name, string? Description, string? Keywords, decimal Price, string Currency, int Stock,
    Guid CategoryId, Guid? SubcategoryId, IReadOnlyList<string>? ImageUrls, bool IsActive = true)
    : IRequest<ProductDto>, IProductFields;

public sealed record UpdateProductCommand(
    string Name, string? Description, string? Keywords, decimal Price, string Currency, int Stock,
    Guid CategoryId, Guid? SubcategoryId, IReadOnlyList<string>? ImageUrls, bool IsActive = true)
    : IRequest<ProductDto>, IProductFields
{
    [JsonIgnore] public Guid Id { get; init; }
}

public sealed record UpdateProductStockCommand(int Stock) : IRequest
{
    [JsonIgnore] public Guid Id { get; init; }
}

public sealed record DeleteProductCommand(Guid Id) : IRequest;

// ---------- validation ----------
public abstract class ProductFieldsValidator<T> : AbstractValidator<T> where T : IProductFields
{
    protected ProductFieldsValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Length(3, 200);
        RuleFor(x => x.Description).MaximumLength(10_000);
        RuleFor(x => x.Keywords).MaximumLength(500);
        RuleFor(x => x.Price).GreaterThan(0).LessThanOrEqualTo(10_000_000m).PrecisionScale(18, 2, false);
        RuleFor(x => x.Currency).NotEmpty().Matches("^[A-Za-z]{3}$").WithMessage("Currency must be a 3-letter ISO code.");
        RuleFor(x => x.Stock).InclusiveBetween(0, 1_000_000);
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.SubcategoryId).NotEqual(Guid.Empty).When(x => x.SubcategoryId.HasValue);

        When(x => x.ImageUrls is not null, () =>
        {
            RuleFor(x => x.ImageUrls!).Must(l => l.Count <= Product.MaxImages)
                .WithMessage($"At most {Product.MaxImages} images are allowed.");
            RuleForEach(x => x.ImageUrls!)
                .MaximumLength(500)
                .Must(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
                .WithMessage("Image URL must be an absolute http(s) URL.");
        });
    }
}

public sealed class CreateProductCommandValidator : ProductFieldsValidator<CreateProductCommand>;

public sealed class UpdateProductCommandValidator : ProductFieldsValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed class UpdateProductStockCommandValidator : AbstractValidator<UpdateProductStockCommand>
{
    public UpdateProductStockCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Stock).InclusiveBetween(0, 1_000_000);
    }
}

// ---------- handlers ----------
public sealed class CreateProductCommandHandler(IProductRepository products, ICategoryRepository categories, IUnitOfWork uow)
    : IRequestHandler<CreateProductCommand, ProductDto>
{
    public async Task<ProductDto> Handle(CreateProductCommand r, CancellationToken ct)
    {
        if (!await categories.ExistsAsync(r.CategoryId, ct)) throw new NotFoundException(nameof(Category), r.CategoryId);

        var product = Product.Create(r.Name, Slugifier.Slugify(r.Name), r.Description, r.Keywords, r.Price,
            r.Currency, r.Stock, r.CategoryId, r.SubcategoryId, r.ImageUrls, r.IsActive);
        await products.AddAsync(product, ct);
        await uow.SaveChangesAsync(ct);
        return ProductMapper.ToDto(product);
    }
}

public sealed class UpdateProductCommandHandler(IProductRepository products, ICategoryRepository categories, IUnitOfWork uow)
    : IRequestHandler<UpdateProductCommand, ProductDto>
{
    public async Task<ProductDto> Handle(UpdateProductCommand r, CancellationToken ct)
    {
        var product = await products.GetByIdAsync(r.Id, ct) ?? throw new NotFoundException(nameof(Product), r.Id);
        if (!await categories.ExistsAsync(r.CategoryId, ct)) throw new NotFoundException(nameof(Category), r.CategoryId);

        product.Update(r.Name, r.Description, r.Keywords, r.Price, r.Currency, r.Stock,
            r.CategoryId, r.SubcategoryId, r.ImageUrls, r.IsActive);
        await uow.SaveChangesAsync(ct);
        return ProductMapper.ToDto(product);
    }
}

public sealed class UpdateProductStockCommandHandler(IProductRepository products, IUnitOfWork uow)
    : IRequestHandler<UpdateProductStockCommand>
{
    public async Task Handle(UpdateProductStockCommand r, CancellationToken ct)
    {
        var product = await products.GetByIdAsync(r.Id, ct) ?? throw new NotFoundException(nameof(Product), r.Id);
        product.SetStock(r.Stock);
        await uow.SaveChangesAsync(ct);
    }
}

public sealed class DeleteProductCommandHandler(IProductRepository products, IUnitOfWork uow)
    : IRequestHandler<DeleteProductCommand>
{
    public async Task Handle(DeleteProductCommand r, CancellationToken ct)
    {
        var product = await products.GetByIdAsync(r.Id, ct) ?? throw new NotFoundException(nameof(Product), r.Id);
        product.Delete(); // soft delete
        await uow.SaveChangesAsync(ct);
    }
}
