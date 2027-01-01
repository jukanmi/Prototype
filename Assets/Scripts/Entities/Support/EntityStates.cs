// 엔티티 상태 구현. 규약(IState)과 기계(StateMachine)는 StateMachine/Support/StateMachine.cs.
// 전술 층(BulletTimeController의 페이즈)과는 다른 층이다. 인터페이스를 공유하지 않는다.
//
// 누가 어느 상태에서 몸을 빼내는가 — 상태가 스스로 나가지 않는 것들은 주인이 따로 있다.
//
//   상태                      들어오는 길                       나가는 길
//   Idle · Move · Jump        명령(HandleCommonCommands)         스스로
//   Attack · AerialAttack     명령                               스스로(끝 · 착지)
//   Hit · AerialHit           Entity.FollowCombatState           Entity.FollowCombatState (Neutral → Idle)
//   Down · Getup              Entity.FollowCombatState           Entity.FollowCombatState (Neutral → Idle)
//   Stun · Frozen · AirBound  Combat.SyncDebuffState [중단불가]   Combat.SyncDebuffState → Entity.ForceIdle
//   Skill · ChargeSkill       Entity.BeginSkill [중단불가]        Entity.EndSkill (ComboExecutor · Ally)
//   Dead                      Entity.ForceDead [중단불가]         없음
//
// 슈퍼아머를 관통하는 ForceChangeState는 Entity의 ForceDead · BeginSkill · EndSkill · ForceIdle만 부른다.

using System;
using UnityEngine;

namespace Prototype
{
    // ══ EntityStates ═══════════════════════════════════════════

    /// <summary>Entity가 소유하는 상태의 공통 뼈대.</summary>
    public abstract class EntityState : IState
    {
        protected readonly Entity Entity;
        protected Physics Physics => Entity.Physics;
        protected Combat Combat => Entity.Combat;

        protected EntityState(Entity entity)
        {
            Entity = entity;
        }

        public virtual bool CanBeInterrupted => true;

        public virtual void Enter() { }
        public virtual void Tick(float dt) { }
        public virtual void Exit() { }

        /// <summary>이동 · 점프 · 대쉬 · 평타 · 스킬 명령을 공통 처리한다.</summary>
        protected bool HandleCommonCommands()
        {
            switch (Entity.Command)
            {
                case Command.Attack:
                    Entity.Consume();
                    bool aerial = Physics.PhysicsState == PhysicsState.Aerial;
                    // MoveState.Exit이 IsRunning을 지우기 전에 읽는다.
                    Entity.RunAttack = Entity.IsRunning && !aerial;
                    Entity.StateMachine.TryChangeState(aerial ? Entity.AerialAttackState : (IState)Entity.AttackState);
                    return true;

                case Command.Jump:
                    Entity.Consume();
                    if (!Entity.CanJump) return false;
                    Entity.ClearMoveBuffers();
                    Entity.StateMachine.TryChangeState(Entity.JumpState);
                    return true;

                case Command.Dash:
                    Entity.Consume();
                    float dashSpeed = Entity.Stats.GetValue(StatType.DashSpeed, 18f);
                    Physics.Dash(Entity.MoveDirection, dashSpeed);
                    // Physics.Dash에 두지 않는다. 평타 전진과 적 돌진이 매 프레임 불러 콘솔이 넘친다.
                    BattleLog.Log(LogCategory.Physics, $"{Entity.name} 대쉬 dir={Physics.Facing} speed={dashSpeed:0.#}", Entity);
                    BattleVfxSink.Current?.Dash(Entity);
                    if (Entity.Faction == Faction.Ally) Sfx.Play(SfxId.Dash);
                    // 패링은 유저가 직접 민 대시에만 열린다. AI 대시까지 무적을 주면 난이도가 통째로 흔들린다.
                    // 쿨도 여기서 돈다 — 명령을 낼 때 태우면 몸이 못 받은 프레임에 쿨만 날아간다.
                    if (Entity.IsPiloted)
                    {
                        Entity.StartDashCooldown();
                        Entity.ClearMoveBuffers();
                        Combat.BeginParryWindow();
                    }
                    return true;

                case Command.Move:
                    if (Entity.StateMachine.CurState != Entity.MoveState)
                    {
                        Entity.StateMachine.TryChangeState(Entity.MoveState);
                        return true;
                    }
                    return false;

                default:
                    return false;
            }
        }
    }

