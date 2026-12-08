using DeepIo.Server.Entities;
using DeepIo.Server.Visitors;

namespace DeepIo.Server.Events.Observers;

/// <summary>
/// Pays out XP for kills. Collision code only deals damage; whoever lands the killing blow
/// gets the victim's bounty here. When the payout crosses a level threshold the tank
/// publishes <see cref="PlayerLeveledUpEvent"/> back onto the bus for the others.
/// </summary>
public sealed class XpAwardObserver : IGameObserver
{
    public const int TankKillXp = KillRewardVisitor.TankKillXp;

    // Visitor: the victim tells the visitor what it is (double dispatch) instead of a type switch here.
    private readonly KillRewardVisitor _rewards = new();

    public void OnNotify(GameEvent gameEvent)
    {
        if (gameEvent is not EntityDestroyedEvent { Killer: Tank killer } destroyed) return;

        int xp = _rewards.RewardFor(destroyed.Victim);
        if (xp == 0) return;

        killer.AwardXp(xp);
    }
}
