using System.Text.Json.Serialization;
using Catalog.Application.Abstractions;
using Catalog.Application.Common;
using Catalog.Domain.Entities;
using FluentValidation;
using MediatR;

namespace Catalog.Application.Categories;

public sealed record CategoryDto(Guid Id, string Name, string Slug, int SortOrder, string? ImageUrl)
{
    public static CategoryDto From(Category c) => new(c.Id, c.Name, c.Slug, c.SortOrder, c.ImageUrl);
}

// ---------- Queries ----------
/// <summary>
/// Головні розділи каталогу для Header (підкатегорії — у сервісі Subcatalog).
/// За замовчуванням повертає лише категорії, де є доступні товари. IncludeEmpty=true — для адмінки.
/// </summary>
public sealed record GetCategoriesQuery(bool IncludeEmpty = false) : IRequest<IReadOnlyList<CategoryDto>>;

public sealed class GetCategoriesQueryHandler(ICategoryRepository categories)
    : IRequestHandler<GetCategoriesQuery, IReadOnlyList<CategoryDto>>
{
    public async Task<IReadOnlyList<CategoryDto>> Handle(GetCategoriesQuery request, CancellationToken ct)
        => (request.IncludeEmpty ? await categories.GetAllAsync(ct) : await categories.GetWithAvailableProductsAsync(ct))
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(CategoryDto.From).ToList();
}

public sealed record GetCategoryByIdQuery(Guid Id) : IRequest<CategoryDto>;

public sealed class GetCategoryByIdQueryHandler(ICategoryRepository categories)
    : IRequestHandler<GetCategoryByIdQuery, CategoryDto>
{
    public async Task<CategoryDto> Handle(GetCategoryByIdQuery request, CancellationToken ct)
        => CategoryDto.From(await categories.GetByIdAsync(request.Id, ct)
                            ?? throw new NotFoundException(nameof(Category), request.Id));
}

// ---------- Commands ----------
public sealed record CreateCategoryCommand(string Name, int SortOrder = 0, string? ImageUrl = null) : IRequest<CategoryDto>;

public sealed record UpdateCategoryCommand(string Name, int SortOrder = 0, string? ImageUrl = null) : IRequest<CategoryDto>
{
    [JsonIgnore] public Guid Id { get; init; }
}

public sealed record DeleteCategoryCommand(Guid Id) : IRequest;

public sealed class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Length(2, 100);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10_000);
        RuleFor(x => x.ImageUrl).MaximumLength(500).Must(BeHttpUrl).When(x => !string.IsNullOrEmpty(x.ImageUrl));
    }
    private static bool BeHttpUrl(string? u) => Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
}

public sealed class UpdateCategoryCommandValidator : AbstractValidator<UpdateCategoryCommand>
{
    public UpdateCategoryCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().Length(2, 100);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10_000);
        RuleFor(x => x.ImageUrl).MaximumLength(500).Must(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            .When(x => !string.IsNullOrEmpty(x.ImageUrl));
    }
}

public sealed class CreateCategoryCommandHandler(ICategoryRepository categories, IUnitOfWork uow)
    : IRequestHandler<CreateCategoryCommand, CategoryDto>
{
    public async Task<CategoryDto> Handle(CreateCategoryCommand r, CancellationToken ct)
    {
        var baseSlug = Slugifier.Slugify(r.Name);
        var slug = baseSlug;
        for (var i = 2; await categories.SlugExistsAsync(slug, ct); i++) slug = $"{baseSlug}-{i}";

        var category = Category.Create(r.Name, slug, r.SortOrder, r.ImageUrl);
        await categories.AddAsync(category, ct);
        await uow.SaveChangesAsync(ct);
        return CategoryDto.From(category);
    }
}

public sealed class UpdateCategoryCommandHandler(ICategoryRepository categories, IUnitOfWork uow)
    : IRequestHandler<UpdateCategoryCommand, CategoryDto>
{
    public async Task<CategoryDto> Handle(UpdateCategoryCommand r, CancellationToken ct)
    {
        var category = await categories.GetByIdAsync(r.Id, ct) ?? throw new NotFoundException(nameof(Category), r.Id);
        category.Update(r.Name, r.SortOrder, r.ImageUrl);
        await uow.SaveChangesAsync(ct);
        return CategoryDto.From(category);
    }
}

public sealed class DeleteCategoryCommandHandler(ICategoryRepository categories, IUnitOfWork uow)
    : IRequestHandler<DeleteCategoryCommand>
{
    public async Task Handle(DeleteCategoryCommand r, CancellationToken ct)
    {
        var category = await categories.GetByIdAsync(r.Id, ct) ?? throw new NotFoundException(nameof(Category), r.Id);
        if (await categories.HasProductsAsync(r.Id, ct)) throw new ConflictException("Category contains products.");
        categories.Remove(category);
        await uow.SaveChangesAsync(ct);
    }
}
