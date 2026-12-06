using System.Numerics;
using DeepIo.Server.Events;
using DeepIo.Server.Visitors;
using DeepIo.Shared;

namespace DeepIo.Server.Entities;

/// <summary>
/// Base class for everything that lives in the arena.
///
/// Subclasses own their per-tick behaviour (<see cref="Update"/>) and supply
/// their type-specific snapshot fields through <see cref="CreateSnapshot"/>.
/// </summary>
public abstract class Entity
{
    private int _id;
    public int Id { get => _id; init => _id = value; }

    // Only the prototype spawn path reassigns identity before insertion into the world.
    internal void AssignSpawnId(int id) => _id = id;
    public Vector2 Position;
    public Vector2 Velocity;
    public float Radius;
    public float Hp;
    public float MaxHp;

    public bool Dead => Hp <= 0f;

    /// <summary>
    /// Where this entity reports damage and destruction. Set by <c>GameWorld</c> when the entity
    /// enters the arena; while null (e.g. in a unit test) the entity is simply unobserved.
    /// </summary>
    public IGameSubject? EventBus { get; set; }

    /// <summary>Wire discriminator: "tank" | "shape" | "bullet".</summary>
    public abstract string Kind { get; }

    /// <summary>Advances this entity by <paramref name="dt"/> seconds. Default: straight-line motion.</summary>
    public virtual void Update(float dt) => Position += Velocity * dt;

    /// <summary>
    /// Applies damage, notifies observers, and reports whether this hit was the killing blow.
    /// What a kill is worth (XP, leaderboard, achievements, kill feed) is up to the observers.
    /// </summary>
    public bool ApplyDamage(float amount, Entity? attacker = null)
    {
        if (Dead) return false;
        amount = FilterIncomingDamage(amount);
        if (amount <= 0f) return false;
        Hp -= amount;

        EventBus?.Notify(new EntityDamagedEvent(this, attacker, amount));
        if (!Dead) return false;

        EventBus?.Notify(new EntityDestroyedEvent(this, attacker));
        OnKilled();
        return true;
    }

    /// <summary>How much of an incoming hit lands. Default: all of it.</summary>
    protected virtual float FilterIncomingDamage(float amount) => amount;

    /// <summary>Runs after the killing blow has been reported to observers.</summary>
    protected virtual void OnKilled() { }

    public void Heal(float amount) => Hp = MathF.Min(MaxHp, Hp + amount);

    public void Kill() => Hp = 0f;

    /// <summary>
    /// Visitor: double dispatch. Each concrete entity calls the visitor method for its own
    /// type, so operations over the arena live in visitor classes, not in the entities.
    /// </summary>
    public abstract void Accept(IEntityVisitor visitor);

    /// <summary>Template Method: projects type-specific fields, then fills in the common fields.</summary>
    public EntityDto ToDto() => CreateSnapshot() with
    {
        Id = Id,
        Kind = Kind,
        X = Position.X,
        Y = Position.Y,
        R = Radius,
        Hp = Hp,
        MaxHp = MaxHp,
    };

    /// <summary>Creates the type-specific part of a snapshot; ToDto fills in the common fields.</summary>
    protected abstract EntityDto CreateSnapshot();

    protected static Vector2 ClampToArena(Vector2 p, float radius)
    {
        float half = GameConstants.ArenaSize * 0.5f;
        p.X = Math.Clamp(p.X, -half + radius, half - radius);
        p.Y = Math.Clamp(p.Y, -half + radius, half - radius);
        return p;
    }
}