    /// <summary>기본. 아무것도 하지 않고 명령을 기다린다.</summary>
    public class IdleState : EntityState
    {
        public IdleState(Entity entity) : base(entity) { }

        public override void Enter()
        {
            Physics.Move(Vector3.zero, 0f);
        }

        public override void Tick(float dt)
        {
            HandleCommonCommands();
        }
    }

    /// <summary>이동. XZ축 가/감속.</summary>
    public class MoveState : EntityState
    {
        public MoveState(Entity entity) : base(entity) { }

        public override void Tick(float dt)
        {
            if (HandleCommonCommands()) return;

            Vector3 dir = Entity.MoveDirection;
            if (dir.sqrMagnitude <= 0.0001f)
            {
                Physics.Move(Vector3.zero, 0f);
                Entity.StateMachine.TryChangeState(Entity.IdleState);
                return;
            }

            float speed = Entity.Stats.GetValue(StatType.MoveSpeed, 6f) * Entity.MoveSpeedScale * Entity.WalkSpeedScale;
            Entity.IsRunning = Entity.WantsRun;
            if (Entity.IsRunning) speed *= RunMultiplier;
            Physics.Move(dir, speed);
        }

        /// <summary>달리기 속도 배율. 튜닝 필요하면 StatType으로 올린다.</summary>
        public const float RunMultiplier = 1.6f;

        public override void Exit()
        {
            Entity.IsRunning = false;
            Physics.Move(Vector3.zero, 0f);
        }
    }

    /// <summary>점프. 목표 높이 · 도달 시간으로 중력을 역산한다. 달리다 뛰면 달리기 속도가 공중까지 이어진다.</summary>
    public class JumpState : EntityState
    {
        /// <summary>그냥 뛰었을 때의 공중 이동 속도. 걷기 대비.</summary>
        private const float AirMultiplier = 0.7f;

        private bool running;

        public JumpState(Entity entity) : base(entity) { }

        /// <summary>지금 공중에서 움직이는 속도.</summary>
        public float AirSpeed
            => Entity.Stats.GetValue(StatType.MoveSpeed, 6f) * (running ? MoveState.RunMultiplier : AirMultiplier);

        public override void Enter()
        {
            // IsRunning이 아니라 WantsRun을 본다 — IsRunning은 MoveState.Exit이 이미 지웠고,
            // 착지하자마자 다시 뛰는 점프(선입력)는 MoveState를 거치지 않는다.
            running = Entity.WantsRun;
            Steer();

            Physics.Jump(
                Entity.Stats.GetValue(StatType.JumpHeight, 2.5f),
                Entity.Stats.GetValue(StatType.JumpTime, 0.35f));
        }

        public override void Tick(float dt)
        {
            // 방향을 놓거나 반대로 틀면 달리기가 끝난다. 공중에서 다시 붙지는 않는다.
            if (running && !Entity.WantsRun)
            {
                running = false;
                // 키를 놓아도 마지막 속도로 미끄러지므로, 달리기 속도가 착지까지 남지 않게 한 번 낮춰 준다.
                Physics.Move(Physics.Facing, AirSpeed);
            }
            Steer();

            if (Entity.Command == Command.Attack)
            {
                Entity.Consume();
                Entity.StateMachine.TryChangeState(Entity.AerialAttackState);
                return;
            }

            if (Physics.PhysicsState == PhysicsState.Ground)
                Entity.StateMachine.TryChangeState(Entity.IdleState);
        }

