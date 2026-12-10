using TMPro;
using UnityEngine;

namespace Afterimage
{
    public class FoeView : MonoBehaviour
    {
        public MatchDirector director;
        public Transform body;
        public Transform aimPivot;
        public SpriteRenderer[] tinted;
        public SpriteRenderer[] echoes;           // older images, oldest last
        public float echoSpacing = 0.06f;
        public SpriteRenderer possibilityRing;
        public TextMeshPro delayLabel;
        public Color color = Color.red;

        float hitFlash;
        bool seenDead;
        float deathFade = 1f;

        void Start()
        {
            director.EventSeen += (e, _) =>
            {
                if (e.Owner != 1) return;
                if (e.Kind == LightEventKind.Hit) hitFlash = 0.22f;
                if (e.Kind == LightEventKind.Death) seenDead = true;
            };
            director.StateChanged += s => { if (s == MatchState.Countdown || s == MatchState.Title) { seenDead = false; deathFade = 1f; } };
        }

        void LateUpdate()
        {
            var s = director.SeeFoe();
            bool visible = s.Visible;
            if (seenDead) deathFade = Mathf.MoveTowards(deathFade, 0f, Time.deltaTime * 2.5f);
            visible &= deathFade > 0.01f;

            body.gameObject.SetActive(visible);
            possibilityRing.enabled = visible && !seenDead && director.State == MatchState.Fighting;
            delayLabel.enabled = visible && !seenDead && director.State != MatchState.Title;
            if (!visible) { foreach (var e in echoes) e.enabled = false; return; }

            transform.position = s.Position;
            var aim = director.Foe.AimPath.PositionAt(s.EmitTime);
            if (aim.sqrMagnitude > 1e-4f) aimPivot.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);

            hitFlash -= Time.deltaTime;
            var c = hitFlash > 0f ? Color.white : color;
            float flicker = 0.88f + 0.12f * Mathf.PerlinNoise(Time.time * 9f, 0.3f);   // it is light, after all
            c.a = flicker * deathFade;
            foreach (var r in tinted) r.color = c;
            body.localScale = Vector3.one * (seenDead ? 1f + (1f - deathFade) * 0.8f : 1f);

            // Echoes: what you saw a moment ago, and before that.
            for (int i = 0; i < echoes.Length; i++)
            {
                var old = director.SeeFoeAt(director.ViewTime - echoSpacing * (i + 1));
                echoes[i].enabled = old.Visible && !seenDead;
                if (!old.Visible) continue;
                echoes[i].transform.position = old.Position;
                echoes[i].color = Palette.WithAlpha(color, 0.28f * (1f - (i + 1f) / (echoes.Length + 1f)));
            }

            // Everywhere it could be by now: max speed times the age of the image.
            float radius = Duelist.MaxSpeed * (float)s.Delay + Duelist.Radius;
            possibilityRing.transform.localScale = Vector3.one * radius * 2f;
            possibilityRing.color = Palette.WithAlpha(color, Mathf.Lerp(0.35f, 0.12f, Mathf.InverseLerp(1f, 8f, radius)));

            delayLabel.text = $"-{s.Delay:0.00}s";
            delayLabel.transform.position = s.Position + new Vector2(0f, 1.05f);
        }
    }
}
