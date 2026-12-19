using System.Numerics;
using System.Linq;
using Content.Shared.Physics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client._Codex.Particles;

/// <summary>Short-lived, client-side particles with wall collision.</summary>
public sealed partial class FluidParticlesOverlay : Overlay
{
    private readonly SharedPhysicsSystem _physics;
    private readonly SpriteSystem _sprites;

    private static readonly SpriteSpecifier Mist = new SpriteSpecifier.Rsi(
        new ResPath("/Textures/_KS14/Effects/Particles/blood_mist.rsi"), "mist");
    private static readonly SpriteSpecifier[] Splatter = Enumerable.Range(1, 6)
        .Select(i => (SpriteSpecifier) new SpriteSpecifier.Rsi(
            new ResPath("/Textures/_KS14/Effects/Particles/blood_splatter.rsi"), $"splatter{i}"))
        .ToArray();
    private static readonly SpriteSpecifier[] Chunks =
    {
        new SpriteSpecifier.Rsi(new ResPath("/Textures/_KS14/Effects/Particles/blood_splatter.rsi"), "gib_chunk_1"),
        new SpriteSpecifier.Rsi(new ResPath("/Textures/_KS14/Effects/Particles/blood_splatter.rsi"), "gib_chunk_2"),
    };
    private static readonly SpriteSpecifier Smoke = new SpriteSpecifier.Rsi(
        new ResPath("/Textures/_KS14/Effects/Particles/blood_splatter.rsi"), "gib_smoke");

    private const int MaxParticles = 512;
    private readonly List<Particle> _particles = new();

    private struct Particle
    {
        public MapId Map;
        public Vector2 Position;
        public Vector2 Velocity;
        public Color Color;
        public float Life;
        public float Lifetime;
        public float Size;
        public float Rotation;
        public float Spin;
        public float Gravity;
        public SpriteSpecifier Sprite;
        public bool Stuck;
        public bool Bounce;
    }

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public FluidParticlesOverlay(SharedPhysicsSystem physics, SpriteSystem sprites)
    {
        _physics = physics;
        _sprites = sprites;
    }

    public void Add(MapCoordinates coordinates, Color color, float amount, bool burst, Vector2 direction)
    {
        if (burst)
        {
            for (var i = 0; i < 45; i++)
            {
                var angle = Random.Shared.NextSingle() * MathF.Tau;
                var velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (1f + Random.Shared.NextSingle() * 3f);
                AddParticle(coordinates, color.WithAlpha(0.45f), Smoke, velocity, 0.7f, 0.55f, angle, true);
            }

            for (var i = 0; i < 22; i++)
            {
                var angle = Random.Shared.NextSingle() * MathF.Tau;
                var velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (1f + Random.Shared.NextSingle() * 3f);
                AddParticle(coordinates, color.WithAlpha(0.65f), Chunks[Random.Shared.Next(Chunks.Length)],
                    velocity, 1f, 0.8f, angle, false, gravity: 4f, spin: Random.Shared.NextSingle() * 6f - 3f);
            }
            return;
        }

        var heading = direction.LengthSquared() > 0.001f
            ? MathF.Atan2(direction.Y, direction.X)
            : Random.Shared.NextSingle() * MathF.Tau;
        var scale = Math.Clamp(MathF.Sqrt(amount), 0.65f, 1.5f);
        AddParticle(coordinates, color.WithAlpha(0.65f), Splatter[Random.Shared.Next(Splatter.Length)],
            new Vector2(MathF.Cos(heading), MathF.Sin(heading)) * 0.5f, 0.5f, scale, heading + MathF.PI / 2f, false);
        var count = Math.Clamp((int) (10 * amount), 3, 30);
        for (var i = 0; i < count; i++)
        {
            var angle = heading + (Random.Shared.NextSingle() - 0.5f) * 0.5f;
            var velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (2f + Random.Shared.NextSingle() * 3f);
            AddParticle(coordinates, color.WithAlpha(0.4f), Mist, velocity, 0.5f, 0.65f, angle, true);
        }
    }

    private void AddParticle(MapCoordinates coordinates, Color color, SpriteSpecifier sprite, Vector2 velocity,
        float lifetime, float size, float rotation, bool bounce, float gravity = 0f, float spin = 0f)
    {
        if (_particles.Count >= MaxParticles)
            return;

        _particles.Add(new Particle
        {
            Map = coordinates.MapId,
            Position = coordinates.Position,
            Velocity = velocity,
            Color = color,
            Life = lifetime,
            Lifetime = lifetime,
            Size = size,
            Rotation = rotation,
            Sprite = sprite,
            Bounce = bounce,
            Gravity = gravity,
            Spin = spin,
        });
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        var dt = Math.Min(args.DeltaSeconds, 0.05f);
        for (var i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= args.DeltaSeconds;
            if (p.Life <= 0f)
            {
                _particles.RemoveAt(i);
                continue;
            }

            p.Velocity.Y -= p.Gravity * dt;
            p.Rotation += p.Spin * dt;
            var step = p.Velocity * dt;
            var distance = step.Length();
            if (!p.Stuck && distance > 0.0001f)
            {
                var ray = new CollisionRay(p.Position, step / distance, (int) CollisionGroup.Impassable);
                var hit = false;
                foreach (var result in _physics.IntersectRay(p.Map, ray, distance))
                {
                    p.Position = result.HitPos - step / distance * 0.01f;
                    if (p.Bounce)
                    {
                        // Test each axis to keep the particle moving along the wall.
                        var hitX = HitsWall(p.Map, p.Position, new Vector2(step.X, 0f));
                        var hitY = HitsWall(p.Map, p.Position, new Vector2(0f, step.Y));
                        if (hitX == hitY)
                            p.Velocity = -p.Velocity;
                        else if (hitX)
                            p.Velocity.X = -p.Velocity.X;
                        else
                            p.Velocity.Y = -p.Velocity.Y;
                        p.Velocity *= 0.5f;
                    }
                    else
                        p.Stuck = true;
                    hit = true;
                    break;
                }

                if (!hit)
                    p.Position += step;
                p.Velocity *= MathF.Exp(-3f * dt);
            }

            _particles[i] = p;
        }
    }

    private bool HitsWall(MapId map, Vector2 position, Vector2 step)
    {
        var distance = step.Length();
        if (distance <= 0.0001f)
            return false;

        var ray = new CollisionRay(position, step / distance, (int) CollisionGroup.Impassable);
        foreach (var _ in _physics.IntersectRay(map, ray, distance + 0.02f))
            return true;
        return false;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        foreach (var p in _particles)
        {
            if (p.Map != args.MapId || !args.WorldBounds.Contains(p.Position))
                continue;

            var texture = _sprites.GetFrame(p.Sprite, TimeSpan.FromSeconds(p.Lifetime - p.Life));
            var size = new Vector2(p.Size);
            handle.SetTransform(Matrix3x2.CreateRotation(p.Rotation) * Matrix3x2.CreateTranslation(p.Position));
            handle.DrawTextureRect(texture, Box2.FromDimensions(-size / 2f, size),
                p.Color.WithAlpha(p.Color.A * Math.Clamp(p.Life / p.Lifetime * 2f, 0f, 1f)));
        }

        handle.SetTransform(Matrix3x2.Identity);
    }
}
