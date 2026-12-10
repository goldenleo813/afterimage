using System;
using UnityEngine;

namespace Afterimage.Light
{
    // A path through space and time: where something was at time t.
    // Start/End bound the interval in which it existed (and so emitted light).
    public interface IWorldline
    {
        double Start { get; }
        double End { get; }
        Vector2 PositionAt(double t);
    }

    // What an observer sees of a worldline: the position light left at EmitTime, arriving now.
    public readonly struct Sighting
    {
        public readonly bool Visible;
        public readonly double EmitTime;
        public readonly Vector2 Position;
        public readonly double Delay;          // now - EmitTime: how old the image is

        public Sighting(double emitTime, Vector2 position, double now)
        {
            Visible = true;
            EmitTime = emitTime;
            Position = position;
            Delay = now - emitTime;
        }

        public static Sighting None => default;
    }

    // Finite speed of light, in 2D.
    //
    // An observer at point O, at time `now`, sees an object where it was at the retarded time tau:
    // the moment whose light, travelling at c, reaches O exactly now:
    //
    //     c * (now - tau) = |O - P(tau)|
    //
    // f(tau) = c * (now - tau) - |O - P(tau)| falls strictly as tau grows whenever the object moves
    // slower than light (df/dtau <= -c + |v| < 0), so there is exactly one root and bisection finds it.
    // Everything in Afterimage moves slower than light, which is what makes this well-defined.
    public static class LightCone
    {
        const int MaxIterations = 48;
        // Nothing in a duel is ever seen more than this far in the past; also bounds the search
        // for worldlines that have "always existed" (Start = -infinity).
        public const double MaxLookback = 120.0;
        const double TimeEpsilon = 1e-6;

        public static Sighting See(IWorldline w, Vector2 observer, double now, float c)
        {
            if (c <= 0f) throw new ArgumentOutOfRangeException(nameof(c));
            double lo = Math.Max(w.Start, now - MaxLookback), hi = now;
            if (hi < lo) return Sighting.None;                    // it does not exist yet

            // Light from its very first moment has not arrived: nothing to see yet.
            if (Gap(w, observer, now, c, lo) < 0.0) return Sighting.None;

            for (int i = 0; i < MaxIterations && hi - lo > TimeEpsilon; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (Gap(w, observer, now, c, mid) >= 0.0) lo = mid; else hi = mid;
            }
            double tau = 0.5 * (lo + hi);

            // Light emitted after it stopped existing never left it.
            if (tau > w.End + TimeEpsilon) return Sighting.None;
            return new Sighting(tau, w.PositionAt(tau), now);
        }

        // Has the light of an instantaneous event (a flash at `where`, time `when`) reached the observer?
        public static bool HasArrived(Vector2 where, double when, Vector2 observer, double now, float c)
            => now >= when && c * (now - when) >= Vector2.Distance(where, observer);

        // Seconds until that light arrives at a stationary observer (0 if it already has).
        public static double TimeUntilArrival(Vector2 where, double when, Vector2 observer, double now, float c)
            => Math.Max(0.0, when + Vector2.Distance(where, observer) / c - now);

        static double Gap(IWorldline w, Vector2 observer, double now, float c, double tau)
        {
            var p = w.PositionAt(Math.Min(tau, w.End));
            return c * (now - tau) - Vector2.Distance(observer, p);
        }
    }

    // A straight path at constant velocity, e.g. a projectile. End is set when it stops existing.
    public sealed class LinearWorldline : IWorldline
    {
        public double Start { get; }
        public double End { get; private set; } = double.PositiveInfinity;
        public Vector2 Origin { get; }
        public Vector2 Velocity { get; }

        // Origin is where it is at Start (or at t = 0 for something that has always existed).
        readonly double reference;

        public LinearWorldline(double start, Vector2 origin, Vector2 velocity)
        {
            Start = start;
            Origin = origin;
            Velocity = velocity;
            reference = double.IsInfinity(start) ? 0.0 : start;
        }

        public void Terminate(double t) => End = Math.Max(Start, t);

        public Vector2 PositionAt(double t)
        {
            double clamped = Math.Max(Start, Math.Min(t, End));
            return Origin + Velocity * (float)(clamped - reference);
        }
    }

    // A path recorded at a fixed timestep into a ring buffer, e.g. a duelist steered by input.
    // Positions between samples are interpolated; before the oldest kept sample, the oldest is used.
    public sealed class SampledWorldline : IWorldline
    {
        readonly Vector2[] samples;
        readonly double dt;
        int head;          // index of the newest sample
        int count;
        double newestTime;

        public SampledWorldline(double timestep, int capacity)
        {
            if (timestep <= 0.0) throw new ArgumentOutOfRangeException(nameof(timestep));
            if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
            dt = timestep;
            samples = new Vector2[capacity];
        }

        public int Count => count;
        public double Start => count == 0 ? double.PositiveInfinity : newestTime - (count - 1) * dt;
        public double End => double.PositiveInfinity;       // a duelist keeps existing
        public double NewestTime => newestTime;

        // The first sample also defines where it "always was" before recording began.
        public void Record(double time, Vector2 position)
        {
            if (count > 0 && time < newestTime + dt * 0.5) { samples[head] = position; newestTime = time; return; }
            head = (head + 1) % samples.Length;
            samples[head] = position;
            newestTime = time;
            if (count < samples.Length) count++;
        }

        public void Clear() { count = 0; head = 0; newestTime = 0.0; }

        public Vector2 PositionAt(double t)
        {
            if (count == 0) return Vector2.zero;
            if (t >= newestTime) return samples[head];
            double back = (newestTime - t) / dt;           // samples back from the newest
            if (back >= count - 1) return Sample(count - 1);
            int i = (int)back;
            float frac = (float)(back - i);
            return Vector2.LerpUnclamped(Sample(i), Sample(i + 1), frac);
        }

        Vector2 Sample(int stepsBack) => samples[((head - stepsBack) % samples.Length + samples.Length) % samples.Length];
    }

    // A recorded worldline with an explicit start of existence. With spawnTime = -infinity the object
    // "always stood" at its first recorded position, so it is visible from the first frame of a round.
    public sealed class SpawnedWorldline : IWorldline
    {
        readonly SampledWorldline path;
        readonly double spawn;
        public SpawnedWorldline(SampledWorldline path, double spawnTime) { this.path = path; spawn = spawnTime; }
        public double Start => spawn;
        public double End => path.End;
        public Vector2 PositionAt(double t) => path.PositionAt(t);
    }
}
