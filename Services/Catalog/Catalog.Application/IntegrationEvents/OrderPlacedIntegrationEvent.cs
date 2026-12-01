// УВАГА: MassTransit ідентифікує повідомлення за namespace + назвою типу (urn:message:Marketplace.Contracts.Orders:OrderPlacedIntegrationEvent).
// Контракт має бути ідентичним у видавця (сервіс Orders) — винесіть його у спільний NuGet/проєкт Contracts.
// Форма нижче — ПРИПУЩЕННЯ, звірте з командою замовлень.
namespace Marketplace.Contracts.Orders;

public sealed record OrderPlacedIntegrationEvent(
    Guid OrderId,
    DateTime OccurredAtUtc,
    IReadOnlyList<OrderPlacedItem> Items);

public sealed record OrderPlacedItem(Guid ProductId, int Quantity);
