using System.Text;
using DeepIo.Server.Entities;
using DeepIo.Shared;

namespace DeepIo.Server.Visitors;

/// <summary>
/// Concrete visitor #4: gathers a summary of the arena for the console <c>stats</c> command.
/// It is a purely new operation: adding it did not change Tank, Bullet or Shape.
/// </summary>
public sealed class ArenaStatsVisitor : IEntityVisitor
{
    private readonly Dictionary<ShapeKind, int> _shapesByKind = new();
    private readonly Dictionary<TankLifeState, int> _tanksByState = new();
    private readonly Dictionary<int, int> _bulletsByOwner = new();

    public int Tanks { get; private set; }
    public int Shapes { get; private set; }
    public int Bullets { get; private set; }

    /// <summary>XP still lying around in polygons.</summary>
    public int XpOnMap { get; private set; }

    /// <summary>Sum of current HP over all living tanks.</summary>
    public float TankHp { get; private set; }

    public int HighestLevel { get; private set; }

    public IReadOnlyDictionary<ShapeKind, int> ShapesByKind => _shapesByKind;
    public IReadOnlyDictionary<TankLifeState, int> TanksByState => _tanksByState;
    public IReadOnlyDictionary<int, int> BulletsByOwner => _bulletsByOwner;

    public void VisitTank(Tank tank)
    {
        Tanks++;
        _tanksByState[tank.State.Kind] = _tanksByState.GetValueOrDefault(tank.State.Kind) + 1;
        if (!tank.Dead) TankHp += tank.Hp;
        HighestLevel = Math.Max(HighestLevel, tank.Level);
    }

    public void VisitBullet(Bullet bullet)
    {
        Bullets++;
        _bulletsByOwner[bullet.OwnerId] = _bulletsByOwner.GetValueOrDefault(bullet.OwnerId) + 1;
    }

    public void VisitShape(Shape shape)
    {
        Shapes++;
        _shapesByKind[shape.PolygonKind] = _shapesByKind.GetValueOrDefault(shape.PolygonKind) + 1;
        if (!shape.Dead) XpOnMap += shape.XpValue;
    }

    public string Report()
    {
        var text = new StringBuilder();
        text.Append($"entities: {Tanks + Shapes + Bullets} (tanks {Tanks}, shapes {Shapes}, bullets {Bullets})");
        text.Append("\nshapes: ").Append(Join(_shapesByKind)).Append($"  xp on map: {XpOnMap}");
        text.Append("\ntanks: ").Append(Join(_tanksByState)).Append($"  total hp: {TankHp:F0}  top level: {HighestLevel}");
        if (_bulletsByOwner.Count > 0)
        {
            var (owner, count) = _bulletsByOwner.MaxBy(p => p.Value);
            text.Append($"\nbullets in flight: {Bullets}, most from #{owner} ({count})");
        }
        return text.ToString();
    }

    private static string Join<TKey>(Dictionary<TKey, int> counts) where TKey : notnull =>
        counts.Count == 0 ? "none" : string.Join(", ", counts.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value}"));
}
