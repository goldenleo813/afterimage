using System.Collections.Generic;
using Afterimage.Light;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Afterimage
{
    // The real world of the duel: true positions, true hits. Nobody in the game ever looks at this
    // directly; the player and the AI only see it through LightCone. Plain C#, fixed 60 Hz,
    // no Unity callbacks, so it is deterministic for a given input stream.
    [NoAutoStaticsCleanup]
    public static class Arena
    {
        public const float C = 8f;                    // speed of light, units per second
        public const int TickRate = 60;
        public const float Dt = 1f / TickRate;
        public const float HalfWidth = 15f;
        public const float HalfHeight = 8.4f;

        // Glass pillars: light passes through them, bullets and bodies do not.
        public static readonly Vector2[] Pillars =
        {
            new Vector2(0f, 0f),
            new Vector2(-6.5f, 3.6f), new Vector2(6.5f, -3.6f),
            new Vector2(-6.5f, -3.6f), new Vector2(6.5f, 3.6f),
        };
        public const float PillarRadius = 1.05f;

        public static bool InsidePillar(Vector2 p, float pad, out Vector2 pushOut)
        {
            foreach (var c in Pillars)
            {
                var d = p - c;
                float r = PillarRadius + pad;
                if (d.sqrMagnitude < r * r)
                {
                    float len = d.magnitude;
                    var n = len > 1e-4f ? d / len : Vector2.up;
                    pushOut = c + n * r;
                    return true;
                }
            }
            pushOut = p;
            return false;
        }

        public static bool Outside(Vector2 p, float pad) =>
            p.x < -HalfWidth + pad || p.x > HalfWidth - pad || p.y < -HalfHeight + pad || p.y > HalfHeight - pad;

        public static Vector2 ClampInside(Vector2 p, float pad) =>
            new Vector2(Mathf.Clamp(p.x, -HalfWidth + pad, HalfWidth - pad), Mathf.Clamp(p.y, -HalfHeight + pad, HalfHeight - pad));
    }

    public struct DuelistInput
    {
        public Vector2 Move;      // magnitude <= 1
        public Vector2 Aim;       // direction (any length; zero keeps the last aim)
        public bool Fire;         // held: fires whenever the cooldown allows
        public bool Dash;         // pressed this tick
    }

    public enum LightEventKind { Shot, Hit, Death, Dash, WallSpark }

    // An instantaneous happening at a place and time. Observers learn of it when its light arrives.
    public readonly struct LightEvent
    {
        public readonly LightEventKind Kind;
        public readonly Vector2 Position;
        public readonly double Time;
        public readonly int Owner;        // duelist index that caused it (shooter, the one hit, ...)
        public readonly Vector2 Direction;
        public readonly int Id;

        public LightEvent(int id, LightEventKind kind, Vector2 position, double time, int owner, Vector2 direction)
        { Id = id; Kind = kind; Position = position; Time = time; Owner = owner; Direction = direction; }
    }

    public sealed class Duelist
    {
        public const float Radius = 0.45f;
        public const float MaxSpeed = 4.5f;
        public const float Accel = 34f;
        public const float DashSpeed = 7.4f;      // still slower than light: the physics stays well-defined
        public const float DashTime = 0.2f;
        public const float DashCooldown = 1.4f;
        public const float FireCooldown = 0.32f;
        public const float HurtInvulnerable = 0.7f;
        public const int MaxHp = 3;

        public readonly int Index;
        public Vector2 Position, Velocity, Aim;
        public int Hp = MaxHp;
        public float DashLeft, DashReady, FireReady, Invulnerable;
        public Vector2 DashDir;
        public readonly SampledWorldline Path;
        public readonly SampledWorldline AimPath;   // aim direction over time, so its past aim can be shown too
        public readonly IWorldline Worldline;     // "always existed" at the spawn point before the round

        public bool Alive => Hp > 0;
        public bool Dashing => DashLeft > 0f;

        public Duelist(int index, Vector2 spawn, Vector2 aim)
        {
            Index = index;
            Position = spawn;
            Aim = aim;
            Path = new SampledWorldline(Arena.Dt, Arena.TickRate * 12);
            AimPath = new SampledWorldline(Arena.Dt, Arena.TickRate * 12);
            Worldline = new SpawnedWorldline(Path, double.NegativeInfinity);
        }
    }

    public sealed class Bullet
    {
        public const float Speed = 7f;            // slower than light, so you can see shots coming (late)
        public const float Radius = 0.14f;
        public readonly int Owner;
        public readonly LinearWorldline Worldline;
        public bool Alive = true;
        public double DiedAt = double.PositiveInfinity;
        public Bullet(int owner, LinearWorldline w) { Owner = owner; Worldline = w; }
        public Vector2 PositionAt(double t) => Worldline.PositionAt(t);
    }

    [NoAutoStaticsCleanup]
    public sealed class DuelSim
    {
        public readonly Duelist[] Duelists = new Duelist[2];
        public readonly List<Bullet> Bullets = new List<Bullet>();
        public readonly List<LightEvent> Events = new List<LightEvent>();
        public double Time { get; private set; }
        public int Tick { get; private set; }
        public bool InputsEnabled = true;
        int nextEventId;

        public System.Action<Duelist, Bullet> OnHit;
        public System.Action<Duelist> OnDeath;

        public static readonly Vector2 SpawnYou = new Vector2(-11f, 0f);
        public static readonly Vector2 SpawnFoe = new Vector2(11f, 0f);

        public DuelSim()
        {
            Duelists[0] = new Duelist(0, SpawnYou, Vector2.right);
            Duelists[1] = new Duelist(1, SpawnFoe, Vector2.left);
            foreach (var d in Duelists) { d.Path.Record(0.0, d.Position); d.AimPath.Record(0.0, d.Aim); }
        }

        public Duelist Opponent(int i) => Duelists[1 - i];

        public void Step(DuelistInput you, DuelistInput foe)
        {
            Tick++;
            Time = Tick * (double)Arena.Dt;
            StepDuelist(Duelists[0], InputsEnabled ? you : default);
            StepDuelist(Duelists[1], InputsEnabled ? foe : default);
            StepBullets();
            foreach (var d in Duelists) { d.Path.Record(Time, d.Position); d.AimPath.Record(Time, d.Aim); }
            // Events older than the longest possible light delay can no longer be news to anyone.
            Events.RemoveAll(e => Time - e.Time > 10.0);
            Bullets.RemoveAll(b => !b.Alive && Time - b.DiedAt > 10.0);
        }

        void StepDuelist(Duelist d, DuelistInput input)
        {
            float dt = Arena.Dt;
            d.FireReady -= dt; d.DashReady -= dt; d.Invulnerable -= dt;
            if (!d.Alive) { d.Velocity = Vector2.MoveTowards(d.Velocity, Vector2.zero, Duelist.Accel * dt); Integrate(d, dt); return; }

            if (input.Aim.sqrMagnitude > 1e-4f) d.Aim = input.Aim.normalized;
            var move = Vector2.ClampMagnitude(input.Move, 1f);

            if (input.Dash && d.DashReady <= 0f && !d.Dashing)
            {
                d.DashDir = move.sqrMagnitude > 0.01f ? move.normalized : (d.Velocity.sqrMagnitude > 0.1f ? d.Velocity.normalized : d.Aim);
                d.DashLeft = Duelist.DashTime;
                d.DashReady = Duelist.DashCooldown;
                Emit(LightEventKind.Dash, d.Position, d.Index, d.DashDir);
            }

            if (d.Dashing)
            {
                d.DashLeft -= dt;
                d.Velocity = d.DashDir * Duelist.DashSpeed;
                if (!d.Dashing) d.Velocity = d.DashDir * Duelist.MaxSpeed;
            }
            else d.Velocity = Vector2.MoveTowards(d.Velocity, move * Duelist.MaxSpeed, Duelist.Accel * dt);

            Integrate(d, dt);

            if (input.Fire && d.FireReady <= 0f)
            {
                d.FireReady = Duelist.FireCooldown;
                var origin = d.Position + d.Aim * (Duelist.Radius + 0.2f);
                Bullets.Add(new Bullet(d.Index, new LinearWorldline(Time, origin, d.Aim * Bullet.Speed)));
                Emit(LightEventKind.Shot, origin, d.Index, d.Aim);
            }
        }

        static void Integrate(Duelist d, float dt)
        {
            d.Position += d.Velocity * dt;
            if (Arena.InsidePillar(d.Position, Duelist.Radius, out var pushed))
            {
                var n = (pushed - d.Position).normalized;
                d.Position = pushed;
                float into = Vector2.Dot(d.Velocity, n);
                if (into < 0f) d.Velocity -= n * into;          // slide along the glass
            }
            var clamped = Arena.ClampInside(d.Position, Duelist.Radius);
            if (clamped.x != d.Position.x) d.Velocity.x = 0f;
            if (clamped.y != d.Position.y) d.Velocity.y = 0f;
            d.Position = clamped;
        }

        void StepBullets()
        {
            foreach (var b in Bullets)
            {
                if (!b.Alive) continue;
                var p = b.PositionAt(Time);

                if (Arena.Outside(p, 0f) || Arena.InsidePillar(p, Bullet.Radius, out _))
                {
                    Kill(b);
                    Emit(LightEventKind.WallSpark, Arena.ClampInside(p, 0f), b.Owner, b.Worldline.Velocity.normalized);
                    continue;
                }

                var target = Duelists[1 - b.Owner];
                if (!target.Alive || target.Invulnerable > 0f) continue;
                float r = Duelist.Radius + Bullet.Radius;
                if ((p - target.Position).sqrMagnitude > r * r) continue;

                Kill(b);
                target.Hp--;
                target.Invulnerable = Duelist.HurtInvulnerable;
                target.Velocity += b.Worldline.Velocity.normalized * 3f;
                Emit(LightEventKind.Hit, target.Position, target.Index, b.Worldline.Velocity.normalized);
                OnHit?.Invoke(target, b);
                if (!target.Alive)
                {
                    Emit(LightEventKind.Death, target.Position, target.Index, b.Worldline.Velocity.normalized);
                    OnDeath?.Invoke(target);
                }
            }
        }

        void Kill(Bullet b)
        {
            b.Alive = false;
            b.DiedAt = Time;
            b.Worldline.Terminate(Time);
        }

        void Emit(LightEventKind kind, Vector2 pos, int owner, Vector2 dir) =>
            Events.Add(new LightEvent(nextEventId++, kind, pos, Time, owner, dir));
    }
}
