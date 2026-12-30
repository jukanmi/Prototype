// 적 두뇌 규약 — 브레인 인터페이스 · 특수 행동 인터페이스 · 특수 행동 시퀀스.
// 브레인 애셋(BossBrainAsset 등)은 .asset이 물어 각자 파일로 남는다.

using System;
using UnityEngine;

namespace Prototype
{
    // ══ IEnemyBrain ═══════════════════════════════════════════

    /// <summary>
    /// 브레인에 넘기는 수치. EnemyData에서 오거나, 없으면 EnemyControl의 인스펙터 폴백값.
    /// 브레인 애셋이 특정 EnemyData를 참조하면 여러 적이 공유할 수 없으므로 struct로 끊는다.
    /// </summary>
    [Serializable]
    public struct EnemyBrainParams
    {
        [Tooltip("이 거리 안이면 공격한다.")]
        public float attackRange;

        [Tooltip("타겟이 이보다 멀면 포기한다. 0이면 무제한.")]
        public float leashRange;

        [Tooltip("원거리 · 돌진 전용. 이보다 가까우면 물러난다. 0이면 물러나지 않는다.")]
        public float preferredMinRange;

        [Tooltip("물러날 때의 이동 배율(EnemyData.retreatSpeedScale).")]
        public float retreatSpeedScale;

        [Tooltip("특수 행동(돌진)이 닿는 최대 거리. 0이면 특수 행동을 쓰지 않는다.")]
        public float specialRange;

        [Tooltip("근접 전용. 공격권이 없을 때 타겟과 유지하는 거리. 0이면 패트롤하지 않는다.")]
        public float patrolRange;

        [Tooltip("켜면 0번 특수 행동이 평타 차례를 대신 쓴다(EnemyData.specialOnAttackTurn).")]
        public bool specialOnAttackTurn;

        [Tooltip("켜면 평타를 치지 않는다(EnemyData.noBasicAttack).")]
        public bool noBasicAttack;
    }

    /// <summary>브레인이 판단에 쓰는 입력. EnemyControl이 매 프레임 채운다.</summary>
    public struct EnemyBrainContext
    {
        /// <summary>특수 행동 인덱스의 상한. 비트마스크가 int라 여기서 막힌다.</summary>
        public const int MaxSpecials = 32;

        public Entity self;

        /// <summary>없으면 null. 브레인이 먼저 검사해야 한다.</summary>
        public Entity target;

        /// <summary>타겟까지의 벡터. XZ 평면이고 정규화 전.</summary>
        public Vector3 toTarget;

        /// <summary>toTarget.magnitude. 브레인이 다시 sqrt를 돌리지 않도록 미리 넣어 준다.</summary>
        public float distance;

        /// <summary>공격 쿨이 끝났는지. 쿨 관리는 EnemyControl이 한다.</summary>
        public bool attackReady;

        /// <summary>
        /// 0번 특수 행동의 쿨이 끝났는지. 평타 쿨과 따로 돈다.
        /// 특수가 하나뿐인 적(사냥개)을 위한 지름길이며,
        /// <see cref="specialReadyMask"/>의 0번 비트와 항상 같은 값이다.
        /// </summary>
        public bool specialReady;

        /// <summary>
        /// 특수 행동 인덱스별 쿨 완료 여부. 비트 i가 서 있으면 i번을 지금 쓸 수 있다.
        ///
        /// bool 배열이 아니라 비트마스크인 이유: 컨텍스트는 매 프레임 만들어지는 struct라
        /// 배열을 실으면 프레임마다 할당이 생기고, 브레인은 무상태여야 해서
        /// 자기 쪽에 캐시를 둘 수도 없다.
        /// </summary>
        public int specialReadyMask;

        /// <summary>
        /// 특수 공격 자리를 남이 다 쓰고 있는가(<see cref="EnemyAttackTokens"/>).
        /// 평타로 대신할 수 있는 적은 이걸 보고 기다리지 않고 평타를 친다.
        /// </summary>
        public bool specialSlotTaken;

        /// <summary>남은 체력 비율(0~1). 보스 페이즈 판정이 읽는다.</summary>
        public float healthRatio;

        public EnemyBrainParams p;
        public float dt;

