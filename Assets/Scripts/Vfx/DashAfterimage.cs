using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 대시 잔상 — 대시를 시작하면 <see cref="Duration"/> 동안 몸 스프라이트를 몇 장 찍어 남기고, 남긴 자리에서 흐려진다.
    ///
    /// 몸에 처음 대시할 때 붙는다(<see cref="Play"/>). 잔상은 씬 최상위에 둔다 — 몸을 따라 움직이면 잔상이 아니다.
    /// 그림은 숄더차지 잔상과 같은 실루엣 셰이더(<c>VFX/SpriteSilhouette</c>)로 단색을 입힌다.
    /// 셰이더가 없으면(빌드에서 빠짐 등) 스프라이트를 그대로 반투명하게 찍는다.
    /// </summary>
    public class DashAfterimage : MonoBehaviour
    {
        private const float Duration = 0.2f;
        private const float Interval = 0.035f;
        private const float Life = 0.28f;
        private const int MaxGhosts = 10;

        private static readonly Color GhostColor = new Color(0.45f, 0.8f, 1f, 0.55f);
        private static readonly int GhostColorId = Shader.PropertyToID("_GhostColor");

        private static Material silhouette;
        private static bool silhouetteLooked;

        private sealed class Ghost
        {
            public GameObject go;
            public SpriteRenderer sr;
            public float age = float.MaxValue;
        }

        private readonly List<Ghost> ghosts = new List<Ghost>();
        private MaterialPropertyBlock block;
        private SpriteRenderer body;
        private float spawnLeft;
        private float nextSpawn;

        /// <summary>대시를 시작했다. 몸에 잔상기를 붙이고(처음 한 번) 찍기 시작한다.</summary>
        public static void Play(Entity e)
        {
            if (e == null) return;
            if (!e.TryGetComponent(out DashAfterimage fx)) fx = e.gameObject.AddComponent<DashAfterimage>();
            fx.spawnLeft = Duration;
            fx.nextSpawn = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (spawnLeft > 0f)
            {
                spawnLeft -= dt;
                nextSpawn -= dt;
                if (nextSpawn <= 0f)
                {
                    nextSpawn = Interval;
                    Spawn();
                }
            }

            for (int i = 0; i < ghosts.Count; i++)
            {
                Ghost g = ghosts[i];
                if (g.go == null || g.age >= Life) continue;

                g.age += dt;
                float k = Mathf.Clamp01(1f - g.age / Life);
                SetAlpha(g, GhostColor.a * k * k);
                if (g.age >= Life) g.go.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            foreach (Ghost g in ghosts)
                if (g.go != null) Destroy(g.go);
        }

        private void Spawn()
        {
            if (body == null) body = BodySprite();
            if (body == null || body.sprite == null || !body.enabled) return;

            Ghost g = Free();
            Transform src = body.transform;

            // 반전은 스케일로 옮긴다 — 실루엣 셰이더가 flip을 안 읽는다.
            Vector3 s = src.lossyScale;
            if (body.flipX) s.x = -s.x;
            if (body.flipY) s.y = -s.y;

            g.go.layer = body.gameObject.layer;
            g.go.transform.SetPositionAndRotation(src.position, src.rotation);
            g.go.transform.localScale = s;
            g.sr.sprite = body.sprite;
            g.sr.sortingLayerID = body.sortingLayerID;
            g.sr.sortingOrder = body.sortingOrder - 1;   // 몸 바로 뒤
            g.age = 0f;
            g.go.SetActive(true);
            SetAlpha(g, GhostColor.a);
        }

        private Ghost Free()
        {
            Ghost oldest = null;
            foreach (Ghost g in ghosts)
            {
                if (g.go == null) continue;
                if (g.age >= Life) return g;
                if (oldest == null || g.age > oldest.age) oldest = g;
            }

            ghosts.RemoveAll(g => g.go == null);
            if (ghosts.Count >= MaxGhosts && oldest != null) return oldest;

            var n = new Ghost { go = new GameObject("DashGhost") };
            n.sr = n.go.AddComponent<SpriteRenderer>();
            Material m = Silhouette();
            if (m != null) n.sr.sharedMaterial = m;
            ghosts.Add(n);
            return n;
        }

        private void SetAlpha(Ghost g, float a)
        {
            Color c = GhostColor;
            c.a = a;

            if (g.sr.sharedMaterial == silhouette && silhouette != null)
            {
                block ??= new MaterialPropertyBlock();
                g.sr.GetPropertyBlock(block);
                block.SetColor(GhostColorId, c);
                g.sr.SetPropertyBlock(block);
            }
            else
            {
                g.sr.color = c;
            }
        }

        private static Material Silhouette()
        {
            if (silhouetteLooked) return silhouette;
            silhouetteLooked = true;

            Shader shader = Shader.Find("VFX/SpriteSilhouette");
            if (shader == null) return null;

            silhouette = new Material(shader) { name = "DashGhost (Instance)", hideFlags = HideFlags.DontSave };
            return silhouette;
        }

        /// <summary>몸 스프라이트. 그림자도 SpriteRenderer라 BeltScrollView의 몸 노드를 먼저 본다(숄더차지와 같다).</summary>
        private SpriteRenderer BodySprite()
        {
            BeltScrollView view = GetComponentInChildren<BeltScrollView>();
            Transform root = view != null ? view.SpriteRoot : null;
            SpriteRenderer sr = root != null ? root.GetComponentInChildren<SpriteRenderer>() : null;
            return sr != null ? sr : GetComponentInChildren<SpriteRenderer>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            silhouette = null;
            silhouetteLooked = false;
        }
    }
}
