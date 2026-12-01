using DeepIo.Server.Entities;

namespace DeepIo.Server.Prototypes;

internal enum PrototypeMode { Direct, Delayed, Protected, Counted }

internal sealed class LazyTankPrototype(Func<Tank> create) : IPrototype<Tank>
{
    private readonly Lazy<Tank> _template = new(create);

    public Tank Clone(CopyDepth depth = CopyDepth.Deep) => _template.Value.Clone(depth);
}

internal sealed class ProtectedTankPrototype(Tank template) : IPrototype<Tank>
{
    public Tank Clone(CopyDepth depth = CopyDepth.Deep) =>
        depth == CopyDepth.Deep ? template.Clone(depth)
            : throw new InvalidOperationException("This template only permits independent deep copies.");
}

internal sealed class CountingTankPrototype(Tank template) : IPrototype<Tank>
{
    public int Copies { get; private set; }

    public Tank Clone(CopyDepth depth = CopyDepth.Deep)
    {
        Tank copy = template.Clone(depth);
        Copies++;
        return copy;
    }
}
