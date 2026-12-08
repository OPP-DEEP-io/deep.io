using System.Collections.Concurrent;
using DeepIo.Shared;

namespace DeepIo.Server.Entities.Flyweights;

/// <summary>
/// FLYWEIGHT FACTORY. Hands out one shared <see cref="ShapeType"/> per <see cref="ShapeKind"/>,
/// creating it the first time it is asked for and returning the cached instance afterwards.
/// No other code constructs a <see cref="ShapeType"/>, so the arena never holds more than
/// <see cref="ShapeKind"/>-many of them no matter how many polygons are spawned.
/// </summary>
public sealed class ShapeTypeFactory
{
    /// <summary>The pool the game uses. Tests and benchmarks may create their own.</summary>
    public static ShapeTypeFactory Shared { get; } = new();

    private readonly ConcurrentDictionary<ShapeKind, ShapeType> _pool = new();
    private readonly Func<ShapeKind, ShapeType> _create;
    private int _created;

    public ShapeTypeFactory() => _create = Create;   // one delegate, not one per lookup

    /// <summary>Returns the shared flyweight for <paramref name="kind"/>.</summary>
    public ShapeType Get(ShapeKind kind) =>
        _pool.TryGetValue(kind, out ShapeType? type) ? type : _pool.GetOrAdd(kind, _create);

    /// <summary>How many distinct flyweights exist right now.</summary>
    public int Count => _pool.Count;

    /// <summary>How many times a flyweight was actually constructed (cache misses).</summary>
    public int CreatedCount => Volatile.Read(ref _created);

    public IEnumerable<ShapeType> All => _pool.Values;

    private ShapeType Create(ShapeKind kind)
    {
        Interlocked.Increment(ref _created);
        return kind switch
        {
            ShapeKind.Square => new ShapeType(kind, "Square", sides: 4, radius: 18f, maxHp: 30f,
                xpValue: 10, maxSpin: 0.3f, spinFactor: 1f),
            ShapeKind.Triangle => new ShapeType(kind, "Triangle", sides: 3, radius: 24f, maxHp: 45f,
                xpValue: 25, maxSpin: 0.5f, spinFactor: 1f),
            ShapeKind.Pentagon => new ShapeType(kind, "Pentagon", sides: 5, radius: 34f, maxHp: 100f,
                xpValue: 130, maxSpin: 0.8f, spinFactor: 0.5f),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown shape kind."),
        };
    }
}
