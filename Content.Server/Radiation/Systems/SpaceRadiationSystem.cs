using Content.Shared.CCVar;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Server.Radiation.Systems;

/// <summary>
/// Applies the ambient radiation hazard to living entities in open space.
/// Grid membership is used as the space check so decompression inside a station or shuttle
/// does not expose occupants to this background radiation.
/// </summary>
public sealed partial class SpaceRadiationSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    private static readonly ProtoId<DamageTypePrototype> RadiationDamageTypeId = "Radiation";
    private DamageTypePrototype _radiationType = default!;
    private float _damagePerSecond = 0.65f;
    private float _accumulator;

    public override void Initialize()
    {
        base.Initialize();

        _radiationType = ProtoMan.Index(RadiationDamageTypeId);
        Subs.CVar(_cfg, CCVars.RadiationSpaceDamagePerSecond, value => _damagePerSecond = value, true);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_damagePerSecond <= 0f)
            return;

        _accumulator += frameTime;
        if (_accumulator < 1f)
            return;

        var elapsed = _accumulator;
        _accumulator = 0f;
        var radiationDamage = new DamageSpecifier(_radiationType, FixedPoint2.New(_damagePerSecond * elapsed));

        var query = EntityQueryEnumerator<TransformComponent, DamageableComponent, MobStateComponent>();
        while (query.MoveNext(out var uid, out var xform, out var damageable, out var mobState))
        {
            if (xform.GridUid is not null || mobState.CurrentState == MobState.Dead)
                continue;

            // DamageableSystem relays DamageModifyEvent through inventory, applying worn armor.
            _damageable.TryChangeDamage((uid, damageable), radiationDamage);
        }
    }
}