        /// <summary>원거리 평타가 "같은 줄"로 치는 Z 오차. 투사체는 직선이라 줄이 어긋나면 허공을 쏜다.</summary>
        public const float AimZTolerance = 0.4f;

        /// <summary>평타가 투사체인 적인가.</summary>
        public bool IsRanged => self != null && self.BasicIsRanged;

        /// <summary>타겟과 Z가 겹치는가. 원거리가 쏠 수 있는 조건이다.</summary>
        public bool LinedUp => Mathf.Abs(toTarget.z) <= AimZTolerance;

        /// <summary>인덱스 하나의 쿨 완료 여부. 브레인이 비트 연산을 직접 쓰지 않게 감싼다.</summary>
        public bool IsSpecialReady(int index)
            => index >= 0 && index < MaxSpecials && (specialReadyMask & (1 << index)) != 0;
    }

    /// <summary>
    /// 브레인이 고른 행동의 종류.
    /// <see cref="Command"/>와 나눠 둔 이유: 특수 행동은 상태머신이 아는 명령이 아니라
    /// EnemyControl이 붙잡고 돌리는 <b>실행기</b>(<see cref="IEnemySpecialAction"/>)가 처리한다.
    /// </summary>
    public enum EnemyActionKind
    {
        None,
        Move,
        Attack,

        /// <summary>실행기가 가진 패턴 하나. 어느 패턴인지는 <see cref="EnemyIntent.specialIndex"/>가 정한다.</summary>
        Special,
    }

    /// <summary>브레인이 내는 결론. EnemyControl이 그대로 Control 프로퍼티로 옮긴다.</summary>
    public struct EnemyIntent
    {
        public EnemyActionKind kind;
        public Command command;
        public Vector3 moveDirection;

        /// <summary>실행기 안에서 몇 번 패턴인가. kind가 Special일 때만 의미가 있다.</summary>
        public int specialIndex;

        /// <summary>
        /// 이 패턴을 쓴 뒤 걸리는 쿨. 0 이하면 EnemyControl의 specialInterval로 떨어진다.
        ///
        /// 쿨 <b>길이</b>를 브레인이 정하고 쿨 <b>타이머</b>는 EnemyControl이 굴린다.
        /// 브레인은 무상태여야 해서 타이머를 못 들고, 실행기는 패턴을 언제 다시 쓸지에
        /// 관여하지 않는다(그건 판단이다).
        /// </summary>
        public float specialCooldown;

        public static EnemyIntent None => default;

        public static EnemyIntent Move(Vector3 dir)
            => new EnemyIntent { kind = EnemyActionKind.Move, command = Command.Move, moveDirection = dir };

        /// <summary>
        /// face는 AttackState.Enter가 Physics.Face에 쓴다.
        /// 비우면 Facing이 갱신되지 않아 마지막 이동 방향으로 헛휘두른다.
        /// </summary>
        public static EnemyIntent Attack(Vector3 face)
            => new EnemyIntent { kind = EnemyActionKind.Attack, command = Command.Attack, moveDirection = face };

        /// <summary>
        /// 특수 행동. command는 None으로 남긴다 — 평타 명령으로 새면 상태머신이 AttackState로 끌고 간다.
        /// </summary>
        public static EnemyIntent Special(int index, Vector3 dir, float cooldown = 0f)
            => new EnemyIntent
            {
                kind = EnemyActionKind.Special,
                command = Command.None,
                moveDirection = dir,
                specialIndex = index,
                specialCooldown = cooldown,
            };
    }

    /// <summary>
    /// 적 종류별 판단 로직. <b>무상태여야 한다</b> — 애셋 하나를 여러 적이 공유한다.
    /// 타이머·타겟이 필요하면 EnemyControl에 두고 컨텍스트로 받는다.
    /// </summary>
    public interface IEnemyBrain
    {
        EnemyIntent Decide(in EnemyBrainContext ctx);
    }

    // ══ ProwlRules ═══════════════════════════════════════════

