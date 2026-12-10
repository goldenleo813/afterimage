using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Afterimage
{
    public class BulletView : MonoBehaviour
    {
        public MatchDirector director;
        public SpriteRenderer prefab;
        public Color yourColor = Color.cyan, foeColor = Color.red;
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();

        void LateUpdate()
        {
            int used = 0;
            foreach (var b in director.Sim.Bullets)
            {
                var s = director.SeeBullet(b);
                if (!s.Visible) continue;
                var r = Get(used++);
                var v = b.Worldline.Velocity;
                r.transform.SetPositionAndRotation(s.Position, Quaternion.Euler(0f, 0f, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg));
                r.color = b.Owner == 0 ? yourColor : foeColor;
            }
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
        }

        SpriteRenderer Get(int i)
        {
            while (pool.Count <= i)
            {
                var r = Instantiate(prefab, transform);
                r.gameObject.SetActive(true);
                pool.Add(r);
            }
            pool[i].enabled = true;
            return pool[i];
        }
    }
}
