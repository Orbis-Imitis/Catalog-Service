using Catalog.Application.Inventory;
using MassTransit;
using MediatR;
using Marketplace.Contracts.Orders;

namespace Catalog.Infrastructure.Messaging;

/// <summary>Слухає OrderPlacedIntegrationEvent з RabbitMQ і списує залишки через MediatR-команду.</summary>
public sealed class OrderPlacedConsumer(ISender sender) : IConsumer<OrderPlacedIntegrationEvent>
{
    public Task Consume(ConsumeContext<OrderPlacedIntegrationEvent> context)
    {
        var m = context.Message;
        var lines = m.Items.Select(i => new OrderLine(i.ProductId, i.Quantity)).ToList();
        return sender.Send(new ProcessOrderPlacedCommand(m.OrderId, lines), context.CancellationToken);
    }
}