        /// <summary>공중에서도 이동은 허용한다.</summary>
        private void Steer()
        {
            if (Entity.MoveDirection.sqrMagnitude > 0.0001f)
                Physics.Move(Entity.MoveDirection, AirSpeed);
        }
    }

    /// <summary>
    /// 평타 한 벌의 공통 루프 — 단계(<see cref="BasicAttackStage"/>)마다 선딜 → 히트박스 → 후딜,
    /// 선입력이 있으면 다음 단계로 넘어간다. 지상(<see cref="AttackState"/>)과 공중(<see cref="AerialAttackState"/>)은
    /// 이 루프를 같이 쓰고 <b>차이만</b> 훅으로 적는다.
    ///
    /// 상태를 새로 만들지 않고 안에서 인덱스를 올리는 이유는 두 가지다 —
    /// <see cref="StateMachine.TryChangeState"/>가 같은 상태로의 재진입을 거부하고,
    /// <see cref="Exit"/>이 히트박스를 닫아 버리기 때문이다.
    ///
    /// 클래스를 둘로 남기는 이유: 애니메이터가 <b>클래스 이름</b>을 상태 키로 쓰고
    /// (<see cref="EntityAnimator"/>), 공중 평타 여부를 인스턴스로 비교한다.
    /// </summary>
    public abstract class BasicAttackState : EntityState
    {
        private float timer;
        private int stage;

        /// <summary>이번 타의 전진 속도. 단계가 시작될 때 한 번 정한다(<see cref="AdvanceFor"/>).</summary>
        private float stageAdvance;

        protected BasicAttackState(Entity entity) : base(entity) { }

        /// <summary>이 타에서 판정이 닫힐 때까지 앞으로 밀 속도. 기본은 안 민다 — 지상 평타가 정한다.</summary>
        protected virtual float AdvanceFor(int stage) => 0f;

        /// <summary>지금 몇 타째인가(0-base). 애니메이터가 클립을 고를 때 읽는다.</summary>
        public int Stage => stage;

        /// <summary>공중 평타처럼 설정된 선딜을 생략하고 단계 시작 순간에 치는지.</summary>
        protected abstract bool FiresOnStageStart { get; }

        /// <summary>선딜 동안 예고(!)를 켜는지.</summary>
        protected virtual bool Telegraphs => false;

        /// <summary>로그에 찍을 이름.</summary>
        protected abstract string Label { get; }

        /// <summary>true를 돌려주면 몇 타째든 그 자리에서 Idle로 끝낸다.</summary>
        protected virtual bool ShouldEnd() => false;

        /// <summary>단계가 시작될 때마다(1타 포함). 재조준 같은 몸 처리를 여기 둔다.</summary>
        protected virtual void OnStageStart() { }

        public override void Enter()
        {
            timer = 0f;
            stage = 0;
            BasicAttackTiming t = Entity.GetBasicStageTiming(stage);
            Entity.SetActiveAttackStage(stage, t.total);

            OnStageStart();
            stageAdvance = AdvanceFor(0);
            TrackStage(in t);

            // 이 상태로 들어온 그 입력을 버린다. 안 버리면 같은 한 번의 입력이
            // 여기 들어오게 만들고 곧바로 2타 예약까지 해서, 한 번 눌렀는데 두 대가 나간다.
            Entity.ClearAttackBuffer();

            if (ShouldFireAtStageStart(in t)) Fire();
        }

