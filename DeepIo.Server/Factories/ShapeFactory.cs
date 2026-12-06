using System.Numerics;
using DeepIo.Server.Entities;
using DeepIo.Server.Entities.Flyweights;
using DeepIo.Shared;

namespace DeepIo.Server.Factories;

/// <summary>
/// Factory Method creator. <see cref="Create"/> is the template every polygon goes through
/// (id, position, random spin); the single varying step — deciding *which*
/// <see cref="Shape"/> subclass to allocate — is deferred to <see cref="NewShape"/>, which
/// each concrete creator overrides.
///
/// The per-kind tuning values (radius, hitpoints, spin limit) are no longer duplicated here or
/// in every shape: the creator asks the <see cref="ShapeTypeFactory"/> for the shared
/// <see cref="ShapeType"/> flyweight and hands that one instance to every product.
///
/// Product family: <see cref="SquareShape"/>, <see cref="TriangleShape"/>,
/// <see cref="PentagonShape"/>.
/// </summary>
public abstract class ShapeFactory
{
    private readonly ShapeTypeFactory _types;

    protected ShapeFactory(ShapeTypeFactory? types = null) => _types = types ?? ShapeTypeFactory.Shared;

    /// <summary>Which polygon this creator produces, used for logging and diagnostics.</summary>
    public abstract ShapeKind Kind { get; }

    /// <summary>Relative chance this creator is picked when the arena restocks.</summary>
    public abstract int SpawnWeight { get; }

    /// <summary>The shared intrinsic state of every product of this creator.</summary>
    public ShapeType Type => _types.Get(Kind);

    /// <summary>The factory method: allocates the concrete product, nothing else.</summary>
    protected abstract Shape NewShape(int id, ShapeType type);

    /// <summary>Produces a fully initialised polygon ready to be inserted into the world.</summary>
    public Shape Create(int id, Vector2 position, Random rng)
    {
        ShapeType type = Type;
        Shape shape = NewShape(id, type);

        shape.Position = position;
        shape.Rotation = (float)(rng.NextDouble() * MathF.Tau);
        shape.SpinSpeed = (float)((rng.NextDouble() * 2 - 1) * type.MaxSpin);

        return shape;
    }
}

/// <summary>Concrete creator for <see cref="SquareShape"/>.</summary>
public sealed class SquareFactory(ShapeTypeFactory? types = null) : ShapeFactory(types)
{
    public override ShapeKind Kind => ShapeKind.Square;
    public override int SpawnWeight => 60;

    protected override Shape NewShape(int id, ShapeType type) => new SquareShape(type) { Id = id };
}

/// <summary>Concrete creator for <see cref="TriangleShape"/>.</summary>
public sealed class TriangleFactory(ShapeTypeFactory? types = null) : ShapeFactory(types)
{
    public override ShapeKind Kind => ShapeKind.Triangle;
    public override int SpawnWeight => 30;

    protected override Shape NewShape(int id, ShapeType type) => new TriangleShape(type) { Id = id };
}

/// <summary>Concrete creator for <see cref="PentagonShape"/>.</summary>
public sealed class PentagonFactory(ShapeTypeFactory? types = null) : ShapeFactory(types)
{
    public override ShapeKind Kind => ShapeKind.Pentagon;
    public override int SpawnWeight => 10;

    protected override Shape NewShape(int id, ShapeType type) => new PentagonShape(type) { Id = id };
}
