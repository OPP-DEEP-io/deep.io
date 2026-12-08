using System.Numerics;
using DeepIo.Shared;

namespace DeepIo.Server.Entities.Flyweights;

/// <summary>
/// FLYWEIGHT. The intrinsic (shared, immutable) state of one polygon kind: tuning values and
/// the precomputed outline geometry used for polygon-accurate hit tests.
///
/// Every square in the arena points at the same <see cref="ShapeType"/> instance; a
/// <see cref="Shape"/> keeps only its extrinsic state (id, position, rotation, spin, hp).
/// The extrinsic values are passed in as arguments whenever the flyweight needs them
/// (see <see cref="OverlapsCircle"/>), so one instance can serve any number of shapes.
///
/// Instances are created only by <see cref="ShapeTypeFactory"/>.
/// </summary>
public sealed class ShapeType
{
    private readonly Vector2[] _outline;   // local-space vertices, circumradius = Radius
    private readonly Vector2[] _normals;   // outward unit normal of edge i (v[i] -> v[i+1])
    private readonly float[] _offsets;     // dot(normal[i], v[i]): edge i's distance from centre

    internal ShapeType(ShapeKind kind, string name, int sides, float radius, float maxHp,
        int xpValue, float maxSpin, float spinFactor)
    {
        if (sides < 3) throw new ArgumentOutOfRangeException(nameof(sides));

        Kind = kind;
        Name = name;
        Sides = sides;
        Radius = radius;
        MaxHp = maxHp;
        XpValue = xpValue;
        MaxSpin = maxSpin;
        SpinFactor = spinFactor;

        // Same vertex convention as the client renderer (vertex i at angle i * 2pi / sides,
        // measured from the shape's rotation), so hits match what the player sees.
        (_outline, _normals, _offsets) = BuildGeometry(sides, radius);
    }

    public ShapeKind Kind { get; }
    public string Name { get; }
    public int Sides { get; }

    /// <summary>Circumradius: used for the broad-phase circle test and sent to the client.</summary>
    public float Radius { get; }

    public float MaxHp { get; }

    /// <summary>Score awarded to whoever lands the killing blow.</summary>
    public int XpValue { get; }

    /// <summary>Largest random spin (rad/s) a freshly spawned shape of this kind may get.</summary>
    public float MaxSpin { get; }

    /// <summary>How much of its spin the shape actually turns (heavy pentagons drift at half).</summary>
    public float SpinFactor { get; }

    public IReadOnlyList<Vector2> Outline => _outline;

    /// <summary>
    /// Polygon-vs-circle test. <paramref name="position"/> and <paramref name="rotation"/> are
    /// the shape's extrinsic state; the outline is the shared intrinsic state.
    /// </summary>
    public bool OverlapsCircle(Vector2 position, float rotation, Vector2 center, float radius) =>
        PolygonOverlapsCircle(_outline, _normals, _offsets, position, rotation, center, radius);

    /// <summary>Builds the local outline, edge normals and edge offsets of a regular polygon.</summary>
    internal static (Vector2[] Outline, Vector2[] Normals, float[] Offsets) BuildGeometry(int sides, float radius)
    {
        // Same vertex convention as the client renderer (vertex i at angle i * 2pi / sides,
        // measured from the shape's rotation), so hits match what the player sees.
        var outline = new Vector2[sides];
        for (int i = 0; i < sides; i++)
        {
            float angle = i * MathF.Tau / sides;
            outline[i] = radius * new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }

        var normals = new Vector2[sides];
        var offsets = new float[sides];
        for (int i = 0; i < sides; i++)
        {
            Vector2 a = outline[i];
            Vector2 edge = outline[(i + 1) % sides] - a;
            Vector2 normal = Vector2.Normalize(new Vector2(edge.Y, -edge.X));
            if (Vector2.Dot(normal, a) < 0f) normal = -normal;   // make it point outwards
            normals[i] = normal;
            offsets[i] = Vector2.Dot(normal, a);
        }
        return (outline, normals, offsets);
    }

    /// <summary>Convex polygon (given in local space) placed at position/rotation versus a circle.</summary>
    internal static bool PolygonOverlapsCircle(Vector2[] outline, Vector2[] normals, float[] offsets,
        Vector2 position, float rotation, Vector2 center, float radius)
    {
        // Move the circle into the polygon's local space (undo translation and rotation).
        Vector2 d = center - position;
        float cos = MathF.Cos(rotation), sin = MathF.Sin(rotation);
        var local = new Vector2(d.X * cos + d.Y * sin, -d.X * sin + d.Y * cos);

        // Inside the polygon: every edge has the point on its inner side.
        float maxSeparation = float.NegativeInfinity;
        for (int i = 0; i < normals.Length; i++)
            maxSeparation = MathF.Max(maxSeparation, Vector2.Dot(normals[i], local) - offsets[i]);
        if (maxSeparation <= 0f) return true;
        if (maxSeparation > radius) return false;   // a separating edge further than the radius

        // Near the outline: compare the distance to the closest edge segment with the radius.
        float r2 = radius * radius;
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i];
            Vector2 ab = outline[(i + 1) % outline.Length] - a;
            float t = Math.Clamp(Vector2.Dot(local - a, ab) / ab.LengthSquared(), 0f, 1f);
            if (Vector2.DistanceSquared(local, a + ab * t) <= r2) return true;
        }
        return false;
    }

    public override string ToString() => $"{Name} ({Sides} sides, r={Radius}, hp={MaxHp}, xp={XpValue})";
}
