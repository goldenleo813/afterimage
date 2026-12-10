using System.Collections.Generic;
using Afterimage.Light;
using UnityEngine;

namespace Afterimage
{
    [System.Serializable]
    public struct AIProfile
    {
        public string Name;
        [Tooltip("0 = shoots at the afterimage itself; 1 = extrapolates the image forward by the full light delay.")]
        public float Prediction;
        [Tooltip("0 = no lead for bullet travel time; 1 = full intercept lead.")]
        public float Lead;
        public float AimNoiseDegrees;
        public float PreferredRange;
        public float JinkInterval;          // seconds between orbit-direction changes (±40%)
        [Tooltip("How much of the light delay it corrects for when judging incoming bullets.")]
        public float DodgeCompensation;
        public float DodgeChance;           // chance to react to a threatening bullet at all
        public float DashDodgeChance;
        public float FireChance;            // per think, when a shot is ready
        public float ThinkInterval;         // reaction granularity, seconds
        public bool ChecksLineOfFire;

        public static AIProfile Rookie => new AIProfile
        {
            Name = "ROOKIE", Prediction = 0f, Lead = 0f, AimNoiseDegrees = 7f, PreferredRange = 7f,
            JinkInterval = 2.4f, DodgeCompensation = 0f, DodgeChance = 0.3f, DashDodgeChance = 0f,
            FireChance = 0.55f, ThinkInterval = 0.25f, ChecksLineOfFire = false,
        };

        public static AIProfile Hunter => new AIProfile
        {
            Name = "HUNTER", Prediction = 0.75f, Lead = 0.8f, AimNoiseDegrees = 4.5f, PreferredRange = 9f,
            JinkInterval = 1.3f, DodgeCompensation = 0.5f, DodgeChance = 0.7f, DashDodgeChance = 0.35f,
            FireChance = 0.75f, ThinkInterval = 0.12f, ChecksLineOfFire = true,
        };

        public static AIProfile Phantom => new AIProfile
        {
            Name = "PHANTOM", Prediction = 1f, Lead = 1f, AimNoiseDegrees = 3f, PreferredRange = 11f,
            JinkInterval = 0.75f, DodgeCompensation = 1f, DodgeChance = 0.95f, DashDodgeChance = 0.75f,
            FireChance = 0.9f, ThinkInterval = 0.07f, ChecksLineOfFire = true,
        };

        public static AIProfile ForLevel(int level) => level <= 0 ? Rookie : level == 1 ? Hunter : Phantom;
    }

    // The opponent. It plays fair: everything it knows about you comes through LightCone,
    // exactly like what you see of it. It never reads your true position or your bullets' true positions.
    public sealed class DuelAI
    {
        public AIProfile Profile;
        readonly int self;
        readonly System.Random rng;

        // What it has seen of you: (emit time, position) pairs, newest last.
        readonly List<(double t, Vector2 p)> sightings = new List<(double, Vector2)>();
        double nextThink, nextJink;
        float orbitDir = 1f;
        DuelistInput decision;

        // Exposed for the debug overlay and tests.
        public Vector2 BelievedTarget { get; private set; }
        public Sighting LastSighting { get; private set; }

        public DuelAI(int selfIndex, AIProfile profile, int seed)
        {
            self = selfIndex;
            Profile = profile;
            rng = new System.Random(seed);
        }

        public DuelistInput Think(DuelSim sim)
        {
            var me = sim.Duelists[self];
            var you = sim.Opponent(self);
            double now = sim.Time;
            if (!me.Alive) return default;

            var seen = LightCone.See(you.Worldline, me.Position, now, Arena.C);
            LastSighting = seen;
            if (seen.Visible && (sightings.Count == 0 || seen.EmitTime > sightings[sightings.Count - 1].t + 1e-4))
            {
                sightings.Add((seen.EmitTime, seen.Position));
                while (sightings.Count > 0 && seen.EmitTime - sightings[0].t > 1.0) sightings.RemoveAt(0);
            }

            decision.Dash = false;               // dash is a one-tick press
            if (now < nextThink) return decision;
            nextThink = now + Profile.ThinkInterval * (0.7 + 0.6 * rng.NextDouble());

            if (!seen.Visible) { decision = default; return decision; }

            // Where it believes you are now: your image, pushed forward along your apparent motion.
            var apparentVelocity = EstimateVelocity();
            var believed = seen.Position + apparentVelocity * (float)seen.Delay * Profile.Prediction;
            believed = Arena.ClampInside(believed, Duelist.Radius);
            BelievedTarget = believed;

            decision.Aim = AimAt(me.Position, believed, apparentVelocity * Profile.Prediction);
            decision.Move = ChooseMove(sim, me, believed, now, out bool dashToDodge);
            decision.Dash = dashToDodge;
            decision.Fire = me.FireReady <= 0f && rng.NextDouble() < Profile.FireChance &&
                            (!Profile.ChecksLineOfFire || ClearShot(me.Position, believed));
            return decision;
        }

