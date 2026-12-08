using DeepIo.Server.Entities;

namespace DeepIo.Server.Visitors;

/// <summary>
/// Concrete visitor #1: sorts the arena into typed lists (tanks, shapes, bullets).
/// Used by the collision pass and by the bots' perception every tick. The lists are reused
/// between ticks (<see cref="Clear"/>) so the hot path does not allocate.
/// </summary>
public sealed class EntityPartitionVisitor : IEntityVisitor
{
    private readonly List<Tank> _tanks = new();
    private readonly List<Shape> _shapes = new();
    private readonly List<Bullet> _bullets = new();

    public List<Tank> Tanks => _tanks;
    public List<Shape> Shapes => _shapes;
    public List<Bullet> Bullets => _bullets;

    public void Clear()
    {
        _tanks.Clear();
        _shapes.Clear();
        _bullets.Clear();
    }

    public void VisitTank(Tank tank) => _tanks.Add(tank);
    public void VisitBullet(Bullet bullet) => _bullets.Add(bullet);
    public void VisitShape(Shape shape) => _shapes.Add(shape);
}
