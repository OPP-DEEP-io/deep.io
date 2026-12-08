using DeepIo.Server.Entities;

namespace DeepIo.Server.Visitors;

/// <summary>
/// Concrete visitor #3: works out the XP bounty for destroying an entity. A shape pays the
/// bounty stored in its flyweight, a tank pays a flat bounty and a bullet pays nothing.
/// </summary>
public sealed class KillRewardVisitor : IEntityVisitor
{
    public const int TankKillXp = 100;

    public int Reward { get; private set; }

    /// <summary>Convenience: visits <paramref name="victim"/> and returns its bounty.</summary>
    public int RewardFor(Entity victim)
    {
        Reward = 0;
        victim.Accept(this);
        return Reward;
    }

    public void VisitTank(Tank tank) => Reward = TankKillXp;

    public void VisitBullet(Bullet bullet) => Reward = 0;

    public void VisitShape(Shape shape) => Reward = shape.XpValue;
}
