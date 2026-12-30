using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 키 큰 기믹(기둥)의 그림. 조작 중인 캐릭터가 뒤로 가면 <b>그 주변만 동그랗게</b> 비쳐 보인다.
    ///
    /// 통째로 흐리게 하지 않는다 — 기둥이 여전히 길을 막는다는 게 보여야 한다.
    /// 구멍의 크기 · 진하기는 재질(<c>PropSeeThrough</c>)이, 자리와 세기는 여기가 정한다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SeeThroughView : MonoBehaviour
    {
        private static readonly int HoleCenter = Shader.PropertyToID("_HoleCenter");
        private static readonly int HoleStrength = Shader.PropertyToID("_HoleStrength");

        [Tooltip("구멍의 중심. 발밑에서 화면 위로 이만큼 — 캐릭터 몸통 높이다.")]
        [SerializeField] private float bodyCenter = 0.68f;

        [Tooltip("구멍이 열리고 닫히는 시간(초).")]
        [SerializeField, Min(0f)] private float fadeSeconds = 0.15f;

        private SpriteRenderer view;
        private Transform foot;
        private MaterialPropertyBlock block;
        private Vector3 center;
        private float strength;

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
            Entity body = BattleRegistry.Controlled;
            Physics physics = body != null ? body.Physics : null;
            bool behind = physics != null && SeeThroughRules.IsBehind(physics.GroundPosition.z, foot.position.z);

            // 앞으로 나온 뒤에는 마지막 자리에서 닫힌다. 따라오면 앞에 선 캐릭터 둘레가 뚫린다.
            if (behind)
                center = BeltScroll.ToView(physics.GroundPosition, physics.Height) + BeltScroll.ScreenUp * bodyCenter;

            float next = SeeThroughRules.Step(strength, behind, Time.unscaledDeltaTime, fadeSeconds);
            if (next <= 0f && strength <= 0f) return;

            strength = next;
            view.GetPropertyBlock(block);
            block.SetVector(HoleCenter, center);
            block.SetFloat(HoleStrength, strength);
            view.SetPropertyBlock(block);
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
