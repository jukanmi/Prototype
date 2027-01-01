using UnityEngine;

namespace Prototype
{
    /// <summary>적 한 종류의 수치 테이블.</summary>
    [CreateAssetMenu(menuName = "Prototype/Enemy Data", fileName = "Enemy_")]
    public class EnemyData : ScriptableObject
    {
        public string enemyId = "Enemy_001";
        public string enemyName = "고블린";

        [Header("수치 원본 (변형 적)")]
        [Tooltip("넣으면 <b>수치</b>(체력 · 공격력 · 이동 · 사거리 · 쿨 · 투사체 속도/사거리)를 이 데이터에서 가져온다.\n\n" +
                 "같은 자리에 확률로 대신 나오는 변형 적(단도 고블린)이 쓴다. 숫자를 복사해 두면 " +
                 "원본 밸런스를 고칠 때 변형만 옛 값으로 남는다 — 그래서 복사하지 않고 가리킨다.\n\n" +
                 "<b>공격 방식</b>(브레인 · 특수 행동 · 투사체 프리팹 · 프리팹)은 이 데이터 자신의 값을 쓴다.")]
        public EnemyData statSource;

        [Header("전투")]
        public float hp = 40f;
        public float atk = 5f;

        [Tooltip("무게 등급. 맞았을 때 밀리는 거리와 뜨는 높이의 배율을 정한다(WeightRules).\n" +
                 "statSource를 써도 등급은 이 데이터 자신의 값을 쓴다.")]
        public WeightClass weight = WeightClass.Standard;

        [Header("행동")]
        [Tooltip("판단 로직. 비우면 프리팹 EnemyControl의 폴백 브레인을 쓴다.")]
        public EnemyBrainAsset brain;

        public float moveSpeed = 4f;
        public float attackRange = 1.8f;
        public float attackInterval = 1.5f;
        public float retargetInterval = 0.5f;

        [Tooltip("타겟이 이보다 멀면 추격을 포기한다. 0이면 무제한.")]
        public float leashRange = 0f;

        [Tooltip("원거리 · 돌진 전용. 이보다 가까우면 물러난다. 0이면 물러나지 않는다.")]
        public float preferredMinRange = 0f;

        [Tooltip("물러날 때의 이동 배율. 평소 걷는 속도에 곱한다.")]
        public float retreatSpeedScale = 0.85f;

        [Tooltip("근접 전용. 공격권이 없을 때 타겟과 이 거리를 유지하며 주변을 돈다. 0이면 패트롤하지 않는다.")]
        public float patrolRange = 1.5f;

        [Header("특수 행동 (돌진)")]
        [Tooltip("돌진이 닿는 최대 거리. 0이면 돌진하지 않는다.")]
        public float specialRange = 0f;

        [Tooltip("돌진 재사용 대기시간.")]
        public float specialInterval = 4f;

        [Tooltip("켜면 특수 행동이 <b>평타 차례를 대신 쓴다</b> — 평타 쿨이 끝나 사거리 안일 때, 특수 쿨도 끝났으면 " +
                 "평타 대신 0번 특수를 내고 평타 쿨을 똑같이 태운다. 공격 빈도는 평타만 쓰는 적과 같다.\n\n" +
                 "끄면 예전 규칙 그대로(평타 사거리 밖 · specialRange 안에서 따로 나간다).")]
        public bool specialOnAttackTurn = false;

        [Tooltip("켜면 평타를 치지 않는다. 공격은 특수 행동(돌진)뿐이다.")]
        public bool noBasicAttack = false;

        [Header("평타 — 원거리")]
        [Tooltip("넣으면 평타가 투사체가 된다. 비우면 근접 평타 그대로.")]
        public Projectile basicProjectile;
        public float projectileSpeed = 16f;
        public float projectileRange = 9f;
        public int projectilePierce = 0;

        public GameObject prefab;

        // ── 수치 원본 해석 ──────────────────────────────

        [System.NonSerialized] private EnemyData resolved;

        /// <summary>
        /// 실제로 쓸 데이터. <see cref="statSource"/>가 없으면 자기 자신이다.
        ///
        /// 있으면 자기 복사본에 원본의 수치만 덮어쓴 <b>런타임 사본</b>을 돌려준다 — 애셋은 안 건드린다.
        /// 사본은 처음 한 번 만들고 재사용한다. 원본이 또 원본을 가리키면 끝까지 따라간다.
        /// </summary>
        public EnemyData Resolve()
        {
            if (statSource == null || statSource == this) return this;
            if (resolved != null) return resolved;

            resolved = Instantiate(this);
            resolved.name = name;
            resolved.hideFlags = HideFlags.DontSave;
            resolved.statSource = null;
            CopyStats(statSource.Resolve(), resolved);
            return resolved;
        }

        /// <summary>
        /// 수치 칸만 옮긴다. 무엇이 "수치"인지의 유일한 정의다 —
        /// 여기 없는 칸(이름 · 무게 등급 · 브레인 · 특수 행동 · 투사체 프리팹 · 프리팹)은 변형이 자기 값을 쓴다.
        /// </summary>
        public static void CopyStats(EnemyData from, EnemyData to)
        {
            if (from == null || to == null) return;

            to.hp = from.hp;
            to.atk = from.atk;
            to.moveSpeed = from.moveSpeed;
            to.attackRange = from.attackRange;
            to.attackInterval = from.attackInterval;
            to.retargetInterval = from.retargetInterval;
            to.leashRange = from.leashRange;
            to.preferredMinRange = from.preferredMinRange;
            to.retreatSpeedScale = from.retreatSpeedScale;
            to.patrolRange = from.patrolRange;
            to.projectileSpeed = from.projectileSpeed;
            to.projectileRange = from.projectileRange;
            to.projectilePierce = from.projectilePierce;
        }
    }
}
