using Content.Shared._Codex.PainFlash;
using Content.Shared.CCVar;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DamageOverlay;
using Content.Shared.FixedPoint;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client._Codex.PainFlash;

public sealed partial class PainFlashSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;
    private readonly PainFlashOverlay _overlay = new();
    private readonly List<(FixedPoint2 Damage, GameTick Tick)> _predicted = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<PainFlashEvent>(OnFlash);
        SubscribeLocalEvent<DamageOverlayComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnDetached);
    }

    private void OnFlash(PainFlashEvent ev)
    {
        if (_predicted.Remove((ev.Damage, ev.Tick)))
            return;

        ShowFlash(ev.Damage);
    }

    private void OnDamageChanged(Entity<DamageOverlayComponent> ent, ref DamageChangedEvent args)
    {
        if (_player.LocalEntity != ent.Owner || _timing.ApplyingState || !_timing.IsFirstTimePredicted
            || !args.InterruptsDoAfters || args.DamageDelta is null || !FlashesEnabled())
            return;

        var damage = DamageSpecifier.GetPositive(args.DamageDelta).GetTotal();
        if (damage <= 0)
            return;

        _predicted.Add((damage, _timing.CurTick));
        ShowFlash(damage);
    }

    private bool FlashesEnabled() => !_config.GetCVar(CCVars.ReducedMotion) && !_config.GetCVar(CCVars.DisableFlashEffect);

    private void ShowFlash(FixedPoint2 damage)
    {
        if (!FlashesEnabled())
            return;

        if (!_overlays.HasOverlay<PainFlashOverlay>())
            _overlays.AddOverlay(_overlay);
        _overlay.AddPain(damage.Float());
    }

    private void OnDetached(LocalPlayerDetachedEvent ev)
    {
        _overlay.Reset();
        _predicted.Clear();
        _overlays.RemoveOverlay<PainFlashOverlay>();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var tick = _timing.CurTick.Value;
        _predicted.RemoveAll(p => tick > p.Tick.Value && tick - p.Tick.Value > 256);
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<PainFlashOverlay>();
        base.Shutdown();
    }
}
