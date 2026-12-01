using Catalog.Application.Abstractions;
using Catalog.Application.Common;
using Catalog.Domain.Entities;
using FluentValidation;
using MediatR;

namespace Catalog.Application.Products;

// Усі публічні запити повертають ТІЛЬКИ доступні товари: активні, не видалені, із залишком > 0.

// ---------- GetProductByIdQuery ----------
/// <param name="IncludeUnavailable">true лише для адміна: дозволяє бачити неактивні та відсутні на складі товари.</param>
public sealed record GetProductByIdQuery(Guid Id, bool IncludeUnavailable = false) : IRequest<ProductDto>;

public sealed class GetProductByIdQueryHandler(IProductRepository products) : IRequestHandler<GetProductByIdQuery, ProductDto>
{
    public async Task<ProductDto> Handle(GetProductByIdQuery r, CancellationToken ct)
    {
        var product = await products.GetByIdAsync(r.Id, ct);
        var available = product is { IsActive: true, Stock: > 0 };
        if (product is null || (!available && !r.IncludeUnavailable))
            throw new NotFoundException(nameof(Product), r.Id);
        return ProductMapper.ToDto(product);
    }
}

// ---------- GetProductsByIdsQuery (для Subcatalog / BFF) ----------
/// <summary>Повертає актуальні дані (ціна, залишок, фото) для списку id. Відсутні/недоступні товари просто не повертаються.</summary>
public sealed record GetProductsByIdsQuery(IReadOnlyList<Guid> Ids) : IRequest<IReadOnlyList<ProductListItemDto>>;

public sealed class GetProductsByIdsQueryValidator : AbstractValidator<GetProductsByIdsQuery>
{
    public GetProductsByIdsQueryValidator()
    {
        RuleFor(x => x.Ids).NotEmpty().Must(i => i.Count <= 100).WithMessage("At most 100 ids per request.");
        RuleForEach(x => x.Ids).NotEmpty();
    }
}

public sealed class GetProductsByIdsQueryHandler(IProductRepository products)
    : IRequestHandler<GetProductsByIdsQuery, IReadOnlyList<ProductListItemDto>>
{
    public async Task<IReadOnlyList<ProductListItemDto>> Handle(GetProductsByIdsQuery r, CancellationToken ct)
    {
        var found = (await products.GetAvailableByIdsAsync(r.Ids.Distinct().ToList(), ct)).ToDictionary(p => p.Id);
        return r.Ids.Distinct().Where(found.ContainsKey).Select(id => ProductMapper.ToListItem(found[id])).ToList(); // зберігаємо порядок запиту
    }
}

// ---------- SearchProductsQuery ----------
/// <summary>Загальний пошук каталогу: текст + головна категорія. GET /api/products?q=навушники&amp;categoryId=..&amp;page=1</summary>
public sealed record SearchProductsQuery : IRequest<PagedResult<ProductListItemDto>>
{
    public string? Q { get; init; }
    public Guid? CategoryId { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed class SearchProductsQueryValidator : AbstractValidator<SearchProductsQuery>
{
    public SearchProductsQueryValidator()
    {
        RuleFor(x => x.Q).MaximumLength(200);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class SearchProductsQueryHandler(IProductRepository products)
    : IRequestHandler<SearchProductsQuery, PagedResult<ProductListItemDto>>
{
    public async Task<PagedResult<ProductListItemDto>> Handle(SearchProductsQuery r, CancellationToken ct)
    {
        var terms = (r.Q ?? "")
            .Split([' ', '\t', ',', ';', '.', '-', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.ToLowerInvariant()).Distinct().Take(8).ToList();

        var page = await products.SearchAsync(new ProductSearchCriteria(terms, r.CategoryId, r.Page, r.PageSize), ct);
        return page.Map(ProductMapper.ToListItem);
    }
}

// ---------- GetPopularProductsQuery (Home) ----------
public sealed record GetPopularProductsQuery(int Take = 12, Guid? CategoryId = null) : IRequest<IReadOnlyList<ProductListItemDto>>;

public sealed class GetPopularProductsQueryValidator : AbstractValidator<GetPopularProductsQuery>
{
    public GetPopularProductsQueryValidator() => RuleFor(x => x.Take).InclusiveBetween(1, 50);
}

public sealed class GetPopularProductsQueryHandler(IProductRepository products)
    : IRequestHandler<GetPopularProductsQuery, IReadOnlyList<ProductListItemDto>>
{
    public async Task<IReadOnlyList<ProductListItemDto>> Handle(GetPopularProductsQuery r, CancellationToken ct)
        => (await products.GetPopularAsync(r.CategoryId, r.Take, ct)).Select(ProductMapper.ToListItem).ToList();
}
