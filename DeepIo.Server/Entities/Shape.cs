using DeepIo.Server.Entities.Flyweights;
using DeepIo.Server.Visitors;
using DeepIo.Shared;

namespace DeepIo.Server.Entities;

/// <summary>
/// A passive polygon worth XP when destroyed — the Factory Method product base.
///
/// The concrete polygons (<see cref="SquareShape"/>, <see cref="TriangleShape"/>,
/// <see cref="PentagonShape"/>) are never constructed by the simulation directly: each one is
/// produced by its own <c>ShapeFactory</c> subclass.
///
/// FLYWEIGHT client: everything that is the same for every polygon of one kind (radius, max
/// HP, XP bounty, spin limits, outline geometry) lives in the shared <see cref="Type"/>.
/// A shape stores only its extrinsic state: id, position, hp, rotation and spin speed.
/// </summary>
public abstract class Shape : Entity
{
    protected Shape(ShapeType type)
    {
        Type = type;
        Radius = type.Radius;
        MaxHp = type.MaxHp;
        Hp = type.MaxHp;
    }

    /// <summary>The shared intrinsic state (one instance per polygon kind).</summary>
    public ShapeType Type { get; }

    public float Rotation;    // radians, for visual spin
    public float SpinSpeed;   // radians / second

    public override string Kind => "shape";

    /// <summary>Which polygon this is, for the client's renderer.</summary>
    public ShapeKind PolygonKind => Type.Kind;

    /// <summary>Score awarded to whoever lands the killing blow.</summary>
    public int XpValue => Type.XpValue;

    public override void Update(float dt) => Rotation += SpinSpeed * Type.SpinFactor * dt;

    /// <summary>Polygon-accurate overlap: the flyweight's outline placed at this shape's position and rotation.</summary>
    public bool OverlapsCircle(System.Numerics.Vector2 center, float radius) =>
        Type.OverlapsCircle(Position, Rotation, center, radius);

    public override void Accept(IEntityVisitor visitor) => visitor.VisitShape(this);

    protected sealed override EntityDto CreateSnapshot() => new()
    {
        Rot = Rotation,
        Shape = (int)PolygonKind,
    };
}

/// <summary>The common filler polygon: cheap, plentiful, low reward.</summary>
public sealed class SquareShape(ShapeType type) : Shape(type);

/// <summary>Middle tier: tougher than a square and worth more than twice as much.</summary>
public sealed class TriangleShape(ShapeType type) : Shape(type);

/// <summary>Rare, heavy polygon. Spins slowly (see <see cref="ShapeType.SpinFactor"/>) and pays out a large bounty.</summary>
public sealed class PentagonShape(ShapeType type) : Shape(type);