        Vector2 EstimateVelocity()
        {
            if (sightings.Count < 2) return Vector2.zero;
            var newest = sightings[sightings.Count - 1];
            // Compare against the sighting ~0.2 s older in emit time: smooths per-tick noise.
            for (int i = sightings.Count - 2; i >= 0; i--)
            {
                double span = newest.t - sightings[i].t;
                if (span >= 0.2 || i == 0)
                    return span > 1e-3 ? (newest.p - sightings[i].p) / (float)span : Vector2.zero;
            }
            return Vector2.zero;
        }

        Vector2 AimAt(Vector2 from, Vector2 target, Vector2 targetVelocity)
        {
            var lead = targetVelocity * Profile.Lead;
            float t = InterceptTime(target - from, lead, Bullet.Speed);
            var aimPoint = target + lead * t;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Profile.AimNoiseDegrees;
            return Quaternion.Euler(0f, 0f, noise) * (aimPoint - from);
        }

        // Smallest t >= 0 with |d + v t| = s t; falls back to straight-line time if there is no solution.
        public static float InterceptTime(Vector2 d, Vector2 v, float s)
        {
            float a = Vector2.Dot(v, v) - s * s;
            float b = 2f * Vector2.Dot(d, v);
            float c = Vector2.Dot(d, d);
            if (Mathf.Abs(a) < 1e-5f) return b < 0f ? -c / b : d.magnitude / s;
            float disc = b * b - 4f * a * c;
            if (disc < 0f) return d.magnitude / s;
            float sq = Mathf.Sqrt(disc);
            float t1 = (-b - sq) / (2f * a), t2 = (-b + sq) / (2f * a);
            float t = Mathf.Min(t1, t2) > 0f ? Mathf.Min(t1, t2) : Mathf.Max(t1, t2);
            return t > 0f ? t : d.magnitude / s;
        }

        Vector2 ChooseMove(DuelSim sim, Duelist me, Vector2 target, double now, out bool dash)
        {
            dash = false;
            if (now >= nextJink)
            {
                orbitDir = -orbitDir;
                nextJink = now + Profile.JinkInterval * (0.6 + 0.8 * rng.NextDouble());
            }

            var toTarget = target - me.Position;
            float dist = toTarget.magnitude;
            var radial = dist > 1e-3f ? toTarget / dist : Vector2.right;
            var tangent = new Vector2(-radial.y, radial.x) * orbitDir;
            float rangeError = Mathf.Clamp((dist - Profile.PreferredRange) / 3f, -1f, 1f);
            var move = tangent + radial * rangeError;

            // Bullets it can see (late), corrected for that lateness as much as its skill allows.
            Vector2 dodge = Vector2.zero; float soonest = float.MaxValue;
            foreach (var b in sim.Bullets)
            {
                if (b.Owner == self) continue;
                var s = LightCone.See(b.Worldline, me.Position, now, Arena.C);
                if (!s.Visible || s.EmitTime > b.Worldline.End) continue;
                var v = b.Worldline.Velocity;
                var p = s.Position + v * (float)s.Delay * Profile.DodgeCompensation;
                var rel = me.Position - p;
                float tClosest = Vector2.Dot(rel, v) / v.sqrMagnitude;
                if (tClosest < 0f || tClosest > 1.4f) continue;
                float miss = (rel - v * tClosest).magnitude;
                if (miss > 1.15f || tClosest >= soonest) continue;
                soonest = tClosest;
                var away = rel - v * tClosest;
                dodge = (away.sqrMagnitude > 1e-4f ? away.normalized : new Vector2(-v.y, v.x).normalized);
            }
            if (soonest < float.MaxValue && rng.NextDouble() < Profile.DodgeChance)
            {
                move = dodge * 1.6f + move * 0.3f;
                dash = soonest < 0.5f && me.DashReady <= 0f && rng.NextDouble() < Profile.DashDodgeChance;
            }

            // Keep off the walls and out of the glass.
            var p0 = me.Position;
            if (p0.x < -Arena.HalfWidth + 2f) move.x += 1f;
            if (p0.x > Arena.HalfWidth - 2f) move.x -= 1f;
            if (p0.y < -Arena.HalfHeight + 2f) move.y += 1f;
            if (p0.y > Arena.HalfHeight - 2f) move.y -= 1f;
            foreach (var c in Arena.Pillars)
            {
                var away = p0 - c;
                float d = away.magnitude;
                if (d < Arena.PillarRadius + 1.6f && d > 1e-3f) move += away / d * (1f - (d - Arena.PillarRadius) / 1.6f) * 1.5f;
            }
            return Vector2.ClampMagnitude(move, 1f);
        }

        static bool ClearShot(Vector2 from, Vector2 to)
        {
            var d = to - from;
            float len = d.magnitude;
            if (len < 1e-3f) return true;
            var dir = d / len;
            foreach (var c in Arena.Pillars)
            {
                float t = Mathf.Clamp(Vector2.Dot(c - from, dir), 0f, len);
                if ((from + dir * t - c).sqrMagnitude < (Arena.PillarRadius + Bullet.Radius) * (Arena.PillarRadius + Bullet.Radius)) return false;
            }
            return true;
        }
    }
}
