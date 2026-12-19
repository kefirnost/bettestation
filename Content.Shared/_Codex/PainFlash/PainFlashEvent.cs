using Robust.Shared.Timing;
using Content.Shared.FixedPoint;
using Robust.Shared.Serialization;

namespace Content.Shared._Codex.PainFlash;

[Serializable, NetSerializable]
public sealed class PainFlashEvent(FixedPoint2 damage, GameTick tick) : EntityEventArgs
{
    public FixedPoint2 Damage = damage;
    public GameTick Tick = tick;
}

