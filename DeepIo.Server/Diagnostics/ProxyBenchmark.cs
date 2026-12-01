using System.Diagnostics;
using System.Numerics;
using System.Runtime;
using System.Runtime.InteropServices;
using DeepIo.Server.Factories;
using DeepIo.Server.Prototypes;
using DeepIo.Shared;

namespace DeepIo.Server.Diagnostics;

internal static class ProxyBenchmark
{
    private const int Iterations = 2_000;
    private const int Samples = 7;

    public static void Run()
    {
        var assembler = new TankAssembler();
        Console.WriteLine($"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.RuntimeIdentifier}, server GC: {GCSettings.IsServerGC}");
        Console.WriteLine($"{Samples} batches of {Iterations} operations. Median elapsed time per operation.");
        Console.WriteLine("Mode       Operation              ns/op   allocated B/op");
        foreach (PrototypeMode mode in Enum.GetValues<PrototypeMode>())
        {
            TankPrototypeRegistry Create() => new(assembler, mode);
            var ready = Create();
            Spawn(ready);
            Measure(mode, "construct", () => GC.KeepAlive(Create()));
            Measure(mode, "construct + spawn", () => Spawn(Create()));
            Measure(mode, "warm spawn", () => Spawn(ready));
            var archetypes = Enum.GetValues<TankArchetype>();
            foreach (int used in new[] { 0, 1, archetypes.Length })
                Console.WriteLine($"           retained B/registry ({used} archetypes used): {RetainedBytes(Create, archetypes, used):F0}");
        }
    }

    private static void Spawn(TankPrototypeRegistry registry) =>
        GC.KeepAlive(registry.Spawn(1, "Bot", TankArchetype.Basic, Vector2.Zero));

    private static void Measure(PrototypeMode mode, string operation, Action run)
    {
        for (int i = 0; i < Iterations; i++) run();
        var samples = new (double Nanoseconds, double Bytes)[Samples];
        for (int batch = 0; batch < Samples; batch++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < Iterations; i++) run();
            TimeSpan elapsed = Stopwatch.GetElapsedTime(start);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            samples[batch] = (elapsed.TotalNanoseconds / Iterations, (double)bytes / Iterations);
        }
        Array.Sort(samples);
        var median = samples[Samples / 2];
        Console.WriteLine($"{mode,-10} {operation,-20} {median.Nanoseconds,8:F0} {median.Bytes,16:F0}");
    }

    private static double RetainedBytes(Func<TankPrototypeRegistry> create, TankArchetype[] archetypes, int used)
    {
        var registries = new TankPrototypeRegistry[Iterations];
        long before = GC.GetTotalMemory(forceFullCollection: true);
        for (int i = 0; i < registries.Length; i++)
        {
            registries[i] = create();
            for (int j = 0; j < used; j++)
                GC.KeepAlive(registries[i].Spawn(j, "Bot", archetypes[j], Vector2.Zero));
        }
        long after = GC.GetTotalMemory(forceFullCollection: true);
        GC.KeepAlive(registries);
        return (double)(after - before) / registries.Length;
    }
}
