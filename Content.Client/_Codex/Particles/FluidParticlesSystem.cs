using Content.Shared._Codex.Particles;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Client._Codex.Particles;

public sealed partial class FluidParticlesSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    private FluidParticlesOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlay = new FluidParticlesOverlay(EntityManager.System<Robust.Client.Physics.PhysicsSystem>(), EntityManager.System<SpriteSystem>());
        _overlays.AddOverlay(_overlay);
        SubscribeNetworkEvent<FluidParticlesEvent>(OnParticles);
    }

    private void OnParticles(FluidParticlesEvent ev)
    {
        var coordinates = GetCoordinates(ev.Coordinates);
        if (!coordinates.IsValid(EntityManager))
            return;

        _overlay.Add(_transform.ToMapCoordinates(coordinates), ev.Color, ev.Amount, ev.Burst, ev.Direction);
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<FluidParticlesOverlay>();
        base.Shutdown();
    }
}
