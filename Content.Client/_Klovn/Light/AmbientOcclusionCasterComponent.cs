using Robust.Shared.ComponentTrees;
using Robust.Shared.Physics;

namespace Content.Client._Klovn.Light;

[RegisterComponent]
public sealed partial class AmbientOcclusionCasterComponent : Component, IComponentTreeEntry<AmbientOcclusionCasterComponent>
{
    public bool IsItem;
    public bool IsSurface;
    public EntityUid? TreeUid { get; set; }
    public DynamicTree<ComponentTreeEntry<AmbientOcclusionCasterComponent>>? Tree { get; set; }
    public bool InContainer;
    public bool AddToTree => !InContainer;
    public bool TreeUpdateQueued { get; set; }
}
