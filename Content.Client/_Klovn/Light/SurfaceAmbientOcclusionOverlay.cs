using Content.Client.Light;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Client._Klovn.Light;

public sealed partial class SurfaceAmbientOcclusionOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> MaskShader = "KlovnAmbientOcclusionMask";
    private readonly AmbientOcclusionOverlay _ambient;
    private readonly ShaderInstance _mask;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

    public SurfaceAmbientOcclusionOverlay(AmbientOcclusionOverlay ambient)
    {
        IoCManager.InjectDependencies(this);
        _ambient = ambient;
        _mask = IoCManager.Resolve<IPrototypeManager>().Index(MaskShader).InstanceUnique();
        ZIndex = (int) Content.Shared.DrawDepth.DrawDepth.SmallObjects;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!_ambient.TryTakeSurfaceTextures(args.Viewport, out var occlusion, out var mask))
            return;

        _mask.SetParameter("MASK", mask);
        args.WorldHandle.UseShader(_mask);
        args.WorldHandle.DrawTextureRect(occlusion, args.WorldBounds, _ambient.OcclusionColor);
        args.WorldHandle.UseShader(null);
    }

    protected override void DisposeBehavior()
    {
        _mask.Dispose();
        base.DisposeBehavior();
    }
}
