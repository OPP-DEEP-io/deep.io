using DeepIo.Server.Entities;

namespace DeepIo.Server.Visitors;

/// <summary>
/// VISITOR. One operation over the arena's entity hierarchy, with one method per concrete
/// element. An entity's <see cref="Entity.Accept"/> calls the method for its own type
/// (double dispatch), so a visitor never needs <c>is</c>/<c>switch</c> type checks, and a new
/// operation is a new visitor class instead of a new method on every entity.
/// </summary>
public interface IEntityVisitor
{
    void VisitTank(Tank tank);
    void VisitBullet(Bullet bullet);
    void VisitShape(Shape shape);
}

/// <summary>Object structure helpers: run one visitor over a whole collection of elements.</summary>
public static class EntityVisitorExtensions
{
    public static TVisitor VisitAll<TVisitor>(this IEnumerable<Entity> entities, TVisitor visitor)
        where TVisitor : IEntityVisitor
    {
        foreach (Entity entity in entities)
            entity.Accept(visitor);
        return visitor;
    }
}