        public override void Tick(float dt)
        {
            if (ShouldEnd())
            {
                Entity.StateMachine.TryChangeState(Entity.IdleState);
                return;
            }

            BasicAttackTiming t = Entity.GetBasicStageTiming(stage);

            // 빠르기는 시간을 빨리 · 늦게 흘리는 것이다. 표의 숫자(선딜 · 캔슬 시점)는 그대로라 규칙이 안 바뀐다.
            float pace = PaceAt(timer, in t);
            Entity.ActionPace = pace;

            float prev = timer;
            timer += dt * pace;

            bool windupCrossed = prev < t.windup && timer >= t.windup;

            // 선딜 동안 번쩍인다. 히트박스가 켜지는 순간 꺼진다 —
            // 그 뒤는 피할 수 없는 구간이라 신호를 주면 거짓말이 된다.
            if (Telegraphs) Entity.SetTelegraph(timer < t.windup);

            if (windupCrossed && !ShouldFireAtStageStart(in t)) Fire();

            // 미는 타(달리기 공격 · 방향키를 쥔 연타)는 판정이 닫힐 때까지 앞으로 나간다. Dash는 속도를 매 프레임 덮어쓰므로 계속 밀어 준다.
            float advance = stageAdvance;
            if (advance > 0f)
            {
                if (timer < t.activeEnd) Physics.Dash(Physics.Facing, advance * pace);   // 짧아진 만큼 빨리 밀어 거리를 지킨다
                else if (prev < t.activeEnd) Physics.Move(Vector3.zero, 0f);
            }

            bool activeEnded = prev < t.activeEnd && timer >= t.activeEnd;
            if (activeEnded) CombatDebugSink.Current?.RecoverAction(this);

            // 원거리 평타는 한 발 쏘고 끝. 켜고 끌 히트박스가 없고 연타 대상도 아니다 —
            // 쏘는 손맛은 캔슬이 아니라 사거리에서 온다.
            if (Entity.BasicIsRanged)
            {
                if (timer >= t.total)
                    Entity.StateMachine.TryChangeState(Entity.IdleState);
                return;
            }

            if (activeEnded)
                Entity.BasicAttack?.End();

            // 판정은 전부 순수 규칙에 맡긴다 — 우선순위를 여기 흩어 두면
            // "마지막 프레임에 Finish가 Advance를 이겨 콤보가 한 타에서 멈추는" 실수를 눈으로 잡아야 한다.
            // 들여다보기만 한다. 매 틱 소비하면 캔슬 시점 전에 누른 입력이 그 자리에서 증발한다 —
            // 실제로 쓰는 순간에만 비운다.
            switch (BasicComboRules.Decide(timer, in t, stage, Entity.BasicComboStageCount, Entity.HasAttackBuffer))
            {
                case BasicComboStep.Advance:
                    Entity.ClearAttackBuffer();
                    GoToStage(stage + 1);
                    break;

                case BasicComboStep.Finish:
                    Entity.StateMachine.TryChangeState(Entity.IdleState);
                    break;
            }
        }

        /// <summary>지금 시각의 빠르기. 전조 감속은 선딜에만 걸린다.</summary>
        private float PaceAt(float time, in BasicAttackTiming t)
        {
            bool windingUp = !FiresOnStageStart && time < t.windup;
            return Entity.AttackSpeedScale * (windingUp ? Entity.WindupSpeedScale : 1f);
        }

        /// <summary>
        /// 다음 타로 넘어간다. 상태를 벗어나지 않으므로 히트박스를 손으로 닫아야 한다 —
        /// Attack이 Begin/End 양쪽에서 alreadyHit을 비우므로 같은 적이 1·2·3타를 전부 맞는다.
        /// </summary>
        private void GoToStage(int next)
        {
            Entity.BasicAttack?.End();
            CombatDebugSink.Current?.EndAction(this);

            stage = next;
            timer = 0f;

            BasicAttackTiming t = Entity.GetBasicStageTiming(stage);
            Entity.SetActiveAttackStage(stage, t.total);

            OnStageStart();
            stageAdvance = AdvanceFor(stage);
            TrackStage(in t);
            Entity.Animator?.PlayBasicAttackStage(stage, t.total);

            if (ShouldFireAtStageStart(in t)) Fire();

            BattleLog.Log(LogCategory.Combat,
                $"{Entity.name} {Label} {stage + 1}/{Entity.BasicComboStageCount}타", Entity);
        }

