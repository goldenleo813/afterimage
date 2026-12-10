using TMPro;
using UnityEngine;

namespace Afterimage
{
    public class YouView : MonoBehaviour
    {
        public MatchDirector director;
        public PlayerInputBridge input;
        public Transform body;
        public Transform aimPivot;
        public SpriteRenderer[] tinted;
        public SpriteRenderer reticle;
        public ParticleSystem dashTrail;
        public Color color = Color.cyan;

        float hurtFlash;

        void Start()
        {
            director.EventSeen += (e, _) =>
            {
                if (e.Owner != 0) return;
                if (e.Kind == LightEventKind.Hit) hurtFlash = 0.25f;
                if (e.Kind == LightEventKind.Dash && dashTrail != null) dashTrail.Play();
            };
        }

        void LateUpdate()
        {
            var you = director.You;
            var pos = director.YourViewPosition;
            transform.position = pos;
            var aim = you.AimPath.PositionAt(director.ViewTime);
            if (aim.sqrMagnitude > 1e-4f) aimPivot.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);

            bool alive = you.Alive;
            float t = Time.time;
            body.localScale = Vector3.one * (alive ? 1f + 0.04f * Mathf.Sin(t * 6f) : Mathf.MoveTowards(body.localScale.x, 0f, Time.deltaTime * 3f));

            hurtFlash -= Time.deltaTime;
            bool blink = you.Invulnerable > 0f && Mathf.Repeat(t * 14f, 1f) < 0.5f;
            var c = hurtFlash > 0f ? Color.white : color;
            c.a = blink ? 0.35f : 1f;
            foreach (var r in tinted) r.color = c;

            bool showReticle = director.State == MatchState.Fighting && alive && input.TryGetReticle(pos, out var world);
            reticle.enabled = showReticle;
            if (showReticle && input.TryGetReticle(pos, out world)) reticle.transform.position = world;
        }
    }
}
