using System.Diagnostics;
using System.Numerics;
using System.Runtime;
using DeepIo.Server.Entities;
using DeepIo.Server.Entities.Flyweights;
using DeepIo.Server.Factories;
using DeepIo.Server.Visitors;
using DeepIo.Shared;

namespace DeepIo.Server.Diagnostics;

/// <summary>
/// Flyweight lab requirement: performance and memory measurements.
///
/// Compares the game's real shapes (intrinsic state shared through <see cref="ShapeType"/>)
/// with <see cref="NaiveShape"/>, the same entity written without the pattern: every object
/// carries its own copy of the tuning values and of the outline geometry. Both derive from
/// <see cref="Entity"/> and run the exact same polygon hit-test code, so the only difference
/// is where the intrinsic state lives.
///
/// Run in Release: <c>dotnet run -c Release --project DeepIo.Server -- --flyweight-benchmark</c>
/// </summary>
public static class FlyweightBenchmark
{
    private static readonly int[] Sizes = [1_000, 10_000, 100_000, 500_000];
    private const int Queries = 2_000_000;
    private const int Repeats = 5;

    public static void Run()
    {
        Console.WriteLine("FLYWEIGHT BENCHMARK (shapes with vs. without a shared ShapeType)");
        Console.WriteLine($".NET {Environment.Version}, {(GCSettings.IsServerGC ? "server" : "workstation")} GC, " +
                          $"{Environment.ProcessorCount} logical CPUs, Release={IsRelease()}");
        Console.WriteLine($"Each timing is the best of {Repeats} runs; hit test = {Queries:N0} bullet-vs-shape queries.");
        Console.WriteLine();

        // Warm up the JIT on both code paths before measuring anything.
        Measure(2_000, flyweight: true);
        Measure(2_000, flyweight: false);

        Console.WriteLine("| Shapes | Variant | Retained memory | Bytes / shape | Allocated | Intrinsic objects | Create (ms) | Hit test (ms) | Update x100 (ms) |");
        Console.WriteLine("|---:|---|---:|---:|---:|---:|---:|---:|---:|");
        foreach (int n in Sizes)
        {
            Result without = Measure(n, flyweight: false);
            Result with = Measure(n, flyweight: true);
            Print(n, "Without Flyweight", without);
            Print(n, "With Flyweight", with);
            Console.WriteLine($"|  | **Saving** | **{Percent(without.Retained, with.Retained)}** | " +
                              $"{without.BytesPerShape - with.BytesPerShape:F1} B | {Percent(without.Allocated, with.Allocated)} | | " +
                              $"{Speedup(without.CreateMs, with.CreateMs)} | {Speedup(without.HitMs, with.HitMs)} | {Speedup(without.UpdateMs, with.UpdateMs)} |");
        }

        Console.WriteLine();
        Result live = Measure(GameConstants.TargetShapeCount, flyweight: true);
        Result liveNaive = Measure(GameConstants.TargetShapeCount, flyweight: false);
        // Too few objects for GetTotalMemory to resolve, so the exact per-thread allocation counter is used here.
        Console.WriteLine($"Arena as configured ({GameConstants.TargetShapeCount} shapes): allocated " +
                          $"{liveNaive.Allocated:N0} B without vs {live.Allocated:N0} B with Flyweight " +
                          $"({Percent(liveNaive.Allocated, live.Allocated)}).");
        Console.WriteLine($"Flyweights in the shared pool: {ShapeTypeFactory.Shared.Count} " +
                          $"({string.Join(", ", ShapeTypeFactory.Shared.All.OrderBy(t => t.Kind).Select(t => t.Name))}).");
    }

    private readonly record struct Result(long Retained, long Allocated, int IntrinsicObjects,
        double CreateMs, double HitMs, double UpdateMs, int Hits, int N)
    {
        public double BytesPerShape => (double)Retained / N;
    }

    private static Result Measure(int n, bool flyweight)
    {
        long retained = 0, allocated = 0;
        double createMs = double.MaxValue, hitMs = double.MaxValue, updateMs = double.MaxValue;
        int hits = 0, intrinsic = 0;

        for (int run = 0; run < Repeats; run++)
        {
            var list = new List<Entity>(n);   // allocated before measuring: same in both variants
            var rng = new Random(12345);
            var spawner = new ShapeSpawner();

            ForceFullCollection();
            long before = GC.GetTotalMemory(forceFullCollection: true);
            long allocBefore = GC.GetAllocatedBytesForCurrentThread();
            var sw = Stopwatch.StartNew();

            for (int i = 0; i < n; i++)
            {
                Vector2 position = new((float)(rng.NextDouble() * 3000 - 1500), (float)(rng.NextDouble() * 3000 - 1500));
                ShapeFactory factory = spawner.Pick(rng);
                list.Add(flyweight
                    ? factory.Create(i, position, rng)
                    : NaiveShape.Create(factory.Kind, i, position, rng));
            }

            sw.Stop();
            long allocAfter = GC.GetAllocatedBytesForCurrentThread();
            long after = GC.GetTotalMemory(forceFullCollection: true);

            createMs = Math.Min(createMs, sw.Elapsed.TotalMilliseconds);
            retained = after - before;
            allocated = allocAfter - allocBefore;
            intrinsic = flyweight
                ? list.Cast<Shape>().Select(s => s.Type).Distinct(ReferenceEqualityComparer.Instance).Count()
                : n * 3;   // every naive shape owns an outline, a normals and an offsets array

            (hits, double ms) = HitTest(list, flyweight);
            hitMs = Math.Min(hitMs, ms);
            updateMs = Math.Min(updateMs, UpdateAll(list));
            GC.KeepAlive(list);
        }

        return new Result(retained, allocated, intrinsic, createMs, hitMs, updateMs, hits, n);
    }

