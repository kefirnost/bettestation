using System;
using System.Numerics;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Collision.Shapes;
using Content.Shared.Physics;

namespace Content.Shared.Light.EntitySystems;

/// <summary>
/// Registers anchored solid structures as light occluders.
/// RobustToolbox's point-light shadow renderer uses OccluderComponent polygons,
/// not physics fixtures directly, so anchored structures need a matching occluder.
/// </summary>
public sealed partial class AnchoredOccluderSystem : EntitySystem
{
    private const int CircleSegments = PhysicsConstants.MaxPolygonVertices;

    private readonly Dictionary<EntityUid, bool> _previousEnabled = new();

    [Dependency] private OccluderSystem _occluders = default!;
    [Dependency] private SharedPointLightSystem _pointLights = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TransformComponent, AnchorStateChangedEvent>(OnAnchorStateChanged);
        SubscribeLocalEvent<TransformComponent, ComponentShutdown>(OnTransformShutdown);
    }

    private void OnAnchorStateChanged(EntityUid uid, TransformComponent component, ref AnchorStateChangedEvent args)
    {
        UpdateOccluder(uid, args.Anchored);
    }

    private void OnTransformShutdown(EntityUid uid, TransformComponent component, ComponentShutdown args)
    {
        _previousEnabled.Remove(uid);
    }

    private void UpdateOccluder(EntityUid uid, bool anchored)
    {
        if (!anchored)
        {
            if (TryComp(uid, out OccluderComponent? unanchoredOccluder))
            {
                _previousEnabled.TryAdd(uid, unanchoredOccluder.Enabled);
                _occluders.SetEnabled(uid, false, unanchoredOccluder);
            }

            return;
        }

        SharedPointLightComponent? pointLight = null;
        var hasLight = _pointLights.ResolveLight(uid, ref pointLight);

        // A point light embedded in its own occluder is rejected by the engine.
        // Keep the occluder enabled only when the light's local origin is outside
        // the blocking polygon (e.g. a wall lamp whose housing is below the bulb).
        if (TryComp(uid, out OccluderComponent? existing))
        {
            if (hasLight && ContainsPoint(existing.Polygon, pointLight!.Offset))
            {
                _previousEnabled.TryAdd(uid, existing.Enabled);
                _occluders.SetEnabled(uid, false, existing);
                return;
            }

            // Preserve explicit prototype settings such as disabled glass occluders.
            // If anchoring previously disabled it, restore exactly its prior state.
            if (_previousEnabled.Remove(uid, out var previousEnabled))
                _occluders.SetEnabled(uid, previousEnabled, existing);

            return;
        }

        if (!TryComp(uid, out FixturesComponent? fixtures) ||
            !TryBuildPolygon(fixtures, out var polygon))
        {
            return;
        }

        if (hasLight && ContainsPoint(polygon, pointLight!.Offset))
            return;

        var occluder = AddComp<OccluderComponent>(uid);
        _occluders.SetPolygon(uid, polygon, occluder);
    }

    private static bool ContainsPoint(ReadOnlySpan<Vector2> polygon, Vector2 point)
    {
        if (polygon.Length < 3)
            return false;

        var inside = false;
        var previous = polygon[^1];

        foreach (var current in polygon)
        {
            var edge = current - previous;
            var toPoint = point - previous;
            var cross = edge.X * toPoint.Y - edge.Y * toPoint.X;

            // Treat points on the boundary as embedded, matching the engine's
            // rule that a light inside an occluder cannot cast shadows.
            if (MathF.Abs(cross) <= 0.0001f &&
                Vector2.Dot(toPoint, point - current) <= 0.0001f)
            {
                return true;
            }

            if ((current.Y > point.Y) != (previous.Y > point.Y) &&
                point.X < (previous.X - current.X) * (point.Y - current.Y) /
                (previous.Y - current.Y) + current.X)
            {
                inside = !inside;
            }

            previous = current;
        }

        return inside;
    }

    /// <summary>
    /// Uses the first hard fixture explicitly marked as opaque by its collision layer.
    /// Low obstacles, tables and walk-under objects do not use the Opaque collision group.
    /// </summary>
    private static bool TryBuildPolygon(FixturesComponent fixtures, out Vector2[] polygon)
    {
        foreach (var fixture in fixtures.Fixtures.Values)
        {
            // Hard only means the fixture blocks movement. It does not mean it blocks light:
            // tables, railings and other low obstacles can have hard fixtures too.
            if (!fixture.Hard || (fixture.CollisionLayer & (int) CollisionGroup.Opaque) == 0)
                continue;

            switch (fixture.Shape)
            {
                case PolygonShape shape when shape.VertexCount >= 3:
                    polygon = shape.Vertices;
                    return true;

                case PhysShapeAabb aabb:
                {
                    var bounds = aabb.LocalBounds;
                    polygon =
                    [
                        bounds.BottomLeft,
                        bounds.BottomRight,
                        bounds.TopRight,
                        bounds.TopLeft,
                    ];
                    return true;
                }

                case PhysShapeCircle circle:
                {
                    polygon = new Vector2[CircleSegments];
                    for (var i = 0; i < CircleSegments; i++)
                    {
                        var angle = MathF.Tau * i / CircleSegments;
                        polygon[i] = circle.Position +
                                     new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * circle.Radius;
                    }

                    return true;
                }
            }
        }

        polygon = Array.Empty<Vector2>();
        return false;
    }
}