        // 단계가 비어 있으면 타이밍이 전부 0이므로 판정 구간이 있는 경우에만 즉시 친다.
        private bool ShouldFireAtStageStart(in BasicAttackTiming t)
            => FiresOnStageStart || (t.windup == 0f && t.activeEnd > 0f);

        private void TrackStage(in BasicAttackTiming timing)
        {
            CombatDebugSink.Current?.BeginAction(this, Entity, Label, FiresOnStageStart ? 0f : timing.windup,
                                                 timing.total - timing.activeEnd, stage);
        }

        /// <summary>이 단계의 타격을 낸다 — 원거리는 투사체, 근접은 히트박스를 연다.</summary>
        private void Fire()
        {
            CombatDebugSink.Current?.ActivateAction(this);
            if (Entity.Faction == Faction.Ally) Sfx.Play(SfxId.Swing);

            if (Entity.BasicIsRanged) Entity.FireBasicProjectile();
            else Entity.BasicAttack?.Begin(Entity.BuildBasicHit(stage), default, Entity.GetBasicStageHitbox(stage));
        }

        public override void Exit()
        {
            // 선딜 도중 경직으로 끊기면 예고가 켜진 채로 굳는다.
            if (Telegraphs) Entity.SetTelegraph(false);
            Entity.BasicAttack?.End();
            CombatDebugSink.Current?.EndAction(this);
            Entity.RunAttack = false;
            Entity.ActionPace = 1f;

            // 상태를 벗어나면 콤보는 끊긴다. 별도의 콤보 타임아웃이 필요 없는 이유가 이것이다 —
            // 피격 · 이동 · 대시로 빠지면 다음 Enter가 1타부터 다시 시작한다.
            stage = 0;
        }
    }

    /// <summary>
    /// 지상 평타. 선딜이 끝나는 순간에 친다. 선딜 동안 예고(!)를 켜고,
    /// 타마다 다시 조준할 수 있다 — 벨트스크롤에서 1타 뒤에 옆 적으로 못 돌면 콤보가 보상이 아니라 벌이 된다.
    /// </summary>
    public class AttackState : BasicAttackState
    {
        public AttackState(Entity entity) : base(entity) { }

        protected override bool FiresOnStageStart => false;
        protected override bool Telegraphs => true;
        protected override string Label => "평타";

        /// <summary>
        /// 대시는 평타를 캔슬한다.
        /// Idle로 빠져(Exit이 히트박스 · 예고를 닫는다) 그 자리에서 공통 대시를 낸다.
        /// </summary>
        public override void Tick(float dt)
        {
            if (Entity.Command == Command.Dash && Entity.StateMachine.TryChangeState(Entity.IdleState))
            {
                HandleCommonCommands();
                return;
            }

            base.Tick(dt);
        }

        protected override void OnStageStart()
        {
            Physics.Move(Vector3.zero, 0f);
            if (Entity.MoveDirection.sqrMagnitude > 0.0001f)
                Physics.Face(Entity.MoveDirection);
        }

        /// <summary>
        /// 달리기 공격은 늘 민다. 연타 칸은 <b>방향키를 쥐고 있을 때만</b> 그 방향으로 민다 —
        /// 방향은 <see cref="OnStageStart"/>가 이미 돌려 세웠다. 놓고 치면 제자리에서 끝낸다. 얼마나 미는지는 표가 정한다.
        /// </summary>
        protected override float AdvanceFor(int stage)
        {
            bool running = stage == 0 && Entity.RunAdvanceSpeed > 0f;
            bool steering = Entity.MoveDirection.sqrMagnitude > 0.0001f;
            return running || steering ? Entity.GetBasicStageAdvance(stage) : 0f;
        }
    }