    /// <summary>Bullet-sized probes around each shape, round robin over the whole population.</summary>
    private static (int Hits, double Ms) HitTest(List<Entity> shapes, bool flyweight)
    {
        Span<Vector2> offsets = stackalloc Vector2[64];
        var rng = new Random(99);
        for (int i = 0; i < offsets.Length; i++)
            offsets[i] = new Vector2((float)(rng.NextDouble() * 80 - 40), (float)(rng.NextDouble() * 80 - 40));

        int hits = 0;
        var sw = Stopwatch.StartNew();
        for (int q = 0; q < Queries; q++)
        {
            Entity e = shapes[(int)((q * 2654435761u) % (uint)shapes.Count)];   // scattered access
            Vector2 probe = e.Position + offsets[q & 63];
            bool hit = flyweight
                ? ((Shape)e).OverlapsCircle(probe, 6f)
                : ((NaiveShape)e).OverlapsCircle(probe, 6f);
            if (hit) hits++;
        }
        sw.Stop();
        return (hits, sw.Elapsed.TotalMilliseconds);
    }

    private static double UpdateAll(List<Entity> shapes)
    {
        var sw = Stopwatch.StartNew();
        for (int tick = 0; tick < 100; tick++)
            foreach (Entity e in shapes)
                e.Update(GameConstants.TickDelta);
        sw.Stop();
        return sw.Elapsed.TotalMilliseconds;
    }

    private static void Print(int n, string variant, Result r) =>
        Console.WriteLine($"| {n:N0} | {variant} | {Kb(r.Retained)} | {r.BytesPerShape:F1} | {Kb(r.Allocated)} | " +
                          $"{r.IntrinsicObjects:N0} | {r.CreateMs:F2} | {r.HitMs:F1} | {r.UpdateMs:F1} |");

    private static string Kb(long bytes) => bytes >= 1024 * 1024
        ? $"{bytes / 1024d / 1024d:F2} MB"
        : $"{bytes / 1024d:F1} KB";

    private static string Percent(long without, long with) =>
        without <= 0 ? "-" : $"-{100d * (without - with) / without:F1} %";

    private static string Speedup(double without, double with) =>
        with <= 0 ? "-" : $"x{without / with:F2}";

    private static void ForceFullCollection()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
    }

    private static bool IsRelease()
    {
#if DEBUG
        return false;
#else
        return true;
#endif
    }

    /// <summary>
    /// The shape as it would look WITHOUT the Flyweight pattern: identical behaviour, but every
    /// instance stores its own tuning values and builds its own outline geometry.
    /// </summary>
    private sealed class NaiveShape : Entity
    {
        // Intrinsic state, duplicated in every object.
        public ShapeKind PolygonKind;
        public string Name = "";
        public int Sides;
        public int XpValue;
        public float MaxSpin;
        public float SpinFactor;
        public Vector2[] Outline = [];
        public Vector2[] Normals = [];
        public float[] Offsets = [];

        // Extrinsic state (the same fields the real Shape has).
        public float Rotation;
        public float SpinSpeed;

        public override string Kind => "shape";

        public static NaiveShape Create(ShapeKind kind, int id, Vector2 position, Random rng)
        {
            // The same tuning table the flyweight factory uses, copied into each object.
            (string name, int sides, float radius, float hp, int xp, float maxSpin, float spinFactor) = kind switch
            {
                ShapeKind.Square => ("Square", 4, 18f, 30f, 10, 0.3f, 1f),
                ShapeKind.Triangle => ("Triangle", 3, 24f, 45f, 25, 0.5f, 1f),
                _ => ("Pentagon", 5, 34f, 100f, 130, 0.8f, 0.5f),
            };
            (Vector2[] outline, Vector2[] normals, float[] offsets) = ShapeType.BuildGeometry(sides, radius);

            return new NaiveShape
            {
                Id = id,
                PolygonKind = kind,
                Name = name,
                Sides = sides,
                XpValue = xp,
                MaxSpin = maxSpin,
                SpinFactor = spinFactor,
                Outline = outline,
                Normals = normals,
                Offsets = offsets,
                Position = position,
                Radius = radius,
                MaxHp = hp,
                Hp = hp,
                Rotation = (float)(rng.NextDouble() * MathF.Tau),
                SpinSpeed = (float)((rng.NextDouble() * 2 - 1) * maxSpin),
            };
        }

        public bool OverlapsCircle(Vector2 center, float radius) =>
            ShapeType.PolygonOverlapsCircle(Outline, Normals, Offsets, Position, Rotation, center, radius);

        public override void Update(float dt) => Rotation += SpinSpeed * SpinFactor * dt;

        public override void Accept(IEntityVisitor visitor) { }   // not part of the arena

        protected override EntityDto CreateSnapshot() => new() { Rot = Rotation, Shape = (int)PolygonKind };
    }
}
