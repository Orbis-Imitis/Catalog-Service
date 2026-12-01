using Catalog.Application.Common;
using Catalog.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Catalog.Api.Middleware;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        (int Status, string Title, IDictionary<string, string[]>? Errors) r = ex switch
        {
            ValidationException v => (400, "Validation failed",
                v.Errors.GroupBy(e => e.PropertyName)
                 .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray())),
            NotFoundException => (404, ex.Message, null),
            ConflictException or InsufficientStockException => (409, ex.Message, null),
            DomainException => (422, ex.Message, null),
            _ => (500, "An unexpected error occurred.", null)
        };

        if (r.Status == 500) logger.LogError(ex, "Unhandled exception");

        var problem = new ProblemDetails { Status = r.Status, Title = r.Title, Instance = ctx.Request.Path };
        if (r.Errors is not null) problem.Extensions["errors"] = r.Errors;
        ctx.Response.StatusCode = r.Status;
        await ctx.Response.WriteAsJsonAsync(problem, ct);
        return true;
    }
}
