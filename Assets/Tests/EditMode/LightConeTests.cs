using NUnit.Framework;
using UnityEngine;

namespace Afterimage.Light.Tests
{
    public class LightConeTests
    {
        const float C = 8f;
        const double Tol = 1e-4;

        [Test]
        public void StationaryObject_IsSeenWithDistanceOverCDelay()
        {
            var w = new LinearWorldline(double.NegativeInfinity, new Vector2(16f, 0f), Vector2.zero);
            var s = LightCone.See(w, Vector2.zero, 10.0, C);
            Assert.IsTrue(s.Visible);
            Assert.AreEqual(2.0, s.Delay, Tol);                    // 16 m at 8 m/s
            Assert.AreEqual(16f, s.Position.x, 1e-4f);
        }

        [Test]
        public void RecedingObject_MatchesClosedForm()
        {
            // x(t) = v t from the origin; observer at origin sees tau = c T / (c + v).
            const float v = 4f; const double T = 9.0;
            var w = new LinearWorldline(0.0, Vector2.zero, new Vector2(v, 0f));
            var s = LightCone.See(w, Vector2.zero, T, C);
            double tau = C * T / (C + v);
            Assert.IsTrue(s.Visible);
            Assert.AreEqual(tau, s.EmitTime, Tol);
            Assert.AreEqual(v * tau, s.Position.x, 1e-3);
        }

        [Test]
        public void ApproachingObject_MatchesClosedForm()
        {
            // x(t) = d - v t; observer at origin sees tau = (c T - d) / (c - v).
            const float v = 5f, d = 30f; const double T = 5.0;   // first light (from t=0) arrives at 3.75 s
            var shifted = new LinearWorldline(0.0, new Vector2(d, 0f), new Vector2(-v, 0f));
            var s = LightCone.See(shifted, Vector2.zero, T, C);
            double tau = (C * T - d) / (C - v);
            Assert.IsTrue(s.Visible);
            Assert.AreEqual(tau, s.EmitTime, Tol);
            Assert.AreEqual(d - v * tau, s.Position.x, 1e-3);
        }

        [Test]
        public void NothingIsVisible_BeforeLightFromItsCreationArrives()
        {
            var w = new LinearWorldline(5.0, new Vector2(8f, 0f), Vector2.zero);   // appears at t=5, 8 m away
            Assert.IsFalse(LightCone.See(w, Vector2.zero, 5.9, C).Visible);
            Assert.IsTrue(LightCone.See(w, Vector2.zero, 6.1, C).Visible);
        }

        [Test]
        public void DestroyedObject_StaysVisibleUntilItsLastLightPasses()
        {
            var w = new LinearWorldline(0.0, new Vector2(16f, 0f), Vector2.zero);
            w.Terminate(1.0);                                       // gone at t=1, last light arrives at t=3
            Assert.IsTrue(LightCone.See(w, Vector2.zero, 2.9, C).Visible);
            Assert.IsFalse(LightCone.See(w, Vector2.zero, 3.1, C).Visible);
        }

        [Test]
        public void SampledWorldline_AgreesWithAnalyticPath()
        {
            const double dt = 1.0 / 60.0;
            var analytic = new LinearWorldline(0.0, new Vector2(-6f, 3f), new Vector2(3f, -1.5f));
            var sampled = new SampledWorldline(dt, 600);
            for (int i = 0; i <= 360; i++) sampled.Record(i * dt, analytic.PositionAt(i * dt));
            var observer = new Vector2(10f, -4f);
            var a = LightCone.See(analytic, observer, 6.0, C);
            var b = LightCone.See(new SpawnedWorldline(sampled, 0.0), observer, 6.0, C);
            Assert.IsTrue(a.Visible && b.Visible);
            Assert.AreEqual(a.EmitTime, b.EmitTime, 1e-3);
            Assert.AreEqual(0f, Vector2.Distance(a.Position, b.Position), 1e-3f);
        }

        [Test]
        public void SampledWorldline_RingBufferKeepsNewestSamples()
        {
            var w = new SampledWorldline(1.0, 4);
            for (int i = 0; i < 10; i++) w.Record(i, new Vector2(i, 0f));
            Assert.AreEqual(4, w.Count);
            Assert.AreEqual(6.0, w.Start, Tol);
            Assert.AreEqual(7.5f, w.PositionAt(7.5).x, 1e-5f);
            Assert.AreEqual(6f, w.PositionAt(2.0).x, 1e-5f);        // older than kept: clamps to oldest
            Assert.AreEqual(9f, w.PositionAt(20.0).x, 1e-5f);       // newer than recorded: newest
        }

        [Test]
        public void AlwaysExistingWorldline_IsVisibleImmediately()
        {
            var path = new SampledWorldline(1.0 / 60.0, 600);
            path.Record(0.0, new Vector2(20f, 0f));
            var s = LightCone.See(new SpawnedWorldline(path, double.NegativeInfinity), Vector2.zero, 0.0, C);
            Assert.IsTrue(s.Visible);
            Assert.AreEqual(2.5, s.Delay, Tol);
        }

        [Test]
        public void EventArrival_RespectsDistance()
        {
            var at = new Vector2(0f, 12f);                          // 1.5 s away
            Assert.IsFalse(LightCone.HasArrived(at, 2.0, Vector2.zero, 3.4, C));
            Assert.IsTrue(LightCone.HasArrived(at, 2.0, Vector2.zero, 3.6, C));
            Assert.AreEqual(0.1, LightCone.TimeUntilArrival(at, 2.0, Vector2.zero, 3.4, C), Tol);
        }

        [Test]
        public void ImageNeverRunsAheadOfReality_ForAnySlowerThanLightPath()
        {
            // Property check over random paths: delay is non-negative and equals distance / c.
            var rng = new System.Random(7);
            const double dt = 1.0 / 60.0;
            for (int trial = 0; trial < 50; trial++)
            {
                var path = new SampledWorldline(dt, 600);
                Vector2 p = new Vector2((float)rng.NextDouble() * 20f - 10f, (float)rng.NextDouble() * 10f - 5f), v = Vector2.zero;
                for (int i = 0; i <= 300; i++)
                {
                    var a = new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 40f;
                    v = Vector2.ClampMagnitude(v + a * (float)dt, 7.5f);  // always slower than light
                    p += v * (float)dt;
                    path.Record(i * dt, p);
                }
                var obs = new Vector2((float)rng.NextDouble() * 20f - 10f, (float)rng.NextDouble() * 10f - 5f);
                var s = LightCone.See(new SpawnedWorldline(path, double.NegativeInfinity), obs, 300 * dt, C);
                Assert.IsTrue(s.Visible);
                Assert.GreaterOrEqual(s.Delay, 0.0);
                Assert.AreEqual(Vector2.Distance(obs, s.Position) / C, s.Delay, 2e-3, $"trial {trial}");
            }
        }
    }
}