    /// <summary>
    /// 돌진만 하는 적(사냥개)이 돌진 사이에 거리를 벌리고 어슬렁거리는 규칙.
    /// 순수 함수라 테스트가 직접 부른다. 움직이는 일은 <see cref="EnemyControl"/>이 한다.
    /// </summary>
    public static class ProwlRules
    {
        /// <summary>어슬렁거리는 거리의 폭. 물러날 거리(preferredMinRange)부터 이만큼까지다.</summary>
        public const float Band = 1f;

        /// <summary>대상의 줄에서 위아래로 벗어나는 폭.</summary>
        public const float ZSpread = 1.1f;

        /// <summary>
        /// 지금 어슬렁거릴 때인가. 돌진 쿨이 끝났고 자리도 비었으면 아니다 — 거리와 상관없이 돌진한다.
        /// 쫓아온 플레이어나 벽 때문에 거리를 못 벌려도 공격이 막히지 않는다.
        /// </summary>
        public static bool ShouldProwl(in EnemyBrainContext ctx)
        {
            if (!ctx.p.noBasicAttack || ctx.p.preferredMinRange <= 0f || ctx.target == null) return false;
            if (ctx.distance > ctx.p.specialRange) return false;   // 너무 멀면 평소대로 쫓아간다

            return !ctx.specialReady || ctx.specialSlotTaken;
        }

        /// <summary>
        /// 걸어갈 자리. 폭의 한가운데를 노린다 — 경계를 노리면 물러나기와 어슬렁거리기가 매 프레임 바뀐다.
        /// </summary>
        /// <param name="zSide">위(+1) 아래(-1) 중 어느 쪽인가.</param>
        /// <param name="wallBehind">등 뒤가 벽인가. 그러면 좌우는 포기하고 위아래로만 움직인다.</param>
        public static Vector3 Goal(Vector3 self, Vector3 target, float minRange, float zSide, bool wallBehind)
        {
            float x = wallBehind ? self.x : target.x + SideOf(self, target) * (minRange + Band * 0.5f);
            return new Vector3(x, self.y, target.z + zSide * ZSpread);
        }

        /// <summary>대상의 오른쪽(+1)에 있는가 왼쪽(-1)에 있는가.</summary>
        public static float SideOf(Vector3 self, Vector3 target) => self.x >= target.x ? 1f : -1f;
    }

    // ══ IEnemySpecialAction ═══════════════════════════════════════════

    /// <summary>
    /// 평타가 아닌 행동의 <b>실행기</b>. 예고 · 이동 · 히트박스처럼 인스턴스가 있어야 되는 일을 맡는다.
    /// 판단(언제 쓸지)은 <see cref="IEnemyBrain"/>이, 타이머는 <see cref="EnemyControl"/>이 갖는다.
    ///
    /// <b>Entity 하나에 구현체는 하나만 붙인다.</b> 패턴이 여럿이면 컴포넌트를 늘리지 말고
    /// 한 구현체가 <see cref="Count"/>개의 패턴을 들게 한다 — 여러 컴포넌트에 인덱스를 나눠 주면
    /// 인스펙터의 컴포넌트 순서가 곧 패턴 번호가 되어, 순서를 바꾸는 것만으로 보스가 다른 기술을 쓴다.
    /// </summary>
    public interface IEnemySpecialAction
    {
        /// <summary>가진 패턴 수. EnemyControl이 쿨 타이머 배열의 크기를 여기에 맞춘다.</summary>
        int Count { get; }

        bool IsRunning { get; }

        /// <summary>
        /// 시작 시도. 거절하면(false) 쿨이 소모되지 않는다 —
        /// 1회성 패턴은 두 번째 요청을 여기서 막으면 브레인이 자연히 다음 패턴을 고른다.
        /// </summary>
        bool TryStart(int index, Entity target);

        /// <summary>EnemyControl이 실행 중에만 부른다.</summary>
        void Tick(float dt);

        /// <summary>피격 · 사망 · AI 정지. 어느 단계든 흔적 없이 되돌린다.</summary>
        void Cancel();

        /// <summary>
        /// 지금 바닥에 그려 줄 범위가 있는지. <b>차징 · 예고 중에만</b> true다 —
        /// 발동에 들어가면 이미 판정이 나가고 있어, 표시가 정보가 아니라 잔상이 된다.
        /// </summary>
        bool TryGetRange(out AttackRangePreview range);
    }

