using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Afterimage
{
    public class FeelDirector : MonoBehaviour
    {
        public MatchDirector director;
        public CameraShake shake;
        public ParticleSystem sparks;
        public UnityEngine.UI.Image flash;
        public TextMeshPro calloutPrefab;
        Coroutine flashRoutine;

        void Start() => director.EventSeen += OnSeen;

        void OnSeen(LightEvent e, double delay)
        {
            if (director.State == MatchState.Title) return;
            switch (e.Kind)
            {
                case LightEventKind.Hit when e.Owner == 0:
                    Burst(e.Position, Palette.You, 26, e.Direction);
                    shake.Add(0.55f);
                    Flash(Palette.WithAlpha(Palette.Foe, 0.28f));
                    break;
                case LightEventKind.Hit:
                    Burst(e.Position, Palette.Foe, 22, e.Direction);
                    shake.Add(0.2f);
                    Callout(e.Position, $"HIT  <size=60%><color=#{ColorUtility.ToHtmlStringRGB(Palette.TextDim)}>seen {delay:0.00}s late</color></size>", Palette.Gold);
                    break;
                case LightEventKind.Death:
                    Burst(e.Position, e.Owner == 0 ? Palette.You : Palette.Foe, 70, e.Direction);
                    shake.Add(0.8f);
                    Flash(Palette.WithAlpha(Palette.LightWhite, 0.35f));
                    break;
                case LightEventKind.WallSpark:
                    Burst(e.Position, e.Owner == 0 ? Palette.You : Palette.Foe, 6, -e.Direction);
                    break;
                case LightEventKind.Shot when e.Owner == 1:
                    Burst(e.Position, Palette.Foe, 5, e.Direction);
                    break;
            }
        }

        void Burst(Vector2 at, Color color, int count, Vector2 dir)
        {
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            for (int i = 0; i < count; i++)
            {
                var spread = Quaternion.Euler(0f, 0f, Random.Range(-75f, 75f)) * (dir.sqrMagnitude > 0.01f ? dir : Random.insideUnitCircle.normalized);
                p.position = at;
                p.velocity = spread * Random.Range(2f, 9f);
                p.startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.4f));
                p.startSize = Random.Range(0.06f, 0.18f);
                p.startLifetime = Random.Range(0.25f, 0.6f);
                sparks.Emit(p, 1);
            }
        }

        void Flash(Color c)
        {
            if (flash == null) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);      // callouts keep their own coroutines
            flashRoutine = StartCoroutine(Ease.Tween(0.35f, t => flash.color = Palette.WithAlpha(c, c.a * (1f - t)), Ease.OutCubic));
        }

        void Callout(Vector2 at, string text, Color color)
        {
            var t = Instantiate(calloutPrefab, transform);
            t.gameObject.SetActive(true);
            t.text = text;
            t.color = color;
            t.transform.position = at + new Vector2(0f, 1.2f);
            StartCoroutine(Ease.Tween(1.1f, k =>
            {
                if (t == null) return;
                t.transform.position = at + new Vector2(0f, 1.2f + k * 0.9f);
                t.alpha = 1f - Mathf.Pow(k, 3f);
                t.transform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1f, Ease.OutBack(Mathf.Min(1f, k * 4f)));
                if (k >= 1f) Destroy(t.gameObject);
            }, x => x, unscaled: false));
        }
    }
}
