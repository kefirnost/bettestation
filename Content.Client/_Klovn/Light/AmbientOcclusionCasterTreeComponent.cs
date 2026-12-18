using Robust.Shared.ComponentTrees;
using Robust.Shared.Physics;

namespace Content.Client._Klovn.Light;

[RegisterComponent]
public sealed partial class AmbientOcclusionCasterTreeComponent : Component, IComponentTreeComponent<AmbientOcclusionCasterComponent>
{
    public DynamicTree<ComponentTreeEntry<AmbientOcclusionCasterComponent>> Tree { get; set; } = default!;
}
