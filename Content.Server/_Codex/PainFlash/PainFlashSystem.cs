using Content.Shared._Codex.PainFlash;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DamageOverlay;
using Robust.Shared.Timing;

namespace Content.Server._Codex.PainFlash;

public sealed partial class PainFlashSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent]
    private void OnDamageChanged(Entity<DamageOverlayComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.InterruptsDoAfters || args.DamageDelta is null)
            return;

        var damage = DamageSpecifier.GetPositive(args.DamageDelta).GetTotal();
        if (damage > 0)
            RaiseNetworkEvent(new PainFlashEvent(damage, _timing.CurTick), ent.Owner);
    }
}
