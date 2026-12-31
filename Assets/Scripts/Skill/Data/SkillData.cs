using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 기획서의 발동 분류. 평타 적중 발동 확률에 얹는 보정이 여기서 갈린다.
    /// 보정 숫자와 확률 계산은 발동 쪽(Battle)이 갖는다 — 여기는 분류만 적는다.
    /// </summary>
    public enum SkillPhase
    {
        /// <summary>아직 안 정했다. 이 칸이 생기기 전 에셋이 전부 이 값으로 로드된다.</summary>
        None,
        /// <summary>시동기.</summary>
        Starter,
        /// <summary>유지기.</summary>
        Sustainer,
        /// <summary>마무리.</summary>
        Finisher,
    }

    /// <summary>
    /// 먼저 노릴 적의 조건. 기획서 '공격 대상(우선 순위)' 행이다.
    /// <see cref="TargetPick"/>은 거리로 고르고, 이쪽은 <b>상태</b>로 고른다.
    /// </summary>
    public enum TargetPriority
    {
        /// <summary>강인도(가드)가 남아 있는 적.</summary>
        Guarded,
        /// <summary>강인도가 깨져 그로기인 적.</summary>
        Groggy,
        /// <summary>그로기이거나 취약이 걸린 적.</summary>
        GroggyOrVulnerable,
        /// <summary>독이 걸린 적.</summary>
        Poisoned,
        /// <summary>냉기가 쌓인 적. 이미 언 적은 여기 안 든다.</summary>
        Chilled,
        /// <summary>빙결 · 동상인 적.</summary>
        Frozen,
        /// <summary>공격 전조 중인 적.</summary>
        Telegraphing,
        /// <summary>쓰러졌거나 벽에 튕긴 적. OTG 타격만 쓰러진 적에게 닿는다.</summary>
        DownedOrBounced,
        /// <summary>떠 있는 적.</summary>
        Airborne,
        /// <summary>떠 있는 적 중 <see cref="SkillData.radius"/> 안에 뜬 적이 가장 많이 모인 하나.</summary>
        AirborneCluster,
    }

    /// <summary>
    /// 불변 에셋. <b>에셋 1개 = 스킬 1개</b>.
    /// 런타임 상태는 <see cref="SkillState"/>가 따로 들고 있으므로
    /// 여러 동료가 같은 에셋을 동시에 써도 서로 간섭하지 않는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Prototype/Skill Data", fileName = "SK_")]
    public class SkillData : ScriptableObject
    {
        [Header("표시")]
        public string skillName;
        public Sprite icon;
        [TextArea] public string description;

        [Header("분류")]
        public Role role;
        public AttackType attackType;

        [Header("평타 발동")]
        [Tooltip("기획서 '평타 적중 발동 확률' 행의 분류(시동기 · 유지기 · 마무리).")]
        public SkillPhase phase = SkillPhase.None;

        [Tooltip("발동한 뒤 이 스킬의 확률 판정을 쉬는 시간(초). 기획서 '발동 쿨타임' 행. 0이면 쿨타임이 없다.")]
        [Min(0f)] public float triggerCooldown;

        [Header("콤보 전이")]
        [Tooltip("선행 상태. Neutral이면 조건 없음.")]
        public CombatState requireState = CombatState.Neutral;
        [Tooltip("이 스킬이 만들어 내는 결과 상태. 예측 표시에 쓴다.")]
        public CombatState resultState = CombatState.LightHit;

        /// <summary>
        /// 시전 범위를 직접 정한 타가 하나라도 있는지. 시전 범위 · 부채꼴 · 고정 궤적은 전부
        /// <b>타별</b>(<see cref="HitData"/>)이라 스킬 단위 판단(원거리인데 상자로 때리나)만 여기서 접는다.
        /// </summary>
        public bool HasCastRange
        {
            get
            {
                if (hitDataList == null) return false;
                for (int i = 0; i < hitDataList.Count; i++)
                    if (hitDataList[i].HasCastRange) return true;
                return false;
            }
        }

        /// <summary>
        /// 대상 <b>위로</b> 올라가 시전하는지. 기획서 '플레이어가 공중으로 이동 후 타격' 행이다.
        ///
        /// 따로 적지 않는다 — 뜬 적을 골라 치는 스킬(<see cref="TargetPick.NearestAerial"/>)은
        /// 그 적 위로 가는 것 말고 할 게 없다. 올라갈 <b>거리</b>도 새 값이 아니라
        /// <see cref="ApproachDistance"/>다: "대상에게서 얼마나 떨어져 서나"가 수평이든 수직이든
        /// 같은 질문이라, 방향만 여기서 정해 주면 된다.
        ///
        /// 원거리 직업은 제외한다 — 장판 · 투사체는 몸으로 안 때리므로 올라갈 이유가 없다.
        /// 띄운 적을 고르되(사슬 속박) 제자리에서 묶는다.
        /// </summary>
        public bool CastsAboveTarget
            => targetPick == TargetPick.NearestAerial && !UsesRadius && !castLevelWithAerial;

        /// <summary>이 타가 실제로 쓸 원형 반경. <see cref="ApproachDistance"/>와 같은 "0이면 접어 준다" 규약.</summary>
        public float RadiusFor(in HitData hit) => hit.radius > 0f ? hit.radius : radius;

        [Header("조준")]
        public TargetingType targeting = TargetingType.None;
        [Tooltip("GroundPoint 계열의 유효 반경. 프리뷰 원의 크기.")]
        public float radius = 3f;

        [Tooltip("자동 조준이 고를 상대. 훑기 · 부채꼴 없이 이 둘 중 하나로만 정해진다.\n\n" +
                 "· Nearest — 가장 가까운 적. 모으기 · 시동기 · 공격기의 기본.\n" +
                 "· Farthest — 가장 먼 적. 벽까지 밀 거리가 필요한 밀치기에 쓴다.")]
        public TargetPick targetPick = TargetPick.Nearest;

        [Tooltip("이 조건에 맞는 적을 위에서부터 먼저 찾는다. 아무도 없으면 targetPick대로 고른다.\n" +
                 "같은 조건이 여럿이면 가장 가까운 적이다.")]
        public List<TargetPriority> targetPriorities = new List<TargetPriority>();

        [Tooltip("뜬 적을 우선 고르되(NearestAerial) 머리 위가 아니라 <b>같은 높이</b>에서 때린다.\n" +
                 "끄면 위로 올라가 내려찍는다. 공중 연참 · 돌진이 켠다.")]
        public bool castLevelWithAerial;

        [Header("타이밍")]
        [Tooltip("선딜 — 발동 준비 모션.")]
        public float castTime = 0.15f;
        [Tooltip("다단 히트 간격.")]
        public float hitInterval = 0.3f;
        [Tooltip("후딜 — 다음 슬롯으로 넘어가기 전 여유.")]
        public float recoveryTime = 0.2f;

        [Header("투사체")]
        [Tooltip("비우면 근접 — 시전자 앞 히트박스를 켠다. 넣으면 매 타격마다 하나씩 날아간다.")]
        public Projectile projectile;
        [Tooltip("초당 이동 거리.")]
        public float projectileSpeed = 14f;
        [Tooltip("이 거리를 날면 소멸한다.")]
        public float projectileRange = 12f;
        [Tooltip("몇 명을 더 뚫는지. 0이면 첫 적중에 소멸.")]
        public int projectilePierce = 0;
        public bool IsRanged => projectile != null;

        /// <summary>
        /// 모든 타가 대상 자리에서 터지는지(저격). 시전자 몸으로 때리지 않으므로
        /// 뜬 적을 노려도 시전자가 따라 올라가지 않는다.
        /// </summary>
        public bool StrikesAtTarget
        {
            get
            {
                if (hitDataList == null || hitDataList.Count == 0) return false;
                for (int i = 0; i < hitDataList.Count; i++)
                    if (!hitDataList[i].HasTargetOrigin) return false;
                return true;
            }
        }

        /// <summary>판정을 효과가 대신 치는지(<see cref="IHitOverride"/>). 시전자 몸으로 때리지 않는다.</summary>
        public bool OverridesHit
        {
            get
            {
                if (effects == null) return false;
                for (int i = 0; i < effects.Count; i++)
                    if (effects[i] is IHitOverride) return true;
                return false;
            }
        }

        [Header("설치기")]
        [Tooltip("켜면 시전자는 <b>설치만 하고</b> castTime + recoveryTime 뒤에 풀려난다.\n\n"
         + "hitDataList는 설치 지점(조준 좌표, radius 반경)에서 HitTime 타임라인대로 알아서 터진다 — \n\n"
         + "불릿타임이면 다음 슬롯이 도는 동안 설치기가 겹쳐서 때린다.\n" +
         "실체는 없다. 기존 에셋은 이 키가 없어 false로 로드된다.")]
        public bool install;

        [Tooltip("설치기가 <b>장판</b>으로 남는 시간(초). 첫 타부터 잰다. 기획서 '지속장판 (4.5s …)' 행이다.\n" +
                 "0이면 마지막 타와 함께 사라진다.")]
        [Min(0f)] public float installDuration;

        [Tooltip("장판 안의 적이 받는 피해 배율. 1.3이면 30% 더 아프다. 1 이하면 안 건다. 여러 장판이 겹쳐도 가장 큰 하나만 적용된다.")]
        [Min(0f)] public float installDamageTaken;

        /// <summary>시간 동안 자리에 남는 장판인지. 성역 붕괴가 터뜨리는 대상이다.</summary>
        public bool IsField => install && installDuration > 0f;

        /// <summary>깔린 장판을 터뜨리는 스킬인지. 조준이 장판 쪽을 우선한다.</summary>
        public bool DetonatesFields
        {
            get
            {
                if (effects == null) return false;
                for (int i = 0; i < effects.Count; i++)
                    if (effects[i] is DetonateFieldsEffect) return true;
                return false;
            }
        }

        /// <summary>
        /// <see cref="radius"/>가 곧 타격 범위인지. 조준 링과 헛침 경고가 진실인 스킬.
        ///
        /// 원거리는 즉시 장판이든 투사체 도착 폭발이든 결국 radius만큼 터진다.
        /// 근거리만 예외 — 시전자 몸에 붙은 히트박스로 때린다.
        /// 원거리라도 시전 범위를 적은 스킬(마나 스피어)은 전방 상자로 때리므로 근거리와 같은 경로다.
        /// 설치기는 직업과 무관하게 설치 지점 반경으로 때린다.
        /// </summary>
        public bool UsesRadius => install || (role != Role.Tanker && role != Role.Warrior && !HasCastRange);

        /// <summary>
        /// 기다리지 않고 <b>시전 즉시</b> 기준점 반경이 터지는 스킬인지.
        /// 투사체가 있으면 날아가서 터지므로 여기에 속하지 않는다.
        /// </summary>
        public bool IsAreaSkill => UsesRadius && !IsRanged;

        [Tooltip("시전 전에 대상에게서 이만큼까지 붙는다. 0이면 스킬 성격에서 자동으로 정해진다.\n\n" +
                 "· 근접 — 1.1 (바로 옆)\n" +
                 "· 장판 — radius의 절반\n" +
                 "· 투사체 — 사거리의 절반")]
        public float approachDistance = 0f;

        /// <summary>
        /// 0을 기본값으로 접어 주는 읽기 창구. 에셋 16개를 손으로 채우지 않아도 된다.
        ///
        /// <b>자동 발동은 이 값 하나로 끝난다</b> — "대상보다 멀면 여기까지 걸어 들어가 때린다".
        /// 직업별 분기(근접만 이동 / 원거리는 제자리)를 없앤 자리라, 원거리도 사거리 밖이면
        /// 들어오고 사거리 안이면 그대로 쏜다.
        /// </summary>
        public float ApproachDistance => approachDistance > 0f ? approachDistance : DefaultApproach;

        /// <summary>
        /// 성격에서 접근 거리를 유도한다. 근접은 몸이 닿아야 하고,
        /// 장판·투사체는 자기 유효 거리의 절반까지만 들어가면 빗나갈 일이 없다.
        /// </summary>
        private float DefaultApproach
        {
            get
            {
                if (IsRanged) return Mathf.Max(3f, projectileRange * 0.5f);
                if (IsAreaSkill) return Mathf.Max(1.5f, radius * 0.5f);
                return 1.1f;
            }
        }

        [Header("판정")]
        public List<HitData> hitDataList = new List<HitData>();

        [Tooltip("첫 타 순간 대상이 떠 있으면 마지막 타를 이만큼 더 친다. 간격은 hitInterval이다.\n" +
                 "기획서 '공중 적에게는 추가 2타' 행. 설치기에는 걸리지 않는다.")]
        [Min(0)] public int aerialBonusHits;

        [Tooltip("조합으로 스킬 개성을 만든다. switch 분기 대신 이 리스트를 쓴다.")]
        [SerializeReference] public List<ISkillEffect> effects = new List<ISkillEffect>();

        [Header("연출")]
        [Tooltip("시전자 본체 모션. 이펙트가 아니다 — Skill 슬롯 클립을 갈아끼운다.")]
        public AnimationClip animation;

        [Tooltip("타격마다 나오는 이펙트. custom을 끄면 전역 기본색을 쓴다.")]
        public SkillVfx vfx = SkillVfx.Default;

        [Tooltip("시전자 몸에서 나오는 전용 연출(참격 · 장판 · 사슬). 타격 시각(HitTime)에 맞춰 재생된다.\n" +
                 "적중 이펙트(vfx)와 별개라 둘 다 나온다.")]
        public SkillFxKind fx = SkillFxKind.None;

        /// <summary>
        /// 런타임 인스턴스를 매번 새로 만드는 팩토리.
        /// 에셋이 IState를 필드로 들고 있으면 동시 사용 시 상태가 꼬인다.
        /// </summary>
        public virtual IState CreateState(in SkillContext ctx) => new SkillState(this, in ctx);

        /// <summary>
        /// <paramref name="index"/>번째 타가 나가는 시각(시전 시작 기준).
        ///
        /// <see cref="HitData.castDelay"/>가 있으면 그만큼, 없으면 <see cref="hitInterval"/>만큼
        /// 앞 사건에서 떨어진다. <b>첫 타의 castDelay는 castTime에 더해진다</b> —
        /// 기획서가 선딜을 두 단계로 적는 스킬(내려찍기 0.2 이동 + 0.3 시전)이 그 모양이다.
        ///
        /// 시전 타임라인의 <b>유일한 출처</b>다. SkillState와 TotalDuration이 같은 함수를 봐야
        /// 콤보 큐가 잡은 시간과 실제 타격 시각이 어긋나지 않는다.
        /// </summary>
        public float HitTime(int index)
        {
            float t = castTime;
            if (hitDataList == null) return t;

            for (int i = 0; i <= index && i < hitDataList.Count; i++)
            {
                float delay = hitDataList[i].castDelay;

                // 첫 타만 규칙이 다르다 — 간격이 아니라 castTime 위에 얹는 추가 선딜이다.
                if (i == 0) t += delay;
                else t += delay > 0f ? delay : hitInterval;
            }

            return t;
        }

        /// <summary>전체 소요 시간. 콤보 큐 타이밍 계산에 쓴다.</summary>
        public float TotalDuration
        {
            get
            {
                // 설치기는 타격을 기다리지 않는다 — 시전자는 설치만 하고 풀려나고,
                // 타격은 Installation이 자기 시계로 낸다.
                if (install) return castTime + recoveryTime;

                int last = Mathf.Max(0, (hitDataList?.Count ?? 0) - 1);
                return HitTime(last) + recoveryTime;
            }
        }
    }
}
