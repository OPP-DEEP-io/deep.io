using DeepIo.Client.Rendering;

namespace DeepIo.Client.Hud;

internal sealed class HudGroup(IHudMediator mediator) : HudComponent(mediator)
{
    private readonly List<HudComponent> _children = [];

#if TRANSPARENT_HUD
    public override void Add(HudComponent child) => _children.Add(child);
#else
    public void Add(HudComponent child) => _children.Add(child);
#endif

    public override void Update(HudFrame frame)
    {
        foreach (HudComponent child in _children) child.Update(frame);
    }

    public override void Draw(IRenderBackend backend)
    {
        // The frontmost component handles input first and paints last.
        for (int i = _children.Count - 1; i >= 0; i--) _children[i].Draw(backend);
    }
}