    // ══ EnemySpecialSequence ═══════════════════════════════════════════

    /// <summary>특수 행동의 진행 단계.</summary>
    public enum EnemySpecialPhase
    {
        Idle,
        /// <summary>
        /// 차징. 제자리에서 힘을 모은다 — 머리 위 게이지가 그 양을 보여 준다.
        /// 예고와 달리 <b>길고, 밀 수 있다</b>(<see cref="EnemySpecialSequence.Delay"/>).
        /// 차징 길이가 0인 패턴은 이 단계를 아예 건너뛴다.
        /// </summary>
        Charge,
        /// <summary>예고. 제자리에 선다 — 플레이어가 피할 창. 방향은 실행기가 정한다(<see cref="EnemySpecialSequence.Tick"/>).</summary>
        Telegraph,
        /// <summary>발동. 예고가 끝난 순간의 방향으로 판정이 나간다.</summary>
        Active,
        /// <summary>후딜. 반격당하는 구간.</summary>
        Recovery,
    }

    /// <summary>돌진이 막혔는지의 판단.</summary>
    public static class ChargeRules
    {
        /// <summary>진행 방향이 면에 이만큼 정면이면 막힌 것이다(0.5 = 면과 30도). 그보다 얕으면 미끄러진다.</summary>
        public const float BlockedDot = 0.5f;

        /// <param name="normal">면에서 몸 쪽으로 나오는 수평 단위벡터.</param>
        public static bool IsBlocked(Vector3 direction, Vector3 normal)
            => Vector3.Dot(direction, -normal) >= BlockedDot;
    }

    /// <summary>
    /// 특수 행동의 <b>시간 축</b>만 담당하는 순수 객체. MonoBehaviour도 물리도 모른다.
    /// 실행(회전·이동·히트박스)은 <see cref="IEnemySpecialAction"/> 구현체가 이 단계를 보고 한다.
    ///
    /// 돌진 · 내려찍기 · 연타가 전부 같은 3단(예고→발동→후딜) 골격이라 한 벌만 둔다.
    /// 길이는 <see cref="Begin(float,float,float)"/>로 시작할 때마다 갈아끼울 수 있어
    /// 패턴마다 다른 타이밍을 쓰면서도 타이머 구현이 늘지 않는다.
    /// </summary>
    public class EnemySpecialSequence
    {
        private float chargeDuration;
        private float telegraphDuration;
        private float activeDuration;
        private float recoveryDuration;

        private float timer;

        /// <summary>길이를 시작할 때마다 넘길 경우.</summary>
        public EnemySpecialSequence() { }

        public EnemySpecialSequence(float telegraph, float active, float recovery)
        {
            SetDurations(0f, telegraph, active, recovery);
        }

        public EnemySpecialPhase Phase { get; private set; } = EnemySpecialPhase.Idle;

        /// <summary>Active 진입 순간에 한 번만 고정되는 진행 방향. 정규화되어 있다.</summary>
        public Vector3 LockedDirection { get; private set; }

        /// <summary>현재 단계에서 흐른 시간. 연출 보간과 다단히트 간격에 쓴다.</summary>
        public float PhaseTime => timer;

        /// <summary>
        /// 예고 표시(!)를 켤 구간인가. 특수 행동은 예고 단계가 곧 예고다.
        ///
        /// <b>차징 단계는 켜지 않는다.</b> "!"는 "지금 피해라"라는 뜻으로 고정해 둬야
        /// <see cref="CombatStateRules.TelegraphLead"/>에 맞춘 패링 타이밍을 익힐 수 있다.
        /// 차징을 알리는 건 머리 위 게이지다.
        /// </summary>
        public bool ShouldShowTelegraph => Phase == EnemySpecialPhase.Telegraph;

        /// <summary>
        /// 차징 진행도 0~1. 차징 중이 아니면 0이다 —
        /// 게이지가 이 값을 보고 그릴지 말지를 정하므로 예고로 넘어간 뒤엔 사라져야 한다.
        /// </summary>
        public float ChargeProgress => Phase == EnemySpecialPhase.Charge && chargeDuration > 0f
            ? Mathf.Clamp01(timer / chargeDuration)
            : 0f;

