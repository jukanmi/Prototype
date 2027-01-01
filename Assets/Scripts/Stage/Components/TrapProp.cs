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

        /// <summary>가시가 솟는 데 걸리는 시간. 판정은 켜지는 순간부터라 길면 안 솟은 가시에 맞는다.</summary>
        private const float RiseSeconds = 0.06f;

        /// <summary>그림에 그려진 구멍 줄 사이 간격 ÷ 판 깊이.</summary>
        private const float SpikeRowGap = 92f / 307f;
        private const int SpikeRows = 3;

        [Header("그림 (판이 비면 색칠한 상자)")]
        [Tooltip("바닥 판. 늘 보인다.")]
        [SerializeField] private Sprite plateSprite;
        [Tooltip("판 위에 얹는 빛. 흰 그림이라 구간 색이 그대로 입혀진다.")]
        [SerializeField] private Sprite glowSprite;
        [Tooltip("예고 때 살짝 나온 가시 한 줄.")]
        [SerializeField] private Sprite spikeTipSprite;
        [Tooltip("켜졌을 때 솟은 가시 한 줄.")]
        [SerializeField] private Sprite spikeUpSprite;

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

        private SpriteRenderer glow;
        private readonly SpriteRenderer[] spikes = new SpriteRenderer[SpikeRows];
        private float activeFor;

        protected override void Start()
        {
            base.Start();
            clock = startOffset;
            if (view == null && plateSprite != null) SetUpArt();
            else SetUpFloorView(IdleColor);
            Paint();
        }

        /// <summary>
        /// 판과 빛은 바닥에 눕히고, 가시는 줄마다 세워 캐릭터와 같은 기준으로 정렬한다 —
        /// 그래야 함정 위에 선 몸이 뒷줄 앞, 앞줄 뒤에 보인다.
        /// </summary>
        private void SetUpArt()
        {
            view = MakeFloorLayer("PlateView", plateSprite, SpawnTelegraph.SortingOrder);
            if (glowSprite != null) glow = MakeFloorLayer("GlowView", glowSprite, SpawnTelegraph.SortingOrder + 1);

            for (int i = 0; i < SpikeRows; i++)
            {
                float z = (i - (SpikeRows - 1) * 0.5f) * SpikeRowGap * size.y;
                SpriteRenderer row = MakeLayer("SpikeView", null);
                row.transform.SetPositionAndRotation(transform.position + new Vector3(0f, 0.02f, z), BeltScroll.Billboard);
                row.sortingOrder = Mathf.RoundToInt(-(transform.position.z + z) * SortingPrecision);
                spikes[i] = row;
            }
        }

        private SpriteRenderer MakeFloorLayer(string layerName, Sprite sprite, int order)
        {
            SpriteRenderer sr = MakeLayer(layerName, sprite);
            Vector2 drawn = sprite.bounds.size;
            sr.transform.SetPositionAndRotation(transform.position + Vector3.up * 0.02f, BeltScrollView.LieOnGround);
            sr.transform.localScale = new Vector3(size.x / drawn.x, size.y / drawn.y, 1f);
            sr.sortingOrder = order;
            return sr;
        }

        private SpriteRenderer MakeLayer(string layerName, Sprite sprite)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            return sr;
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
            if (now != phase && now == TrapPhase.Telegraph) Sfx.Play(SfxId.TrapWarn);
            if (now != phase && now == TrapPhase.Active) Sfx.Play(SfxId.TrapSpike);
            activeFor = now == TrapPhase.Active && phase == TrapPhase.Active ? activeFor + dt : 0f;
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

            var dealt = new DamageData(damage * TrapVictimRules.DamageScale(isEnemy, alwaysOn, alwaysOnEnemyDamageScale))
            {
                label = "함정",
            };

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

        /// <summary>구간을 알린다. 판 그림이 있으면 빛과 가시로, 없으면 상자 색으로.</summary>
        private void Paint()
        {
            float blink = Mathf.PingPong(clock * BlinkHz, 1f);

            if (spikes[0] != null)
            {
                PaintArt(blink);
                return;
            }

            if (view == null) return;

            switch (phase)
            {
                case TrapPhase.Active:
                    view.color = ActiveColor;
                    return;
                case TrapPhase.Telegraph:
                    view.color = Color.Lerp(IdleColor, TelegraphColor, blink);
                    return;
                default:
                    view.color = IdleColor;
                    return;
            }
        }

        private void PaintArt(float blink)
        {
            if (glow != null)
            {
                glow.enabled = phase != TrapPhase.Idle;
                glow.color = phase == TrapPhase.Active
                    ? ActiveColor
                    : TelegraphColor.WithAlpha(Mathf.Lerp(0.25f, TelegraphColor.a, blink));
            }

            Sprite spike = phase == TrapPhase.Active ? spikeUpSprite
                         : phase == TrapPhase.Telegraph ? spikeTipSprite : null;
            float rise = phase == TrapPhase.Active ? Mathf.Lerp(0.4f, 1f, activeFor / RiseSeconds) : 1f;

            foreach (SpriteRenderer row in spikes)
            {
                row.sprite = spike;
                if (spike == null) continue;

                float scale = size.x / spike.bounds.size.x;
                row.transform.localScale = new Vector3(scale, scale * rise, 1f);
            }
        }

#if UNITY_EDITOR
        protected override Color GizmoColor => new Color(1f, 0.25f, 0.2f);
#endif
    }
}
