using Catalog.Application.Categories;
using Catalog.Application.Products;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Catalog.Api.Controllers;

/// <summary>Головні розділи каталогу. GET — публічні (Header), зміни — тільки Admin.</summary>
[ApiController, Route("api/categories")]
public sealed class CategoriesController(ISender sender) : ControllerBase
{
    /// <summary>Лише розділи з доступними товарами. ?includeEmpty=true діє тільки для Admin.</summary>
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] bool includeEmpty = false, CancellationToken ct = default)
        => Ok(await sender.Send(new GetCategoriesQuery(includeEmpty && User.IsInRole("Admin")), ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) => Ok(await sender.Send(new GetCategoryByIdQuery(id), ct));

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CreateCategoryCommand command, CancellationToken ct)
    {
        var created = await sender.Send(command, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(Guid id, UpdateCategoryCommand command, CancellationToken ct)
        => Ok(await sender.Send(command with { Id = id }, ct));

    [HttpDelete("{id:guid}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await sender.Send(new DeleteCategoryCommand(id), ct);
        return NoContent();
    }
}

[ApiController, Route("api/products")]
public sealed class ProductsController(ISender sender) : ControllerBase
{
    /// <summary>Загальний пошук (текст + категорія) із пагінацією. Пошук за параметрами — у сервісі Subcatalog.</summary>
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] SearchProductsQuery query, CancellationToken ct)
        => Ok(await sender.Send(query, ct));

    /// <summary>Популярні товари для сторінки Home (за кількістю продажів, далі за рейтингом).</summary>
    [HttpGet("popular")]
    public async Task<IActionResult> Popular([FromQuery] int take = 12, [FromQuery] Guid? categoryId = null, CancellationToken ct = default)
        => Ok(await sender.Send(new GetPopularProductsQuery(take, categoryId), ct));

    /// <summary>Актуальні дані по списку id (для Subcatalog/BFF): ?ids=..&amp;ids=..</summary>
    [HttpGet("by-ids")]
    public async Task<IActionResult> GetByIds([FromQuery] Guid[] ids, CancellationToken ct)
        => Ok(await sender.Send(new GetProductsByIdsQuery(ids), ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
        => Ok(await sender.Send(new GetProductByIdQuery(id, IncludeUnavailable: User.IsInRole("Admin")), ct));

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CreateProductCommand command, CancellationToken ct)
    {
        var created = await sender.Send(command, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(Guid id, UpdateProductCommand command, CancellationToken ct)
        => Ok(await sender.Send(command with { Id = id }, ct));

    [HttpPatch("{id:guid}/stock"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateStock(Guid id, UpdateProductStockCommand command, CancellationToken ct)
    {
        await sender.Send(command with { Id = id }, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await sender.Send(new DeleteProductCommand(id), ct);
        return NoContent();
    }
}
