using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 함정. 꺼짐 → 예고 → 켜짐을 되풀이하고, 켜진 동안 위에 선 몸을 때린다.
    /// <see cref="idleSeconds"/>를 0으로 두면 늘 켜진 함정(독 웅덩이)이 된다.
    ///
    /// <b>뛰어넘을 수 있고 패링은 안 된다.</b> 막을 상대가 없는 타격이라 기준점을 안 싣는다 —
    /// <see cref="Combat"/>은 어디서 왔는지 모르는 타격을 패링하지 않는다.
    /// </summary>
    public class TrapProp : RoomProp
    {
        private const float BlinkHz = 5f;

        /// <summary>무적 등으로 흘린 몸을 다시 보는 간격. 매 프레임 때리면 로그가 쏟아진다.</summary>
        private const float RetrySeconds = 0.1f;

        private static readonly Color IdleColor = new Color(0.35f, 0.3f, 0.35f, 0.45f);
        private static readonly Color TelegraphColor = new Color(1f, 0.65f, 0.15f, 0.8f);
        private static readonly Color ActiveColor = new Color(1f, 0.2f, 0.15f, 0.85f);

        [Header("박자")]
        [Tooltip("꺼져 있는 시간. 0이면 늘 켜져 있다.")]
        [SerializeField, Min(0f)] private float idleSeconds = 2f;
        [Tooltip("켜지기 전 예고. 0.4초보다 짧게 적어도 0.4초로 돈다.")]
        [SerializeField, Min(0f)] private float telegraphSeconds = 0.8f;
        [Tooltip("켜져 있는 시간.")]
        [SerializeField, Min(0f)] private float activeSeconds = 0.6f;
        [Tooltip("박자를 이만큼 앞당겨 시작한다. 나란히 놓은 함정을 번갈아 켤 때 쓴다.")]
        [SerializeField, Min(0f)] private float startOffset;

        [Header("타격")]
        [SerializeField, Min(0f)] private float damage = 5f;
        [Tooltip("같은 몸을 다시 때리는 간격. 0이면 켜질 때마다 한 번. 늘 켜진 함정은 최소 0.5초.")]
        [SerializeField, Min(0f)] private float hitInterval;
        [SerializeField, Min(0f)] private float hitStun = 0.25f;
        [Tooltip("보던 방향의 뒤로 밀어낼 거리. 0이면 안 민다.")]
        [SerializeField, Min(0f)] private float pushDistance;
        [Tooltip("거는 상태(빙결 · 스턴 등). None이면 안 건다.")]
        [SerializeField] private Debuff debuff;
        [SerializeField, Min(0f)] private float debuffSeconds;
        [Tooltip("발이 이 높이보다 위면 안 맞는다.")]
        [SerializeField, Min(0f)] private float reach = 0.4f;

        [Header("누가 맞나")]
        [SerializeField] private bool hitsAllies = true;
        [SerializeField] private bool hitsEnemies = true;
        [Tooltip("늘 켜진 함정(idleSeconds 0)이 적에게 주는 피해 배율. 이때 적은 경직 · 밀림 · 상태 없이 피해만 받는다.\n\n" +
                 "켜졌다 꺼지는 함정은 이 값을 안 본다.")]
        [SerializeField, Range(0f, 1f)] private float alwaysOnEnemyDamageScale = 0.3f;

        /// <summary>몸마다 다시 맞을 수 있는 시각(<see cref="clock"/> 기준).</summary>
        private readonly Dictionary<Combat, float> nextHitAt = new Dictionary<Combat, float>();

        private float clock;
        private TrapPhase phase = TrapPhase.Idle;

        public TrapPhase Phase => phase;

        protected override void Start()
        {
            base.Start();
            clock = startOffset;
            SetUpFloorView(IdleColor);
        }

        private void Update()
        {
            if (!IsLive)
            {
                phase = TrapPhase.Idle;
                Paint();
                return;
            }

            if (GameplayModal.IsOpen) return;

            float dt = TimeControl.DeltaTime;
            if (dt <= 0f) return;

            clock += dt;

            TrapPhase now = TrapCycleRules.PhaseAt(clock, idleSeconds, telegraphSeconds, activeSeconds);
            if (now != phase && now == TrapPhase.Active) nextHitAt.Clear();
            phase = now;

            Paint();

            if (phase != TrapPhase.Active) return;
            if (hitsAllies) Strike(BattleRegistry.Allies);
            if (hitsEnemies) Strike(BattleRegistry.Enemies);
        }

        private void Strike(IReadOnlyList<Entity> bodies)
        {
            RoomRect area = Footprint;

            // 뒤에서부터 돈다. 맞고 죽은 몸이 목록에서 빠져도 아직 안 본 칸이 밀리지 않는다.
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                if (i >= bodies.Count) continue;

                Entity body = bodies[i];
                if (body == null || !body.isActiveAndEnabled || !body.IsTargetable) continue;

                Combat combat = body.Combat;
                if (combat == null || combat.IsDead || body.Physics == null) continue;
                if (!RoomPropRules.TrapTouches(in area, body.Physics.GroundPosition, body.Physics.Height, reach)) continue;
                if (nextHitAt.TryGetValue(combat, out float at) && clock < at) continue;

                bool landed = StrikeBody(body, combat);

                nextHitAt[combat] = clock + (landed
                    ? TrapCycleRules.RepeatAfter(hitInterval, TrapCycleRules.IsAlwaysOn(idleSeconds))
                    : RetrySeconds);
            }
        }

        /// <summary>누가 밟았느냐로 갈린다. 규칙은 <see cref="TrapVictimRules"/>에 있다.</summary>
        private bool StrikeBody(Entity body, Combat combat)
        {
            bool isEnemy = body.Faction == Faction.Enemy;
            bool isBoss = body is Enemy enemy && enemy.IsBoss;
            bool alwaysOn = TrapCycleRules.IsAlwaysOn(idleSeconds);

            var dealt = new DamageData(damage * TrapVictimRules.DamageScale(isEnemy, alwaysOn, alwaysOnEnemyDamageScale));

            if (TrapVictimRules.DamageOnly(isEnemy, isBoss, alwaysOn))
                return combat.HitDamageOnly(in dealt);

            HitData hit = BuildHit(in dealt);
            return combat.Hit(in hit, null);
        }

        private HitData BuildHit(in DamageData dealt) => new HitData
        {
            damageData = dealt,
            targetState = CombatState.Neutral,
            nextState = CombatState.LightHit,
            mode = KnockbackMode.Fixed,
            fixedDir = Vector3.back,
            pushDistance = pushDistance,
            hitStunDuration = hitStun,
            debuff = debuff,
            debuffDuration = debuffSeconds,
        };

        /// <summary>구간을 색으로 알린다. 그림을 꽂아도 그 위에 색이 입혀진다.</summary>
        private void Paint()
        {
            if (view == null) return;

            switch (phase)
            {
                case TrapPhase.Active:
                    view.color = ActiveColor;
                    return;
                case TrapPhase.Telegraph:
                    view.color = Color.Lerp(IdleColor, TelegraphColor, Mathf.PingPong(clock * BlinkHz, 1f));
                    return;
                default:
                    view.color = IdleColor;
                    return;
            }
        }

#if UNITY_EDITOR
        protected override Color GizmoColor => new Color(1f, 0.25f, 0.2f);
#endif
    }
}
