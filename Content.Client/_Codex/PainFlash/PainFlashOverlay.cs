using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Timing;

namespace Content.Client._Codex.PainFlash;

public sealed partial class PainFlashOverlay : Overlay
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IPlayerManager _players = default!;
    private float _pain;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public PainFlashOverlay()
    {
        IoCManager.InjectDependencies(this);
    }

    public void AddPain(float damage) => _pain = Math.Clamp(_pain + damage, 5f, 100f);
    public void Reset() => _pain = 0f;

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        _pain = Math.Max(0f, _pain - args.DeltaSeconds * 40f);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_pain <= 0f || !_entities.TryGetComponent(_players.LocalEntity, out EyeComponent? eye)
            || args.Viewport.Eye != eye.Eye)
            return;

        args.WorldHandle.DrawRect(args.WorldBounds, Color.Red.WithAlpha(_pain / 100f * 0.4f));
    }
}
