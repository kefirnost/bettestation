using System.Numerics;
using Content.Shared._Codex.Particles;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Gibbing;
using Content.Server.Decals;
using Robust.Shared.Player;
using Robust.Shared.Map;
using Robust.Shared.Random;

namespace Content.Server._Codex.Particles;

public sealed partial class FluidParticlesSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private DecalSystem _decals = default!;
    [Dependency] private IRobustRandom _random = default!;

    [SubscribeLocalEvent]
    private void OnBleedParticles(Entity<BloodstreamComponent> ent, ref BleedParticlesRequestedEvent args)
    {
        var direction = Vector2.Zero;
        if (args.Origin is { } origin && TryComp(origin, out TransformComponent? originTransform))
        {
            var target = _transform.GetMapCoordinates(ent.Owner);
            var source = _transform.GetMapCoordinates(origin, xform: originTransform);
            var delta = target.Position - source.Position;
            if (target.MapId == source.MapId && delta.LengthSquared() > 0.0001f)
                direction = Vector2.Normalize(delta);
        }

        SendParticles(ent, Math.Clamp(args.Amount / 15f, 0.3f, 3f), false, direction);
    }

    [SubscribeLocalEvent]
    private void OnGibbed(Entity<BloodstreamComponent> ent, ref BeingGibbedEvent args)
    {
        SendParticles(ent, 1f, true, Vector2.Zero);
    }

    private void SendParticles(Entity<BloodstreamComponent> ent, float amount, bool burst, Vector2 direction)
    {
        if (!_solutions.ResolveSolution(ent.Owner, ent.Comp.BloodSolutionName, ref ent.Comp.BloodSolution, out var solution))
            return;

        var coordinates = Transform(ent.Owner).Coordinates;
        var ev = new FluidParticlesEvent(GetNetCoordinates(coordinates), solution.GetColor(ProtoMan), amount, burst, direction);
        RaiseNetworkEvent(ev, Filter.Pvs(coordinates, entityMan: EntityManager));
        AddFloorSplatter(ent.Owner, solution.GetColor(ProtoMan), direction, burst);
    }

    private void AddFloorSplatter(EntityUid uid, Color color, Vector2 direction, bool burst)
    {
        if (!TryComp(uid, out TransformComponent? transform) || transform.GridUid is not { } grid
            || !TryComp(uid, out MetaDataComponent? metadata) || (metadata.Flags & MetaDataFlags.InContainer) != 0)
            return;

        var position = Vector2.Transform(_transform.GetMapCoordinates(uid).Position, _transform.GetInvWorldMatrix(grid));
        var localDirection = Vector2.TransformNormal(direction, _transform.GetInvWorldMatrix(grid));
        var count = burst ? 3 : 1;
        for (var i = 0; i < count; i++)
        {
            var offset = localDirection.LengthSquared() > 0.001f && !burst
                ? localDirection * _random.NextFloat(0.25f, 0.7f) + _random.NextAngle().ToVec() * 0.15f
                : _random.NextAngle().ToVec() * _random.NextFloat(0.1f, 0.8f);
            var spot = position + offset;
            if (_decals.GetDecalsInRange(grid, spot, 0.8f,
                    d => d.Id.StartsWith("CodexBloodSplatter", StringComparison.Ordinal)).Count >= 4)
                continue;

            _decals.TryAddDecal($"CodexBloodSplatter{_random.Next(1, 7)}", new EntityCoordinates(grid, spot), out _,
                color.WithAlpha(color.A * 0.65f), _random.NextAngle(), 5, true);
        }
    }
}
