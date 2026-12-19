using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._Codex.Particles;

[Serializable, NetSerializable]
public sealed class FluidParticlesEvent(NetCoordinates coordinates, Color color, float amount, bool burst, Vector2 direction) : EntityEventArgs
{
    public readonly NetCoordinates Coordinates = coordinates;
    public readonly Color Color = color;
    public readonly float Amount = amount;
    public readonly bool Burst = burst;
    public readonly Vector2 Direction = direction;
}

[ByRefEvent]
public readonly record struct BleedParticlesRequestedEvent(float Amount, EntityUid? Origin);
