namespace Casework.Domain.Common;

/// <summary>
/// Base type for all aggregate roots and entities. Identity equality only:
/// two entities are equal when they share the same non-empty <see cref="Id"/>.
/// </summary>
public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();

    public override bool Equals(object? obj) =>
        obj is Entity other && other.GetType() == GetType() && other.Id == Id && Id != Guid.Empty;

    public override int GetHashCode() => Id.GetHashCode();
}

/// <summary>Marks an entity that is scoped to a single tenant (ente).</summary>
public interface ITenantOwned
{
    Guid TenantId { get; }
}

/// <summary>Marks an entity that is hidden rather than physically deleted.</summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; }
}

/// <summary>
/// Audit stamps written automatically by the persistence layer — never by hand.
/// </summary>
public interface IAuditable
{
    DateTimeOffset CreatedAt { get; }
    string CreatedBy { get; }
    DateTimeOffset? UpdatedAt { get; }
    string? UpdatedBy { get; }
}
