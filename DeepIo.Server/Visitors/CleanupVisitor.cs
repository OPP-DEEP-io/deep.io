using DeepIo.Server.Entities;

namespace DeepIo.Server.Visitors;

/// <summary>
/// Concrete visitor #2: decides which entities leave the arena at the end of a tick.
/// Spent or expired bullets and destroyed shapes are removed. Dead tanks stay: their
/// <c>DeadState</c> counts down and respawns them.
/// </summary>
public sealed class CleanupVisitor : IEntityVisitor
{
    private readonly List<int> _expired = new();

    /// <summary>Ids collected since the last <see cref="Clear"/>.</summary>
    public IReadOnlyList<int> Expired => _expired;

    public void Clear() => _expired.Clear();

    public void VisitTank(Tank tank) { }

    public void VisitBullet(Bullet bullet)
    {
        if (bullet.Dead || bullet.Expired) _expired.Add(bullet.Id);
    }

    public void VisitShape(Shape shape)
    {
        if (shape.Dead) _expired.Add(shape.Id);
    }
}
