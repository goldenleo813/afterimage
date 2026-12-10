using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Afterimage
{
    public class LightRingView : MonoBehaviour
    {
        public MatchDirector director;
        public AudioDirector audioDirector;
        public SpriteRenderer prefab;
        public float pulseInterval = 1.1f;
        public float pulseMaxRadius = 14f;

        struct Ring { public SpriteRenderer r; public Vector2 center; public float born, maxRadius, alpha; public bool pulse; }
        readonly List<Ring> rings = new List<Ring>();
        readonly Stack<SpriteRenderer> free = new Stack<SpriteRenderer>();
        float nextPulse;

        void Start()
        {
            director.EventSeen += (e, delay) =>
            {
                if (director.State == MatchState.Title) return;
                if (e.Kind == LightEventKind.Shot && e.Owner == 1) Spawn(e.Position, 2.2f, 0.55f, false, Palette.Foe);
                if (e.Kind == LightEventKind.Hit) Spawn(e.Position, 3.5f, 0.8f, false, e.Owner == 0 ? Palette.You : Palette.Foe);
                if (e.Kind == LightEventKind.Death) Spawn(e.Position, 9f, 0.9f, false, Palette.LightWhite);
            };
        }

        void Update()
        {
            float now = Time.time;
            if (director.State == MatchState.Fighting && director.You.Alive && now >= nextPulse)
            {
                nextPulse = now + pulseInterval;
                var p = director.YourViewPosition;
                Spawn(p, pulseMaxRadius, 0.22f, true, Palette.LightWhite);
                if (audioDirector != null) audioDirector.Ping(Mathf.Clamp(p.x / Arena.HalfWidth, -1f, 1f) * 0.4f);
            }

            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var g = rings[i];
                float radius = Arena.C * (now - g.born);               // rings grow at exactly c
                if (radius >= g.maxRadius) { g.r.enabled = false; free.Push(g.r); rings.RemoveAt(i); continue; }
                g.r.transform.position = g.center;
                g.r.transform.localScale = Vector3.one * radius * 2f;
                var c = g.r.color; c.a = g.alpha * (1f - radius / g.maxRadius); g.r.color = c;
            }
        }

        void Spawn(Vector2 at, float maxRadius, float alpha, bool pulse, Color color)
        {
            var r = free.Count > 0 ? free.Pop() : Instantiate(prefab, transform);
            r.gameObject.SetActive(true);
            r.enabled = true;
            r.color = Palette.WithAlpha(color, alpha);
            r.transform.localScale = Vector3.zero;
            rings.Add(new Ring { r = r, center = at, born = Time.time, maxRadius = maxRadius, alpha = alpha, pulse = pulse });
        }
    }
}
