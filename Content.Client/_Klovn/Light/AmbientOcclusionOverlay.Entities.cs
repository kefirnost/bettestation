using System.Numerics;
using Content.Client._Klovn.Light;
using Content.Client.Graphics;
using Content.Shared.Construction.Components;
using Content.Shared.Placeable;
using Content.Shared.Physics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Utility;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Client.Light;

// Entity and surface occlusion adapted from https://github.com/Space-Klovns/Klovnstation14/pull/391.
public sealed partial class AmbientOcclusionOverlay
{
    private static readonly ProtoId<ShaderPrototype> SilhouetteShader = "KlovnAmbientOcclusionSilhouette";
    private readonly List<Entity<AmbientOcclusionCasterComponent, TransformComponent>> _casters = new();
    private readonly List<Silhouette> _items = new();
    private readonly List<Silhouette> _contactCasters = new();
    private readonly List<Box2> _surfaces = new();
    private readonly List<Silhouette> _surfaceItems = new();
    private readonly Dictionary<Vector2i, int> _itemsPerTile = new();
    private readonly OverlayResourceCache<SurfaceTextures> _surfaceTextures = new();

    private readonly record struct Silhouette(Entity<SpriteComponent> Sprite, Vector2 Position, Angle Rotation);

    private sealed class SurfaceTextures : IDisposable
    {
        public Texture? Occlusion;
        public Texture? Mask;
        public void Dispose() { }
    }

    private void DrawEntityOcclusion(DrawingHandleWorld handle, MapId map, Box2 bounds, Matrix3x2 worldToTarget, Angle eyeRotation)
    {
        _casters.Clear();
        _items.Clear();
        _contactCasters.Clear();
        _surfaces.Clear();
        _itemsPerTile.Clear();
        _entManager.System<AmbientOcclusionCasterSystem>().QueryAabb(_casters, map, bounds);
        handle.UseShader(_proto.Index(SilhouetteShader).Instance());

        foreach (var (uid, caster, transform) in _casters)
        {
            if (!_entManager.TryGetComponent(uid, out SpriteComponent? sprite) || !sprite.Visible || sprite.Color.A < 0.1f
                || sprite.DrawDepth >= (int) Content.Shared.DrawDepth.DrawDepth.Gasses)
                continue;

            var anchorable = _entManager.TryGetComponent(uid, out AnchorableComponent? anchor)
                && (anchor.Flags & AnchorableFlags.Anchorable) != 0;
            if (sprite.DrawDepth <= (int) Content.Shared.DrawDepth.DrawDepth.HighFloorObjects && !transform.Anchored && !anchorable)
                continue;

            var (position, rotation) = _xformSystem.GetWorldPositionRotation(transform);
            // Objects that can be anchored also cast while loose, provided they block movement.
            if ((transform.Anchored || (anchorable && !caster.IsItem)) && !BlocksMovement(uid))
                continue;
            if (caster.IsItem)
            {
                var tile = new Vector2i((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y));
                _itemsPerTile.TryGetValue(tile, out var count);
                if (count >= 10)
                    continue;
                _itemsPerTile[tile] = count + 1;
            }
            var silhouette = new Silhouette((uid, sprite), position, rotation);
            if (caster.IsItem || transform.Anchored || anchorable)
            {
                _contactCasters.Add(silhouette);
                if (caster.IsItem || (anchorable && !transform.Anchored && !caster.IsSurface))
                    _items.Add(silhouette);
            }
            else
                DrawSilhouette(handle, silhouette, worldToTarget, eyeRotation);

            if (caster.IsSurface && _entManager.TryGetComponent(uid, out PlaceableSurfaceComponent? surface) && surface.IsPlaceable)
                _surfaces.Add(_entManager.System<EntityLookupSystem>().GetWorldAABB(uid));
        }

        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(_proto.Index(UnshadedShader).Instance());
    }

    private bool BlocksMovement(EntityUid uid)
    {
        if (!_entManager.TryGetComponent(uid, out PhysicsComponent? body) || !body.CanCollide
            || !_entManager.TryGetComponent(uid, out FixturesComponent? fixtures))
            return false;

        const int blocking = (int) (CollisionGroup.Impassable | CollisionGroup.MidImpassable);
        foreach (var fixture in fixtures.Fixtures.Values)
        {
            if (fixture.Hard && (fixture.CollisionLayer & blocking) != 0)
                return true;
        }

        return false;
    }

    private void DrawContactOcclusion(DrawingHandleWorld handle, Matrix3x2 matrix, Angle eyeRotation)
    {
        handle.UseShader(_proto.Index(SilhouetteShader).Instance());
        foreach (var caster in _contactCasters)
            DrawSilhouette(handle, caster, matrix, eyeRotation, true);

        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(null);
    }