    /// <summary>
    /// 공중 평타. <b>지상 평타와 같은 단계 표를 쓴다</b> — 공중에서도 연타가 된다.
    ///
    /// 다른 점은 셋이다:
    /// <list type="bullet">
    /// <item>선딜 없이 단계 시작에 친다 — 체공 시간이 짧아 선딜을 기다리면 착지가 먼저 온다.</item>
    /// <item>착지하면 몇 타째든 그 자리에서 끝난다.</item>
    /// <item>재조준하지 않는다 — 공중에서는 관성이 이동을 이미 쥐고 있다.</item>
    /// </list>
    /// </summary>
    public class AerialAttackState : BasicAttackState
    {
        public AerialAttackState(Entity entity) : base(entity) { }

        protected override bool FiresOnStageStart => true;
        protected override string Label => "공중 평타";

        protected override bool ShouldEnd() => Physics.PhysicsState == PhysicsState.Ground;
    }

    /// <summary>
    /// 약경직. Combat이 경직 타이머를 관리하므로 여기서는 입력만 막는다.
    /// 나가는 것도 스스로 하지 않는다 — 경직이 풀려 CombatState가 Neutral이 되면 Entity가 Idle로 옮긴다.
    /// </summary>
    public class HitState : EntityState
    {
        public HitState(Entity entity) : base(entity) { }

        public override void Enter()
        {
            Physics.Move(Vector3.zero, 0f);
        }
    }

    /// <summary>
    /// 행동 불능(스턴). <b>시간은 <see cref="StatusEffects"/>가 재고 여기는 몸만 붙잡는다</b> —
    /// 타이머를 상태에도 두면 화면과 게이지가 서로 다른 숫자를 부른다.
    ///
    /// 게이팅이 이 클래스의 존재 이유다. <see cref="CanBeInterrupted"/>가 false면
    /// <see cref="Entity.IsBusy"/>가 true가 되어 입력(PlayerPilot) · AI(EnemyControl)가
    /// <b>이미 있는 게이트</b>로 전부 막힌다. 그리고
    /// 여기가 <c>HandleCommonCommands</c>를 부르지 않으므로 이동 · 점프 · 대시 · 평타도 같이 죽는다.
    ///
    /// 들어오고 나가는 판정은 <see cref="Combat"/>의 정합 루프 한 곳에만 있다.
    /// 여기서도 재면 규칙이 두 벌이 된다.
    /// </summary>
    public class StunState : EntityState
    {
        public StunState(Entity entity) : base(entity) { }

        public override bool CanBeInterrupted => false;

        public override void Enter()
        {
            // Move(zero)지 ResetInertia가 아니다. 관성을 지우면 넉백까지 먹어
            // 굳은 적을 벽으로 밀어붙이는 그림이 사라진다(HitState.Enter와 같은 처리).
            Physics.Move(Vector3.zero, 0f);
        }

        public override void Tick(float dt) { }
    }

    /// <summary>
    /// 빙결. <see cref="StunState"/>와 규칙이 같고 지속시간 · 연출만 다르다.
    ///
    /// 코드가 같은데도 클래스를 나눈 이유: 둘은 같은 것의 두 이름이 아니라 서로 다른 저작 단위다.
    /// "빙결 대상은 다음 타격에 추가 피해" 같은 게 붙을 자리를 미리 갈라 둔 것이고,
    /// 그때 <see cref="StunState"/>를 건드리지 않아야 한다.
    /// </summary>
    public class FrozenState : EntityState
    {
        public FrozenState(Entity entity) : base(entity) { }

        public override bool CanBeInterrupted => false;

        public override void Enter()
        {
            Physics.Move(Vector3.zero, 0f);
        }

        public override void Tick(float dt) { }
    }