        public float ChargeDuration => chargeDuration;
        public float TelegraphDuration => telegraphDuration;
        public float ActiveDuration => activeDuration;
        public float RecoveryDuration => recoveryDuration;

        public bool IsRunning => Phase != EnemySpecialPhase.Idle;

        /// <summary>현재 단계의 진행도 0~1. 길이가 0인 단계는 항상 1이다.</summary>
        public float PhaseProgress
        {
            get
            {
                float len = CurrentDuration();
                return len <= 0f ? 1f : Mathf.Clamp01(timer / len);
            }
        }

        /// <summary>
        /// 차징 길이가 0이면 예고부터 시작한다 — 차징을 안 쓰는 패턴은
        /// 이 클래스가 생기기 전과 똑같은 경로를 탄다.
        /// </summary>
        public void Begin()
        {
            Phase = chargeDuration > 0f ? EnemySpecialPhase.Charge : EnemySpecialPhase.Telegraph;
            timer = 0f;
            LockedDirection = Vector3.zero;
        }

        /// <summary>이번에 쓸 길이를 실어 시작한다. 패턴마다 타이밍이 다를 때.</summary>
        public void Begin(float telegraph, float active, float recovery)
        {
            Begin(0f, telegraph, active, recovery);
        }

        /// <summary>차징까지 실어 시작한다.</summary>
        public void Begin(float charge, float telegraph, float active, float recovery)
        {
            SetDurations(charge, telegraph, active, recovery);
            Begin();
        }

        /// <summary>
        /// liveDirection은 예고가 끝나는 순간 한 번 읽어 <see cref="LockedDirection"/>으로 굳힌다 —
        /// 발동에 들어가면 무시한다. 유도되는 돌진은 피할 방법이 없어진다.
        /// <see cref="EnemyPatternAction"/>은 시작할 때 정한 방향을 줄곧 넘기므로 차징 · 예고 중에도 유도가 없다.
        /// </summary>
        public void Tick(float dt, Vector3 liveDirection)
        {
            if (Phase == EnemySpecialPhase.Idle) return;

            timer += dt;

            switch (Phase)
            {
                case EnemySpecialPhase.Charge:
                    if (timer >= chargeDuration) Enter(EnemySpecialPhase.Telegraph);
                    return;

                case EnemySpecialPhase.Telegraph:
                    if (timer < telegraphDuration) return;

                    LockedDirection = GroundRules.FlatDirection(liveDirection);
                    Enter(EnemySpecialPhase.Active);
                    return;

                case EnemySpecialPhase.Active:
                    if (timer >= activeDuration) Enter(EnemySpecialPhase.Recovery);
                    return;

                case EnemySpecialPhase.Recovery:
                    if (timer >= recoveryDuration) Enter(EnemySpecialPhase.Idle);
                    return;
            }
        }

        /// <summary>
        /// 몸통이 무언가에 닿았다. 발동 중일 때만 후딜로 끊는다.
        /// 제자리 패턴은 이걸 구독하지 않는다 — 첫 타 적중이 자기 공격을 끊어 버린다.
        /// </summary>
        public void HitOrWall()
        {
            if (Phase != EnemySpecialPhase.Active) return;
            Enter(EnemySpecialPhase.Recovery);
        }

        /// <summary>피격·사망·AI 정지. 어느 단계든 즉시 끝낸다.</summary>
        public void Cancel()
        {
            Enter(EnemySpecialPhase.Idle);
        }

        private void SetDurations(float charge, float telegraph, float active, float recovery)
        {
            chargeDuration = Mathf.Max(0f, charge);
            telegraphDuration = Mathf.Max(0f, telegraph);
            activeDuration = Mathf.Max(0f, active);
            recoveryDuration = Mathf.Max(0f, recovery);
        }

        private float CurrentDuration()
        {
            switch (Phase)
            {
                case EnemySpecialPhase.Charge: return chargeDuration;
                case EnemySpecialPhase.Telegraph: return telegraphDuration;
                case EnemySpecialPhase.Active: return activeDuration;
                case EnemySpecialPhase.Recovery: return recoveryDuration;
                default: return 0f;
            }
        }

        private void Enter(EnemySpecialPhase next)
        {
            Phase = next;
            timer = 0f;
        }
    }
}