    private bool DrawSilhouette(DrawingHandleWorld handle, Silhouette silhouette, Matrix3x2 worldToTarget, Angle eyeRotation, bool contact = false)
    {
        var sprite = silhouette.Sprite.Comp;
        var sprites = _entManager.System<SpriteSystem>();
        var angle = (silhouette.Rotation + eyeRotation).Reduced().FlipPositive();
        var cardinal = !sprite.NoRotation && sprite.SnapCardinals ? angle.RoundToCardinalAngle() : Angle.Zero;
        var matrix = sprite.LocalMatrix * Matrix3Helpers.CreateTransform(silhouette.Position, sprite.NoRotation ? -eyeRotation : silhouette.Rotation - cardinal) * worldToTarget;
        var drew = false;

        foreach (var layer in sprite.LayerData)
        {
            if (!layer.Visible || layer.Blank || layer.CopyToShaderParameters != null || layer.ShaderPrototype == SpriteSystem.UnshadedId)
                continue;

            var state = layer.ActualState;
            var direction = state == null ? RsiDirection.South : SpriteComponent.Layer.GetDirection(state.RsiDirections, angle);
            layer.GetLayerDrawMatrix(direction, out var layerMatrix);
            if (sprite.EnableDirectionOverride && state != null)
                direction = sprite.DirectionOverride.Convert(state.RsiDirections);
            direction = direction.OffsetRsiDir(layer.DirOffset);
            var texture = state?.GetFrame(direction, layer.AnimationFrame) ?? layer.Texture ?? sprites.GetFallbackTexture();
            var size = texture.Size / (float) EyeManager.PixelsPerMeter;
            var shape = contact
                ? Matrix3x2.CreateScale(1.12f) * Matrix3x2.CreateTranslation(0f, -0.75f / EyeManager.PixelsPerMeter)
                : Matrix3x2.Identity;
            handle.SetTransform(layerMatrix * shape * matrix);
            handle.DrawTextureRect(texture, Box2.FromDimensions(size / -2f, size));
            drew = true;
        }
        return drew;
    }

    private void DrawSurfaceOcclusion(DrawingHandleWorld handle, IClydeViewport viewport, IRenderTexture target, IRenderTexture blur, Vector2 scale)
    {
        var textures = _surfaceTextures.GetForViewport(viewport, static _ => new SurfaceTextures());
        textures.Occlusion = null;
        textures.Mask = null;
        _surfaceItems.Clear();
        foreach (var item in _items)
        {
            foreach (var surface in _surfaces)
            {
                if (!surface.Contains(item.Position))
                    continue;
                _surfaceItems.Add(item);
                break;
            }
        }

        if (_surfaceItems.Count == 0)
            return;

        var eye = viewport.Eye!;
        var matrix = target.GetWorldToLocalMatrix(eye, scale);
        handle.RenderInRenderTarget(target, () =>
        {
            handle.UseShader(_proto.Index(SilhouetteShader).Instance());
            foreach (var item in _surfaceItems)
                DrawSilhouette(handle, item, matrix, eye.Rotation, true);
        }, Color.Transparent);
        _clyde.BlurRenderTarget(viewport, target, blur, eye, ContactBlurMultiplier);
        handle.RenderInRenderTarget(blur, () =>
        {
            handle.UseShader(_proto.Index(SilhouetteShader).Instance());
            foreach (var (uid, caster, transform) in _casters)
            {
                if (!caster.IsSurface || !_entManager.TryGetComponent(uid, out SpriteComponent? sprite)
                    || !_entManager.TryGetComponent(uid, out PlaceableSurfaceComponent? surface) || !surface.IsPlaceable || !sprite.Visible)
                    continue;
                var (position, rotation) = _xformSystem.GetWorldPositionRotation(transform);
                DrawSilhouette(handle, new Silhouette((uid, sprite), position, rotation), matrix, eye.Rotation);
            }
        }, Color.Transparent);
        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(null);
        textures.Occlusion = target.Texture;
        textures.Mask = blur.Texture;
    }

    public bool TryTakeSurfaceTextures(IClydeViewport viewport, out Texture occlusion, out Texture mask)
    {
        var textures = _surfaceTextures.GetForViewport(viewport, static _ => new SurfaceTextures());
        occlusion = textures.Occlusion!;
        mask = textures.Mask!;
        textures.Occlusion = null;
        textures.Mask = null;
        return occlusion != null && mask != null;
    }

}
