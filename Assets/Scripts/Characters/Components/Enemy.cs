using System;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 적. 아군을 추적하고 공격한다.
    /// 스테이지가 끝나면 AI가 정지한다 — 종료 후에도 계속 도는 문제 차단.
    /// </summary>
    public class Enemy : Entity
    {
        /// <summary>적 몸이 생겼다(Awake). 표현층(EnemyStateTint)이 몸 색 컴포넌트를 붙인다.</summary>
        public static event Action<Enemy> Created;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Created = null;

        [SerializeField] private EnemyData data;

        /// <summary><see cref="data"/>를 해석한 값(<see cref="EnemyData.Resolve"/>). 수치는 여기서 읽는다.</summary>
        [NonSerialized] private EnemyData stats;

        private EnemyControl enemyControl;

        public EnemyData Data => data;

        /// <summary>강화 개체인가. <see cref="ApplyEliteScale"/>가 켠다. 표시(<see cref="EliteAura"/>)가 읽는다.</summary>
        public bool IsElite { get; private set; }

        /// <summary>보스인가. 두뇌가 정한다(<see cref="EnemyBrainAsset.IsBoss"/>).</summary>
        public override bool IsBoss => data != null && data.brain != null && data.brain.IsBoss;

        public override Faction Faction => Faction.Enemy;

        protected override void Awake()
        {
            base.Awake();
            enemyControl = Control as EnemyControl;
            ApplyData(data);

            // 상태 색은 모든 적에게 붙어야 한다. 프리팹이 두 형태로 갈려 있어
            // 배선으로 보장하면 한쪽이 조용히 빠진다 — 표현층이 이 신호를 받아 코드로 붙인다.
            Created?.Invoke(this);
        }

        protected override void Start()
        {
            base.Start();
            BattleRegistry.RegisterEnemy(this);
        }

        /// <summary>
        /// 수치 테이블을 실제 컴포넌트에 밀어 넣는다. Awake가 부르고,
        /// 에디터 생성기도 같은 경로를 쓴다 — 주입 규칙이 두 벌이 되지 않게.
        /// </summary>
        public void ApplyData(EnemyData source)
        {
            data = source;
            // 변형 적은 수치를 원본에서 가져온다(EnemyData.statSource). 원본이 없으면 자기 자신이다.
            // 직렬화 칸(data)에는 애셋을 그대로 두고, 해석한 런타임 사본은 따로 든다 —
            // 에디터 생성기가 이 경로를 타면 사본(저장 안 되는 객체)이 프리팹에 박힌다.
            stats = source != null ? source.Resolve() : null;
            EnemyData d = stats;
            if (d == null) return;

            Stats.Set(StatType.AttackPower, d.atk);
            Stats.Set(StatType.MoveSpeed, d.moveSpeed);   // MoveState가 읽는다
            Combat.SetMaxHealth(d.hp);
            Combat.Weight = d.weight;

            // 투사체가 없는 데이터는 근접 그대로 둔다. null로 덮으면 프리팹 설정이 지워진다.
            if (d.basicProjectile != null)
                ConfigureBasicProjectile(d.basicProjectile, d.projectileSpeed,
                                         d.projectileRange, d.projectilePierce);

            if (enemyControl != null) enemyControl.ApplyData(d);
        }

        /// <summary>
        /// 강화 개체로 만든다. <see cref="ApplyData"/> <b>다음에</b> 불러야 한다 —
        /// ApplyData 가 표의 원본값으로 덮어쓰기 때문이다.
        ///
        /// 몸집은 건드리지 않는다. 판정(루트 콜라이더)은 그대로라 커 보이는 가장자리를 때렸는데
        /// 안 맞는 일이 생긴다. 화면 표시는 발밑 고리(<see cref="EliteAura"/>)와 적 체력 HUD 이름이 맡는다.
        /// </summary>
        /// <param name="guard">강인도. 0이면 안 준다. 이미 강인도가 있는 적(검객)은 프리팹 값을 지킨다.</param>
        /// <param name="guardBreakDuration">강인도가 깨졌을 때 그로기로 있는 시간(초).</param>
        public void ApplyEliteScale(float healthScale, float attackScale,
                                    float guard = 0f, float guardBreakDuration = 0f)
        {
            IsElite = true;

            float hp = Mathf.Max(1f, healthScale);
            float atk = Mathf.Max(1f, attackScale);

            float baseHp = stats != null ? stats.hp : Combat.Health.MaxValue;
            float baseAtk = stats != null ? stats.atk : Stats.GetValue(StatType.AttackPower, 10f);

            Combat.SetMaxHealth(baseHp * hp);
            Stats.Set(StatType.AttackPower, baseAtk * atk);

            if (guard > 0f && !Combat.HasGuard) Combat.SetGuard(guard, guardBreakDuration);

            BattleLog.Log(LogCategory.Combat,
                $"{name} 강화 개체 — 체력 x{hp:0.##}, 공격력 x{atk:0.##}, 강인도 {Combat.Guard.MaxValue:0.##}", this);
        }

        /// <summary>스테이지 종료 시 호출. AI와 전투 입력을 모두 멈춘다.</summary>
        public void StopAI()
        {
            BattleLog.Log(LogCategory.Combat, $"{name} AI 정지 (스테이지 종료)", this);
            if (enemyControl != null) enemyControl.SetActive(false);
        }

        private void OnDestroy()
        {
            BattleRegistry.Unregister(this);
        }
    }
}
