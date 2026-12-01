using System.Numerics;
using DeepIo.Server.Entities;
using DeepIo.Server.Factories;
using DeepIo.Shared;

namespace DeepIo.Server.Prototypes;

public sealed class TankPrototypeRegistry
{
    private readonly Dictionary<TankArchetype, IPrototype<Tank>> _prototypes;

    public TankPrototypeRegistry(TankAssembler assembler) : this(assembler, PrototypeMode.Delayed) { }

    internal TankPrototypeRegistry(TankAssembler assembler, PrototypeMode mode)
    {
        _prototypes = assembler.Factories.ToDictionary(
            factory => factory.Archetype,
            factory => CreatePrototype(factory.Archetype));

        IPrototype<Tank> CreatePrototype(TankArchetype archetype)
        {
            Tank Build() => assembler.AssembleBot(0, "", "Bot template", archetype, Vector2.Zero);
            return mode switch
            {
                PrototypeMode.Direct => Build(),
                PrototypeMode.Delayed => new LazyTankPrototype(Build),
                PrototypeMode.Protected => new ProtectedTankPrototype(Build()),
                PrototypeMode.Counted => new CountingTankPrototype(Build()),
                _ => throw new ArgumentOutOfRangeException(nameof(mode)),
            };
        }
    }

    public Tank Spawn(int id, string name, TankArchetype archetype, Vector2 position)
    {
        IPrototype<Tank> prototype = _prototypes.GetValueOrDefault(archetype)
            ?? _prototypes[TankArchetype.Basic];
        Tank copy = prototype.Clone();
        copy.AssignSpawnId(id);
        copy.Name = name;
        copy.ConnectionId = $"bot:{id}";
        copy.Position = position;
        return copy;
    }
}