    /// <summary>
    /// 공중 바인드. 빙결과 같은 붙잡기다 — 몸을 붙잡는 일만 한다.
    ///
    /// <b>물리 정지(<see cref="Physics.Suspended"/>)는 여기서 켜지 않는다.</b> 바인드는 띄워 둔 적에게
    /// 거는 게 본래 용도인데, 이 상태 진입은 피격 경직이 끝나길 기다리고 공중 경직은 착지로만 끝난다.
    /// 여기에 묶으면 떨어진 뒤에야 붙잡는다. 스위치는 <c>Combat.SyncDebuffState</c>가 시간(Statuses)을 보고
    /// 직접 켜고 끈다 — 소유자가 하나여야 어긋나지 않는다.
    /// </summary>
    public class AirBoundState : EntityState
    {
        public AirBoundState(Entity entity) : base(entity) { }

        public override bool CanBeInterrupted => false;

        public override void Enter()
        {
            Physics.Move(Vector3.zero, 0f);
        }

        public override void Tick(float dt) { }
    }

    /// <summary>
    /// 공중 피격 · 넉백 · 벽 바운드. 착지 판정은 Physics가 알린다.
    /// <see cref="HitState"/>와 같이 나가는 건 Entity 몫이다.
    /// </summary>
    public class AerialHitState : EntityState
    {
        public AerialHitState(Entity entity) : base(entity) { }

        public override void Enter()
        {
            Physics.Move(Vector3.zero, 0f);
        }
    }

    /// <summary>눕기. 무적이지만 바닥쓸기(OTG)에는 맞는다.</summary>
    public class DownState : EntityState
    {
        public DownState(Entity entity) : base(entity) { }

        public override void Enter()
        {
            Physics.ResetInertia();
        }
    }

    /// <summary>기상. 완전 무적 구간. Exit 시 공중 콤보 카운트가 리셋된다(결정 로그 ⑦).</summary>
    public class GetupState : EntityState
    {
        public GetupState(Entity entity) : base(entity) { }

        public override void Enter()
        {
            Physics.ResetInertia();
        }
    }

    /// <summary>
    /// 사망. ForceChangeState로만 진입하며 다시 나가지 않는다.
    /// 잠깐 쓰러져 있다가 페이드아웃 후 씬에서 빠진다.
    /// </summary>
    public class DeadState : EntityState
    {
        private float timer;
        private SpriteRenderer[] renderers;
        private Color[] baseColors;

        public DeadState(Entity entity) : base(entity) { }

        // 사망 이후로는 어떤 전이도 받지 않는다.
        public override bool CanBeInterrupted => false;

        public override void Enter()
        {
            timer = 0f;

            Physics.ResetInertia();
            Physics.Move(Vector3.zero, 0f);
            Entity.BasicAttack?.End();
            BattleRegistry.Unregister(Entity);

            // 시체가 산 캐릭터를 밀거나 맞지 않도록 판정을 전부 끈다.
            foreach (Collider c in Entity.GetComponentsInChildren<Collider>(true))
                c.enabled = false;

            CacheRenderers();
        }

        public override void Tick(float dt)
        {
            timer += dt;

            float delay = Entity.DespawnDelay;
            if (timer < delay) return;

            float fade = Entity.DespawnFade;
            float t = fade <= 0f ? 1f : Mathf.Clamp01((timer - delay) / fade);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;

                Color c = baseColors[i];
                c.a = baseColors[i].a * (1f - t);
                renderers[i].color = c;
            }

            if (t >= 1f)
                Entity.gameObject.SetActive(false);
        }

        /// <summary>원본 색은 최초 1회만 잡는다. 두 번 죽어도 알파가 0으로 굳지 않게.</summary>
        private void CacheRenderers()
        {
            renderers = Entity.GetComponentsInChildren<SpriteRenderer>(true);

            if (baseColors != null && baseColors.Length == renderers.Length) return;

            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
                baseColors[i] = renderers[i] != null ? renderers[i].color : Color.white;
        }
    }
}
