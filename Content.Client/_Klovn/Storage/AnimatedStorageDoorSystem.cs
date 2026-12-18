using System.Numerics;
using Content.Client.Storage.Visualizers;
using Content.Shared.Storage;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Timing;

namespace Content.Client._Klovn.Storage;

// Door swing adapted from https://github.com/Space-Klovns/Klovnstation14/pull/391.
public sealed partial class AnimatedStorageDoorSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private IGameTiming _timing = default!;

    [SubscribeLocalEvent(after: [typeof(EntityStorageVisualizerSystem)])]
    private void OnAppearanceChange(Entity<AnimatedStorageDoorVisualsComponent> entity, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null || !args.TryGetData<bool>(StorageVisuals.Open, out var open)
            || !TryComp<EntityStorageVisualsComponent>(entity, out var visuals)
            || visuals.StateDoorClosed == null || visuals.StateDoorOpen == null
            || !_sprites.TryGetLayer((entity.Owner, args.Sprite), StorageVisualLayers.Door, out var layer, logMissing: false))
            return;

        var comp = entity.Comp;
        if (comp.Open == open)
            return;

        var wasInitialized = comp.Open.HasValue;
        comp.Open = open;
        if (!wasInitialized || comp.Duration <= TimeSpan.Zero)
        {
            comp.Progress = open ? 1f : 0f;
            return;
        }

        if (!HasComp<AnimatedStorageDoorMovingComponent>(entity.Owner) || comp.Layer != layer)
        {
            comp.Layer = layer;
            comp.OriginalMatrix = layer.LocalMatrix;
        }

        comp.StartProgress = comp.Progress;
        comp.StartTime = _timing.RealTime;
        EnsureComp<AnimatedStorageDoorMovingComponent>(entity.Owner);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        var query = EntityQueryEnumerator<AnimatedStorageDoorMovingComponent, AnimatedStorageDoorVisualsComponent, EntityStorageVisualsComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out _, out var comp, out var visuals, out var sprite))
        {
            if (comp.Layer == null || !_sprites.TryGetLayer((uid, sprite), StorageVisualLayers.Door, out var layer, logMissing: false)
                || layer != comp.Layer || visuals.StateDoorClosed == null || visuals.StateDoorOpen == null)
            {
                RemCompDeferred<AnimatedStorageDoorMovingComponent>(uid);
                comp.Layer = null;
                continue;
            }

            var elapsed = (float)((_timing.RealTime - comp.StartTime) / comp.Duration);
            var target = comp.Open == true ? 1f : 0f;
            comp.Progress = target > comp.StartProgress
                ? Math.Min(target, comp.StartProgress + elapsed)
                : Math.Max(target, comp.StartProgress - elapsed);

            if (comp.Progress == target)
            {
                layer.LocalMatrix = comp.OriginalMatrix;
                _sprites.LayerSetRsiState((uid, sprite), StorageVisualLayers.Door, target == 1f ? visuals.StateDoorOpen : visuals.StateDoorClosed);
                _sprites.LayerSetVisible((uid, sprite), StorageVisualLayers.Door, true);
                comp.Layer = null;
                RemCompDeferred<AnimatedStorageDoorMovingComponent>(uid);
                continue;
            }

            var angle = comp.Progress * comp.MaxAngle;
            var hinge = comp.HingePixels / EyeManager.PixelsPerMeter;
            Matrix3x2 swing;
            if (angle < 90f)
            {
                _sprites.LayerSetRsiState((uid, sprite), StorageVisualLayers.Door, visuals.StateDoorClosed);
                var radians = MathHelper.DegreesToRadians(angle);
                swing = new Matrix3x2(MathF.Cos(radians), -MathF.Sin(radians) * comp.Squish, 0f, 1f, 0f, 0f);
            }
            else
            {
                _sprites.LayerSetRsiState((uid, sprite), StorageVisualLayers.Door, visuals.StateDoorOpen);
                var maxCos = MathF.Cos(MathHelper.DegreesToRadians(comp.MaxAngle));
                var width = MathF.Cos(MathHelper.DegreesToRadians(angle)) / Math.Min(-0.001f, maxCos);
                swing = Matrix3x2.CreateScale(width, 1f);
            }

            _sprites.LayerSetVisible((uid, sprite), StorageVisualLayers.Door, true);
            layer.LocalMatrix = comp.OriginalMatrix * Matrix3x2.CreateTranslation(-hinge, 0f) * swing * Matrix3x2.CreateTranslation(hinge, 0f);
        }
    }
}
