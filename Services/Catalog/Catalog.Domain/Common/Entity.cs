namespace Catalog.Domain.Common;

public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
}

public sealed class DomainException(string message) : Exception(message);
