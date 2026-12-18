using System.Numerics;
using Content.Client.Effects;
using Content.Shared.Construction.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Item;
using Content.Shared.Placeable;
using Robust.Client.GameObjects;
using Robust.Shared.ComponentTrees;
using Robust.Shared.Containers;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;

namespace Content.Client._Klovn.Light;

public sealed partial class AmbientOcclusionCasterSystem : ComponentTreeSystem<AmbientOcclusionCasterTreeComponent, AmbientOcclusionCasterComponent>
{
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private EntityQuery<SpriteComponent> _spriteQuery = default!;
    [Dependency] private EntityQuery<OccluderComponent> _occluderQuery = default!;
    [Dependency] private EntityQuery<MobStateComponent> _mobQuery = default!;
    [Dependency] private EntityQuery<EffectVisualsComponent> _effectQuery = default!;
    [Dependency] private EntityQuery<ItemComponent> _itemQuery = default!;
    [Dependency] private EntityQuery<PlaceableSurfaceComponent> _surfaceQuery = default!;
    [Dependency] private EntityQuery<PhysicsComponent> _physicsQuery = default!;
    [Dependency] private EntityQuery<AnchorableComponent> _anchorableQuery = default!;

    protected override bool DoFrameUpdate => true;
    protected override bool DoTickUpdate => false;
    protected override bool Recursive => false;

    public override void Initialize()
    {
        base.Initialize();
        EntityManager.EntityInitialized += OnEntityInitialized;
    }

    public override void Shutdown()
    {
        EntityManager.EntityInitialized -= OnEntityInitialized;
        base.Shutdown();
    }

    protected override Box2 ExtractAabb(in ComponentTreeEntry<AmbientOcclusionCasterComponent> entry, Vector2 pos, Angle rot)
    {
        if (!_spriteQuery.TryComp(entry.Uid, out var sprite))
            return new Box2(pos, pos);

        return _sprites.CalculateBounds((entry.Uid, sprite), pos, rot, default).CalcBoundingBox();
    }

    private void OnEntityInitialized(Entity<MetaDataComponent> entity)
    {
        var uid = entity.Owner;
        if (!_spriteQuery.TryComp(uid, out var sprite)
            || (sprite.DrawDepth <= (int) Content.Shared.DrawDepth.DrawDepth.HighFloorObjects
                && !_physicsQuery.HasComp(uid) && !_anchorableQuery.HasComp(uid))
            || sprite.DrawDepth >= (int) Content.Shared.DrawDepth.DrawDepth.Gasses
            || _occluderQuery.HasComp(uid) || _mobQuery.HasComp(uid) || _effectQuery.HasComp(uid))
            return;

        var caster = AddComp<AmbientOcclusionCasterComponent>(uid);
        caster.IsItem = _itemQuery.HasComp(uid);
        caster.IsSurface = _surfaceQuery.HasComp(uid);
        caster.InContainer = (entity.Comp.Flags & MetaDataFlags.InContainer) != 0;
    }

    [SubscribeLocalEvent]
    private void OnInserted(EntityUid uid, AmbientOcclusionCasterComponent component, EntGotInsertedIntoContainerMessage args)
    {
        component.InContainer = true;
        QueueTreeUpdate(uid, component);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(EntityUid uid, AmbientOcclusionCasterComponent component, EntGotRemovedFromContainerMessage args)
    {
        component.InContainer = false;
        QueueTreeUpdate(uid, component);
    }
}
