using System;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 적 특수 행동 패턴 하나의 정의. 판정 · 이동 · 연출 · 버프를 전부 데이터로 들고 있다.
    /// 언제 쓸지(사거리 · HP · 쿨)는 여기 없다 — 그건 판단이라 <see cref="BossBrainAsset"/>이 갖는다.
    /// </summary>
    [Serializable]
    public struct EnemyPattern
    {
        [Tooltip("인스펙터와 로그에서 이 패턴을 부르는 이름.")]
        public string label;

        [Header("차징")]
        [Tooltip("힘을 모으는 시간. 0이면 차징 패턴이 아니다 — 예고부터 시작한다.\n\n" +
                 "이 구간에는 예고(!)를 켜지 않는다. 머리 위 게이지가 대신 알린다.")]
        public float chargeTime;
        [Tooltip("차징 중 재생할 Animator 상태 이름. 비우면 예고 클립을 그대로 쓴다.")]
        public string chargeClip;

        [Header("타이밍")]
        [Tooltip("예고. 시작할 때 정한 방향을 보고 제자리에 선다 — 플레이어가 피할 창.")]
        public float telegraph;
        [Tooltip("발동. 이 구간 안에서 히트박스가 hitCount번 켜진다.")]
        public float active;
        [Tooltip("후딜. 반격당하는 구간.")]
        public float recovery;

        [Header("판정")]
        [Tooltip("발동 시작에서 첫 타격까지의 시간. 0이면 발동하는 순간 친다(예전 동작).\n\n" +
                 "발동 클립이 내려치는 그림보다 앞에서 시작할 때, 칼이 닿는 프레임에 판정을 맞추는 자리다.")]
        public float firstHitDelay;
        [Tooltip("발동 구간에서 히트박스를 켜는 횟수. 연타는 2 이상.")]
        public int hitCount;
        [Tooltip("한 번 켜져 있는 시간.")]
        public float hitDuration;
        [Tooltip("데미지 = 공격력 x 이 배율.")]
        public float damageScale;
        [Tooltip("이 패턴이 쓰는 히트박스. 비우면 평타 히트박스를 쓴다.")]
        public Attack hitbox;
        public HitData hit;

        [Header("투척 (곡사)")]
        [Tooltip("넣으면 히트박스 대신 이 투사체를 <b>패턴 시작 때 찍은 대상 자리</b>로 던진다. " +
                 "날아가는 동안은 아무도 안 맞고 도착점에서만 터진다 — 바닥 예고 원이 곧 판정이다.")]
        public Projectile throwProjectile;
        [Tooltip("투척 속도.")]
        public float throwSpeed;
        [Tooltip("도착 폭발 반경. 바닥 예고 원의 크기이기도 하다.")]
        public float blastRadius;
        [Tooltip("포물선 꼭대기 높이(그림만). 0이면 수평으로 날아간다.")]
        public float arcHeight;
        [Tooltip("폭발 연출.")]
        public SkillVfx blastVfx;
        [Tooltip("켜면 도착 폭발 중심에 폭발 연출(섬광 · 충격파 링)을 한 번 그린다. 원이 비어 있어도 터지는 그림이 나온다.")]
        public bool throwBurst;

        [Header("이동")]
        [Tooltip("발동 중 전진 속도. 0이면 제자리에서 휘두른다.")]
        public float advanceSpeed;
        [Tooltip("적중·벽·장애물 접촉이 발동을 끊는가. 돌진 계열만 켠다. 장애물에 박으면 스턴까지 걸린다.")]
        public bool cancelOnContact;

        [Header("연출")]
        [Tooltip("예고 중 재생할 Animator 상태 이름. 비우면 안 바꾼다.")]
        public string telegraphClip;
        [Tooltip("발동 중 재생할 Animator 상태 이름. 비우면 안 바꾼다.")]
        public string activeClip;
        [Tooltip("켜면 연타마다 발동 클립을 처음부터 다시 튼다. 한 번 휘두르는 클립으로 연속 베기를 만들 때 쓴다.")]
        public bool replayClipPerHit;

        [Header("버프 (격노 등)")]
        [Tooltip("발동 시 공격력에 곱한다. 1 이하면 버프 없음.")]
        public float attackPowerScale;
        [Tooltip("발동 시 이동속도에 곱한다. 1 이하면 버프 없음.")]
        public float moveSpeedScale;
        [Tooltip("발동 시 평타 쿨에 곱한다. 1 미만이면 빨라진다. 0이면 안 건드린다.")]
        public float attackIntervalScale;

        [Header("사용 제한")]
        [Tooltip("전투당 한 번만. 격노처럼 되돌릴 수 없는 패턴에 쓴다.")]
        public bool once;

        [Header("페이즈 전환")]
        [Tooltip("체력이 이 비율까지 내려가면 거리 · 쿨 · 하던 행동과 상관없이 바로 이 패턴을 쓴다. 0이면 전환이 아니다.\n\n" +
                 "체력은 이 비율에서 멈추고, 발동이 끝날 때까지 무적이다. 후딜부터 다시 맞는다.")]
        [Range(0f, 1f)] public float shiftHealthRatio;
    }

    /// <summary>
    /// 적의 특수 행동 <b>실행</b>. 여러 패턴을 하나의 컴포넌트가 들고,
    /// 브레인이 지목한 인덱스를 <see cref="EnemySpecialSequence"/>에 태워 돌린다.
    ///
    /// 보스는 패턴 여럿, 돌진병은 패턴 하나(전진 · 접촉 시 끊김)를 든다. 예전에는 돌진병 전용
    /// 실행기(EnemyChargeAction)가 따로 있었는데, 이 실행기의 패턴 1개와 줄마다 같아서 합쳤다.
    ///
    /// 패턴마다 컴포넌트를 만들지 않는 이유는 <see cref="IEnemySpecialAction"/>에 적어 뒀다 —
    /// 인스펙터의 컴포넌트 순서가 패턴 번호가 되면 순서를 바꾸는 것만으로 기술이 뒤바뀐다.
    /// </summary>
    [RequireComponent(typeof(Entity))]
    public class EnemyPatternAction : MonoBehaviour, IEnemySpecialAction, IChargeState
    {
        [SerializeField] private EnemyPattern[] patterns;

        [Tooltip("돌진하다 장애물 · 파괴물에 박았을 때 굳는 시간. 방 벽은 멈추기만 한다. 0이면 끈다.")]
        [SerializeField, Min(0f)] private float obstacleStunSeconds = 1f;

        private Entity owner;
        private EntityAnimator animator;
        private EnemyControl control;
        private EnemySpecialSequence sequence;

        private Entity target;
        private int current = -1;

        /// <summary>
        /// 이 패턴이 나갈 방향. <b>시작하는 순간</b> 타겟 쪽으로 정하고 끝까지 안 바꾼다 — 유도가 없다.
        /// 차징 · 예고를 보고 옆으로 빠지면 피한다. XZ 단위 벡터.
        /// </summary>
        private Vector3 aim;

        /// <summary>
        /// 투척 패턴이 노리는 바닥 자리. 시작하는 순간 대상 발밑으로 정하고 끝까지 안 바꾼다 —
        /// 예고 원을 보고 빠져나가면 피한다(<see cref="EnemyPattern.throwProjectile"/>).
        /// </summary>
        private Vector3 throwPoint;

        /// <summary>1회성 패턴을 이미 썼는지. 브레인이 무상태라 여기서 기억해야 한다.</summary>
        private bool[] used;

        // ── 페이즈 전환 ──
        /// <summary>전환으로 쓸 패턴 번호. 없으면 -1.</summary>
        private int shiftIndex = -1;

        public int ShiftIndex => shiftIndex;

        /// <summary>체력이 문턱에 닿았고 아직 전환을 시작하지 못했다. 이미 무적이다.</summary>
        public bool ShiftPending { get; private set; }

        /// <summary>전환 중(포효 ~ 충격파). 이 동안 무적이고 아무것도 끊지 못한다.</summary>
        public bool IsShifting { get; private set; }

        private static readonly Color ShiftColor = new Color(1f, 0.4f, 0.2f, 1f);

        /// <summary>분노를 모으는 동안 이 간격으로 붉은 고리가 뿜어져 나온다. 갈수록 커진다.</summary>
        private const float PulseInterval = 0.3f;
        private const float PulseRadius = 1.1f;
        private const float PulseGrowth = 0.45f;

        /// <summary>지금까지 뿜은 고리 수.</summary>
        private int pulses;

        // ── 발동 구간의 히트박스 점멸 상태 ──
        private int hitsFired;
        private bool hitboxOpen;
        private float hitboxCloseAt;
        private float phaseTime;

        private bool wired;

        public int Count => patterns != null ? patterns.Length : 0;
        public bool IsRunning => sequence != null && sequence.IsRunning;

        public EnemySpecialPhase Phase => sequence != null ? sequence.Phase : EnemySpecialPhase.Idle;

        // ── 차징 (IChargeState) ─────────────────────────
        // 머리 위 게이지(ChargeGauge)가 Entity.ChargeState 로 읽어 그린다.

        public bool IsCharging => Phase == EnemySpecialPhase.Charge;

        public float ChargeRatio => sequence != null ? sequence.ChargeProgress : 0f;

        /// <summary>패턴 표. 프리팹 배선 검사용 읽기 전용 창구.</summary>
        public EnemyPattern[] Patterns => patterns;

        private void Awake()
        {
            owner = GetComponent<Entity>();
            animator = GetComponent<EntityAnimator>();
            control = GetComponent<EnemyControl>();
            sequence = new EnemySpecialSequence();
            used = new bool[Count];

            for (int i = 0; i < Count; i++)
                if (patterns[i].shiftHealthRatio > 0f) shiftIndex = i;
        }

        // 체력 최대치는 Enemy.Awake가 채운다. 그 뒤에 듣기 시작한다.
        private void Start()
        {
            if (shiftIndex >= 0 && owner.Combat != null) owner.Combat.Health.OnChanged += HandleHealth;
        }

        private void OnDestroy()
        {
            if (shiftIndex >= 0 && owner != null && owner.Combat != null) owner.Combat.Health.OnChanged -= HandleHealth;
        }

        // ── 페이즈 전환 ─────────────────────────────────

        /// <summary>
        /// 문턱에 닿는 그 타격에서 바로 무적을 건다. 체력도 문턱에 세운다 —
        /// 안 그러면 큰 한 방이 전환을 건너뛰고 보스를 그대로 눕힌다.
        /// 여기는 피격 처리 도중이라 몸은 건드리지 않는다. 시작은 다음 틱에 <see cref="EnemyControl"/>이 부른다.
        /// </summary>
        private void HandleHealth(Energy health)
        {
            float ratio = patterns[shiftIndex].shiftHealthRatio;
            if (ShiftPending || used[shiftIndex] || health.Ratio > ratio) return;

            ShiftPending = true;
            owner.Combat.AssistInvulnerable = true;
            if (health.Ratio < ratio) health.SetRatio(ratio);
        }

        /// <summary>하던 것을 전부 끊고 전환 패턴을 시작한다. 노릴 대상이 없으면 못 하고, 다음 틱에 다시 시도한다.</summary>
        public bool TryBeginShift(Entity patternTarget)
        {
            if (!ShiftPending || patternTarget == null) return false;

            Cancel();
            owner.Combat.ClearHitStun();
            owner.Combat.ClearDebuffs();
            owner.Combat.RecoverGuard();
            owner.Physics.ResetInertia();
            owner.ForceIdle();

            ShiftPending = false;
            if (!TryStart(shiftIndex, patternTarget))
            {
                owner.Combat.AssistInvulnerable = false;
                return false;
            }

            IsShifting = true;
            pulses = 0;
            owner.Combat.AssistInvulnerable = true;
            CombatEvents.RaisePhaseShift(owner.Combat, burst: false);
            BattleLog.Log(LogCategory.State, $"<b>{name} 페이즈 전환</b> — '{Label(shiftIndex)}' 끝까지 무적", this);
            return true;
        }

        private void TickPulse()
        {
            if (phaseTime < pulses * PulseInterval) return;
            Shockwave(PulseRadius + PulseGrowth * pulses);
            pulses++;
        }

        private void Shockwave(float radius)
            => BattleVfxSink.Current?.Shockwave(owner.Physics.GroundPosition, owner.Physics.Height, radius, ShiftColor);

        /// <summary>무적을 반드시 되돌린다. 발동이 끝나거나 중간에 정리될 때 모두 여기를 지난다.</summary>
        private void EndShift()
        {
            if (!IsShifting) return;
            IsShifting = false;
            if (owner != null && owner.Combat != null) owner.Combat.AssistInvulnerable = false;
        }

        public bool TryStart(int index, Entity patternTarget)
        {
            if (sequence == null || sequence.IsRunning) return false;
            if (patternTarget == null) return false;
            if (index < 0 || index >= Count) return false;
            if (used[index]) return false;

            EnemyPattern p = patterns[index];

            // 소모는 끝날 때가 아니라 <b>시작할 때</b> 기록한다. 발동 도중 경직으로 끊겨도
            // 버프는 이미 걸렸을 수 있어서, 끝까지 갔을 때만 세면 격노가 두 번 걸린다.
            if (p.once) used[index] = true;

            current = index;
            target = patternTarget;
            aim = AimDirection().normalized;
            throwPoint = GroundOf(patternTarget);
            hitsFired = 0;
            hitboxOpen = false;
            phaseTime = 0f;

            sequence.Begin(p.chargeTime, p.telegraph, p.active, p.recovery);
            CombatDebugSink.Current?.BeginAction(this, owner, Label(index), sequence.ChargeDuration + sequence.TelegraphDuration,
                                                 sequence.RecoveryDuration);
            PlayClip(sequence.Phase == EnemySpecialPhase.Charge ? ChargeClipOf(p) : p.telegraphClip);
            owner.SetTelegraph(sequence.ShouldShowTelegraph);

            BattleLog.Log(LogCategory.State,
                sequence.Phase == EnemySpecialPhase.Charge
                    ? $"{name} 패턴 '{Label(index)}' <color=#FFD166>차징 시작</color> " +
                      $"({p.chargeTime:0.##}s) → {patternTarget.name}"
                    : $"{name} 패턴 '{Label(index)}' 예고 시작 → {patternTarget.name}", this);
            return true;
        }

        /// <summary>차징 중 재생할 상태. 비어 있으면 예고 클립을 쓴다 — 둘 다 정지 자세라 그대로 쓸 수 있다.</summary>
        private static string ChargeClipOf(in EnemyPattern p)
            => string.IsNullOrEmpty(p.chargeClip) ? p.telegraphClip : p.chargeClip;

        public void Tick(float dt)
        {
            if (sequence == null || !sequence.IsRunning) return;

            EnemySpecialPhase before = sequence.Phase;
            sequence.Tick(dt * PaceOf(before), aim);
            EnemySpecialPhase after = sequence.Phase;
            owner.ActionPace = PaceOf(after);

            if (before != after) HandleTransition(after);

            // 발동 TelegraphLead초 전부터만 번쩍인다. 예고 단계 전체를 켜면 패턴마다
            // "!에서 타격까지"가 달라져 패링 타이밍을 익힐 수 없다.
            owner.SetTelegraph(sequence.ShouldShowTelegraph);

            // 단계가 바뀌면 sequence의 타이머가 0으로 되감긴다. 문턱 판정이 쓰는 시각도
            // 같은 값을 봐야 하므로 매 프레임 여기서 받아 온다.
            phaseTime = sequence.PhaseTime;

            switch (after)
            {
                case EnemySpecialPhase.Charge:
                case EnemySpecialPhase.Telegraph:
                    // 시작할 때 정한 방향을 지킨다. 따라 돌지 않는다.
                    owner.Physics.Face(aim);
                    owner.Physics.Move(Vector3.zero, 0f);
                    if (IsShifting) TickPulse();
                    break;

                case EnemySpecialPhase.Active:
                    TickActive();
                    break;
            }

            // 적중이 발동을 끊었다. 구독이 남아 있으면 아직 정리 전이다.
            if (wired && sequence.Phase == EnemySpecialPhase.Recovery)
                HandleTransition(EnemySpecialPhase.Recovery);
        }

        /// <summary>
        /// 이 단계의 빠르기. 공격 속도(<see cref="Entity.AttackSpeedScale"/> — 냉기가 늦춘다)와 전조 감속을 곱한다.
        /// 발동에는 안 건다. 판정이 열린 시간이 늘어나면 돌진이 더 멀리 가서 느려진 적이 오히려 세진다.
        /// </summary>
        private float PaceOf(EnemySpecialPhase phase)
        {
            if (phase == EnemySpecialPhase.Active) return 1f;
            return owner.AttackSpeedScale * (IsWindup(phase) ? owner.WindupSpeedScale : 1f);
        }

        /// <summary>전조인가 — 차징과 예고. 전조 감속(<see cref="Entity.WindupSpeedScale"/>)이 걸리는 구간이다.</summary>
        private static bool IsWindup(EnemySpecialPhase phase)
            => phase == EnemySpecialPhase.Charge || phase == EnemySpecialPhase.Telegraph;

        public void Cancel()
        {
            if (sequence == null || !sequence.IsRunning) return;

            // 모으던 도중이면 아무것도 터지지 않는다. 끊는 데 성공한 쪽이 그걸 알아야 한다.
            bool wasCharging = IsCharging;
            string label = current >= 0 && current < Count ? Label(current) : "?";

            sequence.Cancel();
            Teardown();
            CombatDebugSink.Current?.EndAction(this);
            owner.SetTelegraph(false);
            owner.ActionPace = 1f;
            current = -1;
            target = null;

            BattleLog.Log(LogCategory.State,
                wasCharging
                    ? $"{name} '{label}' <color=#4CC9F0><b>차징 무산</b></color> — 아무것도 터지지 않는다"
                    : $"{name} 패턴 취소", this);
        }

        // ── 범위 표시 ───────────────────────────────────

        /// <summary>
        /// 곧 때릴 자리. 차징 · 예고 중에만 내놓는다.
        ///
        /// 전진 패턴은 상자가 쓸고 지나갈 거리(<c>advanceSpeed × active</c>)까지 더한다 —
        /// 돌진베기를 발밑 상자만 그려 주면 "표시 밖인데 맞았다"가 된다.
        /// </summary>
        public bool TryGetRange(out AttackRangePreview range)
        {
            range = default;

            if (sequence == null || current < 0 || current >= Count) return false;
            if (Phase != EnemySpecialPhase.Charge && Phase != EnemySpecialPhase.Telegraph) return false;
            if (owner == null || owner.Physics == null) return false;

            EnemyPattern p = patterns[current];

            // 투척은 내 몸이 아니라 찍어 둔 자리를 때린다. 그 자리에 폭발 반경 그대로 원을 깐다.
            if (p.throwProjectile != null)
            {
                range = AttackRangePreview.FromCircle(throwPoint, p.blastRadius, WindupProgress());
                return true;
            }

            Attack box = Hitbox(p);

            // 둘레 판정이 먼저다. 원반은 방향을 안 타므로 정면·전진 계산이 통째로 필요 없다.
            if (AttackRangePreview.TryReadDisk(box, out Vector3 diskCenter, out float diskRadius))
            {
                range = AttackRangePreview.FromCircle(diskCenter, diskRadius, WindupProgress());
                return true;
            }

            if (!AttackRangePreview.TryReadBox(box, owner.transform,
                                               out Vector3 localOffset, out Vector3 size))
                return false;

            range = AttackRangePreview.FromBox(
                owner.Physics.GroundPosition, owner.Physics.Facing,
                localOffset, size,
                p.advanceSpeed * p.active,
                WindupProgress());

            return true;
        }

        /// <summary>
        /// 타격까지의 진행도. 차징과 예고를 <b>이어서</b> 센다 —
        /// 표시가 진해지는 속도가 단계 경계에서 튀면 "언제 오는지"를 눈으로 읽을 수 없다.
        /// </summary>
        private float WindupProgress()
        {
            float total = sequence.ChargeDuration + sequence.TelegraphDuration;
            if (total <= 0f) return 1f;

            float elapsed = Phase == EnemySpecialPhase.Charge
                ? sequence.PhaseTime
                : sequence.ChargeDuration + sequence.PhaseTime;

            return Mathf.Clamp01(elapsed / total);
        }

        // ── 발동 구간 ───────────────────────────────────

        /// <summary>
        /// 히트박스를 <c>hitCount</c>번 나눠 켠다. 매번 <see cref="Attack.Begin"/>을 새로 부르므로
        /// 이미 맞은 목록이 비워져 <b>같은 대상이 연타를 다 맞는다</b> — 그게 연타의 정의다.
        /// </summary>
        private void TickActive()
        {
            EnemyPattern p = patterns[current];

            // 전진. Dash는 속도를 매 프레임 덮어쓴다. 감속에 먹히지 않게 계속 밀어 준다.
            if (p.advanceSpeed > 0f) owner.Physics.Dash(sequence.LockedDirection, p.advanceSpeed);
            else owner.Physics.Move(Vector3.zero, 0f);

            // 첫 타 지연. 발동 클립이 내려치는 그림보다 앞에서 시작하면 그만큼 미룬다.
            float t = phaseTime - Mathf.Max(0f, p.firstHitDelay);
            if (t < 0f) return;

            if (p.throwProjectile != null)
            {
                // 투척은 한 번이다. 히트박스를 안 켠다 — 판정은 날아간 폭탄이 도착점에서 낸다.
                if (hitsFired == 0)
                {
                    Throw(in p);
                    hitsFired = 1;
                }
                return;
            }

            Attack box = Hitbox(p);
            if (box == null) return;

            // 닫기가 먼저다. 순서가 뒤집히면 방금 연 히트박스를 같은 프레임에 도로 닫는다.
            if (hitboxOpen && phaseTime >= hitboxCloseAt)
            {
                box.End();
                hitboxOpen = false;
            }

            int total = Mathf.Max(1, p.hitCount);
            float window = Mathf.Max(0f, p.active - Mathf.Max(0f, p.firstHitDelay));
            while (hitsFired < total && t >= HitTime(window, hitsFired, total))
            {
                if (p.replayClipPerHit && hitsFired > 0) PlayClip(p.activeClip, window / total);
                // 전환은 때리는 게 아니라 밀어내는 것이다. 피해도, 몸에 튀는 타격 파편도 없다.
                if (IsShifting) box.Begin(BuildHit(p), new SkillVfx { custom = true });
                else box.Begin(BuildHit(p));
                hitboxOpen = true;
                hitboxCloseAt = phaseTime + Mathf.Max(0.01f, p.hitDuration);
                hitsFired++;
            }
        }

        /// <summary>
        /// i번째 타격이 발동 구간 안에서 나가는 시각. 구간을 균등하게 나눈다.
        ///
        /// 순수 함수라 테스트가 직접 부른다 — 다단히트가 한 프레임에 몰려 세 번이
        /// 한 번처럼 보이는 버그는 씬에서 눈으로 잡기 가장 어려운 종류다.
        /// </summary>
        public static float HitTime(float activeDuration, int index, int total)
            => total <= 1 ? 0f : Mathf.Max(0f, activeDuration) * index / total;

        private void HandleTransition(EnemySpecialPhase next)
        {
            EnemyPattern p = patterns[current];

            switch (next)
            {
                case EnemySpecialPhase.Telegraph:
                    // 차징을 거쳐 왔을 때만 여기 온다. 모으던 자세에서 내려치기 직전 자세로.
                    PlayClip(p.telegraphClip);
                    BattleLog.Log(LogCategory.State,
                        $"{name} '{Label(current)}' 차징 완료 — 예고 {p.telegraph:0.##}s 뒤 발동", this);
                    break;

                case EnemySpecialPhase.Active:
                    CombatDebugSink.Current?.ActivateAction(this);
                    if (p.cancelOnContact) Wire(p);
                    ApplyBuffs(p);
                    if (IsShifting)
                    {
                        Shockwave(2f);
                        Shockwave(3.2f);
                        CombatEvents.RaisePhaseShift(owner.Combat, burst: true);
                    }
                    PlayClip(p.activeClip, p.replayClipPerHit ? p.active / Mathf.Max(1, p.hitCount) : p.active);
                    break;

                case EnemySpecialPhase.Recovery:
                    CombatDebugSink.Current?.RecoverAction(this);
                    Teardown();
                    owner.Physics.ResetInertia();
                    owner.Physics.Move(Vector3.zero, 0f);
                    break;

                case EnemySpecialPhase.Idle:
                    Teardown();
                    CombatDebugSink.Current?.EndAction(this);
                    current = -1;
                    target = null;
                    break;
            }
        }

        /// <summary>
        /// 격노 계열. 되돌리지 않으므로 <c>once</c>와 짝지어 쓴다 —
        /// 매번 곱하면 몇 번 만에 손댈 수 없는 수치가 된다.
        /// </summary>
        private void ApplyBuffs(in EnemyPattern p)
        {
            if (p.attackPowerScale > 1f)
                owner.Stats.Set(StatType.AttackPower,
                                owner.Stats.GetValue(StatType.AttackPower) * p.attackPowerScale);

            if (p.moveSpeedScale > 1f)
                owner.Stats.Set(StatType.MoveSpeed,
                                owner.Stats.GetValue(StatType.MoveSpeed) * p.moveSpeedScale);

            if (p.attackIntervalScale > 0f && control != null)
                control.ScaleAttackInterval(p.attackIntervalScale);
        }

        private HitData BuildHit(in EnemyPattern p)
        {
            HitData h = p.hit;
            float scale = p.damageScale > 0f ? p.damageScale : 1f;
            h.damageData.damage = IsShifting ? 0f : owner.Stats.GetValue(StatType.AttackPower, h.damageData.damage) * scale;
            h.damageData.label = p.label;
            return h;
        }

        /// <summary>?. 가 안전하도록 유니티의 가짜 null을 진짜 null로 정규화해서 돌려준다.</summary>
        private Attack Hitbox(in EnemyPattern p)
        {
            if (p.hitbox != null) return p.hitbox;
            if (owner != null && owner.BasicAttack != null) return owner.BasicAttack;
            return null;
        }

        /// <summary>
        /// 찍어 둔 자리로 던진다. 출발은 내 총구, 도착은 그 자리의 같은 높이 —
        /// 수평 사거리가 곧 남은 거리라서 <c>detonateOnArrival</c>가 정확히 그 자리에서 터진다.
        /// </summary>
        private void Throw(in EnemyPattern p)
        {
            if (owner == null || owner.Physics == null) return;

            Projectile shot = Instantiate(p.throwProjectile);

            // 평타와 같은 레이어를 물려받아야 충돌 매트릭스가 맞는다(Entity.FireBasicProjectile과 같은 규칙).
            Attack basic = owner.BasicAttack;
            int layer = basic != null ? basic.gameObject.layer : gameObject.layer;

            Vector3 from = shot.Muzzle(owner.Physics);
            Vector3 to = throwPoint + Vector3.up * shot.FlightHeight;
            Vector3 dir = to - from;
            float range = dir.magnitude;
            if (range < 0.0001f) dir = owner.Physics.Facing;

            HitData hit = BuildHit(p);
            float speed = p.throwSpeed > 0f ? p.throwSpeed : 10f;

            shot.Launch(owner.Combat, in hit, from, dir, speed, range, 0,
                        owner.Physics.WallMask, layer, in p.blastVfx, p.blastRadius,
                        detonateOnArrival: true,
                        burstAtCenter: p.throwBurst);
            shot.SetArc(p.arcHeight);

            owner.Physics.Face(dir);
        }

        /// <summary>대상의 발밑. 몸 컴포넌트가 없으면 트랜스폼 자리를 바닥으로 누른다.</summary>
        private static Vector3 GroundOf(Entity e)
        {
            if (e == null) return Vector3.zero;
            if (e.Physics != null) return e.Physics.GroundPosition;

            Vector3 p = e.transform.position;
            p.y = 0f;
            return p;
        }

        private Vector3 AimDirection()
        {
            if (target == null) return owner.Physics.Facing;

            Vector3 to = target.transform.position - transform.position;
            to.y = 0f;
            return to.sqrMagnitude > 0.0001f ? to : owner.Physics.Facing;
        }

        private void PlayClip(string stateName, float duration = 0f)
        {
            if (animator != null) animator.PlayState(stateName, duration);
        }

        private string Label(int index)
        {
            string label = patterns[index].label;
            return string.IsNullOrEmpty(label) ? index.ToString() : label;
        }

        // ── 구독 관리 ───────────────────────────────────
        // 전진 패턴에만 붙인다. 제자리 패턴에 붙이면 첫 타 적중이 자기 공격을 끊는다.

        private void Wire(in EnemyPattern p)
        {
            if (wired) return;
            wired = true;

            Attack box = Hitbox(p);
            if (box != null) box.OnHit += HandleHit;
            owner.Physics.OnTouching += HandleTouching;
        }

        private void Teardown()
        {
            EndShift();

            Attack box = current >= 0 && current < Count ? Hitbox(patterns[current]) : null;

            if (wired)
            {
                wired = false;

                if (box != null) box.OnHit -= HandleHit;
                if (owner != null && owner.Physics != null) owner.Physics.OnTouching -= HandleTouching;
            }

            if (box != null) box.End();
            hitboxOpen = false;

            // 달리기처럼 반복되는 발동 클립은 스스로 안 멈춘다. 안 끊으면 후딜 · 스턴 내내 제자리에서 달린다.
            if (animator != null && current >= 0 && current < Count)
                animator.StopLoop(patterns[current].activeClip);
        }

        /// <summary>
        /// 단계만 넘기고 정리는 <see cref="Tick"/> 끝에 맡긴다. 여기는 히트박스가 대상을 훑는 도중이라,
        /// 바로 끄면 맞은 목록이 비워져 같은 대상이 두 번 맞을 수 있다.
        /// </summary>
        private void HandleHit(Combat victim) => sequence.HitOrWall();

        /// <summary>
        /// 앞이 막히면 그 자리에서 멈춘다. 비스듬히 스친 것은 미끄러져 계속 나아가므로 끊지 않는다.
        /// </summary>
        private void HandleTouching(Collider other, Vector3 normal)
        {
            if (Phase != EnemySpecialPhase.Active) return;
            if (!ChargeRules.IsBlocked(sequence.LockedDirection, normal)) return;

            bool obstacle = other.GetComponentInParent<IWalkBlocker>() != null;
            if (!obstacle && (owner.Physics.WallMask.value & (1 << other.gameObject.layer)) == 0) return;

            // Tick은 자기가 넘긴 전이만 처리한다. 밖에서 끊었으니 정지 · 히트박스 정리를 직접 부른다.
            sequence.HitOrWall();
            HandleTransition(EnemySpecialPhase.Recovery);

            BattleLog.Log(LogCategory.State,
                $"{name} 돌진 막힘 — {other.name}{(obstacle ? " (장애물)" : "")}", this);

            // 경직이 아니라 디버프다(벽 스턴과 같다). 경직이면 다음 평타가 남은 시간을 덮어쓴다.
            if (obstacle) owner.Combat.ApplyDebuff(Debuff.Stun, obstacleStunSeconds);
        }

        // ── 차징 ────────────────────────────────────────
        //
        // 때려서 늦추는 경로는 걷어냈다. 차징은 시작하면 정해진 시간에 터진다 —
        // 맞을 때마다 밀리면 "언제 터지나"가 매 판 달라져서 회피 타이밍을 배울 수가 없었다.
        //
        // 끊는 수단은 가드브레이크 하나로 남는다. 그건 여기가 아니라 EnemyControl이
        // IsGuardBroken을 보고 Cancel을 부른다.

        private void OnDisable() => Cancel();
    }
}
