using System.Numerics;
using Robust.Client.GameObjects;

namespace Content.Client._Klovn.Storage;

/// <summary>Animates the door layer of an entity storage using its existing open and closed states.</summary>
[RegisterComponent]
public sealed partial class AnimatedStorageDoorVisualsComponent : Component
{
    [DataField] public float HingePixels = -6f;
    [DataField] public float Squish = 0.2f;
    [DataField] public float MaxAngle = 140f;
    [DataField] public TimeSpan Duration = TimeSpan.FromSeconds(0.2);

    public bool? Open;
    public float Progress;
    public float StartProgress;
    public TimeSpan StartTime;
    public Matrix3x2 OriginalMatrix;
    public SpriteComponent.Layer? Layer;
}
