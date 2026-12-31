using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 키 큰 기믹(기둥)의 그림. 조작 중인 캐릭터나 적이 뒤로 가면 <b>그 주변만 동그랗게</b> 비쳐 보인다.
    ///
    /// 통째로 흐리게 하지 않는다 — 기둥이 여전히 길을 막는다는 게 보여야 한다.
    /// 구멍의 크기 · 진하기는 재질(<c>PropSeeThrough</c>)이, 자리와 세기는 여기가 정한다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SeeThroughView : MonoBehaviour
    {
        /// <summary>한 기둥에 동시에 뚫리는 수. 셰이더의 <c>MAX_HOLES</c>와 같아야 한다.</summary>
        private const int MaxHoles = 8;

        /// <summary>그림에서 옆으로 이만큼 벗어난 몸은 구멍이 닿지 않는다. 구멍 반지름(재질, 0.78)보다 넉넉하다.</summary>
        private const float SideReach = 1f;

        private static readonly int Holes = Shader.PropertyToID("_Holes");

        private struct Hole
        {
            public Entity Body;
            public Vector3 Center;
            public float Strength;
        }

        [Tooltip("구멍의 중심. 발밑에서 화면 위로 이만큼 — 캐릭터 몸통 높이다.")]
        [SerializeField] private float bodyCenter = 0.68f;

        [Tooltip("구멍이 열리고 닫히는 시간(초).")]
        [SerializeField, Min(0f)] private float fadeSeconds = 0.15f;

        private SpriteRenderer view;
        private Transform foot;
        private MaterialPropertyBlock block;
        private readonly Hole[] holes = new Hole[MaxHoles];
        private readonly Vector4[] packed = new Vector4[MaxHoles];

        private void Awake()
        {
            view = GetComponent<SpriteRenderer>();
            block = new MaterialPropertyBlock();

            // 앞뒤는 그림이 아니라 기믹의 자리로 가른다. 정렬 순서(RoomProp)와 같은 기준이다.
            RoomProp prop = GetComponentInParent<RoomProp>();
            foot = prop != null ? prop.transform : transform;
        }

        private void LateUpdate()
        {
            // 조작 중인 캐릭터가 먼저다 — 자리가 모자라도 이쪽은 반드시 보여야 한다.
            Claim(BattleRegistry.Controlled);

            var enemies = BattleRegistry.Enemies;
            for (int i = 0; i < enemies.Count; i++) Claim(enemies[i]);

            bool changed = false;
            for (int i = 0; i < MaxHoles; i++)
            {
                ref Hole hole = ref holes[i];

                // 앞으로 나온 뒤에는 마지막 자리에서 닫힌다. 따라오면 앞에 선 캐릭터 둘레가 뚫린다.
                bool open = TryGetCenter(hole.Body, out Vector3 center);
                if (open) hole.Center = center;

                float next = SeeThroughRules.Step(hole.Strength, open, Time.unscaledDeltaTime, fadeSeconds);
                if (next > 0f || hole.Strength > 0f) changed = true;

                hole.Strength = next;
                if (!open && next <= 0f) hole.Body = null;

                packed[i] = new Vector4(hole.Center.x, hole.Center.y, hole.Center.z, next);
            }

            if (!changed) return;

            view.GetPropertyBlock(block);
            block.SetVectorArray(Holes, packed);
            view.SetPropertyBlock(block);
        }

        /// <summary>뒤에 있는 몸에 구멍 하나를 맡긴다. 이미 있거나 빈자리가 없으면 그대로 둔다.</summary>
        private void Claim(Entity body)
        {
            if (!TryGetCenter(body, out _)) return;

            int free = -1;
            for (int i = 0; i < MaxHoles; i++)
            {
                if (holes[i].Body == body) return;
                if (free < 0 && holes[i].Body == null && holes[i].Strength <= 0f) free = i;
            }

            if (free >= 0) holes[free].Body = body;
        }

        /// <summary>몸이 이 기믹 뒤에 가려질 자리에 있으면 구멍의 중심을 준다.</summary>
        private bool TryGetCenter(Entity body, out Vector3 center)
        {
            center = default;
            if (body == null || !body.isActiveAndEnabled) return false;

            Physics physics = body.Physics;
            if (physics == null || !SeeThroughRules.IsBehind(physics.GroundPosition.z, foot.position.z)) return false;

            center = BeltScroll.ToView(physics.GroundPosition, physics.Height) + BeltScroll.ScreenUp * bodyCenter;

            Bounds bounds = view.bounds;
            return Mathf.Abs(center.x - bounds.center.x) <= bounds.extents.x + SideReach;
        }
    }

    /// <summary><see cref="SeeThroughView"/>의 판정.</summary>
    public static class SeeThroughRules
    {
        /// <summary>몸이 기믹보다 뒤(화면 안쪽)인가. Z가 클수록 멀다.</summary>
        public static bool IsBehind(float bodyZ, float propZ) => bodyZ > propZ;

        /// <summary>구멍의 세기를 한 프레임 옮긴다. 0 = 닫힘, 1 = 열림.</summary>
        public static float Step(float current, bool open, float deltaTime, float fadeSeconds)
        {
            float target = open ? 1f : 0f;
            return fadeSeconds <= 0f ? target : Mathf.MoveTowards(current, target, deltaTime / fadeSeconds);
        }
    }
}
