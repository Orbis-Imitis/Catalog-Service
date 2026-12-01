using Catalog.Application.Abstractions;
using FluentValidation;
using MediatR;

namespace Catalog.Application.Inventory;

public sealed record OrderLine(Guid ProductId, int Quantity);

/// <summary>Списання залишків після OrderPlacedIntegrationEvent.</summary>
public sealed record ProcessOrderPlacedCommand(Guid OrderId, IReadOnlyList<OrderLine> Lines) : IRequest;

public sealed class ProcessOrderPlacedCommandValidator : AbstractValidator<ProcessOrderPlacedCommand>
{
    public ProcessOrderPlacedCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(i => i.ProductId).NotEmpty();
            l.RuleFor(i => i.Quantity).GreaterThan(0);
        });
    }
}

public sealed class ProcessOrderPlacedCommandHandler(IInventoryRepository inventory)
    : IRequestHandler<ProcessOrderPlacedCommand>
{
    public async Task Handle(ProcessOrderPlacedCommand request, CancellationToken ct)
    {
        // однакові товари в різних рядках сумуємо
        var lines = request.Lines
            .GroupBy(l => l.ProductId)
            .Select(g => new OrderLine(g.Key, g.Sum(x => x.Quantity)))
            .ToList();
        await inventory.DeductAsync(request.OrderId, lines, ct);
    }
}
