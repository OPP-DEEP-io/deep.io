using System.Collections;
using System.Collections.Concurrent;
using DeepIo.Server.Ai;
using DeepIo.Server.Entities;

namespace DeepIo.Server.World;

internal abstract class TankSource : IEnumerable<Tank>
{
    public abstract IEnumerator<Tank> GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

internal sealed class ArenaTanks(Dictionary<int, Entity> entities) : TankSource
{
    public override IEnumerator<Tank> GetEnumerator()
    {
        foreach (Entity entity in entities.Values)
            if (entity is Tank tank)
                yield return tank;
    }
}

internal sealed class BotTanks(List<BotBrain> bots) : TankSource
{
    public override IEnumerator<Tank> GetEnumerator()
    {
        for (int i = 0; i < bots.Count; i++)
            yield return bots[i].Tank;
    }
}

/// <summary>Each successful MoveNext removes one join. Only the game loop drains this source.</summary>
internal sealed class PendingTankJoins : TankSource
{
    private readonly ConcurrentQueue<Tank> _queue = new();

    public void Enqueue(Tank tank) => _queue.Enqueue(tank);

    public override IEnumerator<Tank> GetEnumerator()
    {
        while (_queue.TryDequeue(out var tank))
            yield return tank;
    }
}
