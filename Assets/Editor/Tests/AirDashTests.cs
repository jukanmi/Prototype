using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 공중에서는 대시가 없다(<see cref="Entity.CanDash"/>). 점프 · 공중 평타 상태는 대시 명령을 안 받는데,
    /// 조종사가 쿨을 먼저 태우고 명령을 내던 탓에 "안 나가는데 쿨만 도는" 대시가 됐다 — 고친 버그다.
    /// 공중 재점프와 대시 · 점프 선입력도 여기서 같이 본다.
    /// </summary>
    public class AirDashTests
    {
        private GameObject go;
        private Player body;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Hero");
            body = go.AddComponent<Player>();
            InvokeAwake(body.Physics, typeof(Physics));
            InvokeAwake(body.Combat, typeof(Combat));
            InvokeAwake(body, typeof(Entity));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(go);

        private static void InvokeAwake(object instance, System.Type type)
            => type.GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(instance, null);

        [Test]
        public void OnTheGround_WithCooldownReady_CanDash()
        {
            Assert.That(body.CanDash, Is.True);
        }

        [Test]
        public void InTheAir_CannotDash_EvenWithCooldownReady()
        {
            body.Physics.Jump(2.5f, 0.35f);

            Assert.That(body.DashReady, Is.True, "전제 — 쿨은 돌아 있다");
            Assert.That(body.CanDash, Is.False, "공중인데 대시 명령이 나간다 — 쿨만 탄다");
        }

        [Test]
        public void OnCooldown_CannotDash()
        {
            body.StartDashCooldown();

            Assert.That(body.CanDash, Is.False);
        }

        // ── 점프도 땅에서만 ─────────────────────────────

        [Test]
        public void OnTheGround_JumpCommand_Jumps()
        {
            body.StateMachine.TryChangeState(body.IdleState);
            body.Drive(Command.Jump, Vector3.zero);
            body.StateMachine.Tick(0.016f);

            Assert.That(body.StateMachine.CurState, Is.SameAs(body.JumpState));
            Assert.That(body.Physics.PhysicsState, Is.EqualTo(PhysicsState.Aerial));
        }

        /// <summary>공중 평타가 착지 전에 끝나면 뜬 채로 Idle에 온다. 거기서 또 뛰면 끝없이 떠 있을 수 있었다 — 고친 버그다.</summary>
        [Test]
        public void IdleInTheAir_JumpCommand_IsIgnored()
        {
            body.Physics.Jump(2.5f, 0.35f);
            body.StateMachine.TryChangeState(body.IdleState);
            body.Drive(Command.Jump, Vector3.zero);
            body.StateMachine.Tick(0.016f);

            Assert.That(body.StateMachine.CurState, Is.SameAs(body.IdleState), "공중에서 다시 점프했다");
            Assert.That(body.Command, Is.EqualTo(Command.None), "버린 점프가 남아 있다");
        }

        [Test]
        public void MovingInTheAir_JumpCommand_IsIgnored()
        {
            body.Physics.Jump(2.5f, 0.35f);
            body.StateMachine.TryChangeState(body.MoveState);
            body.Drive(Command.Jump, Vector3.right);
            body.StateMachine.Tick(0.016f);

            Assert.That(body.StateMachine.CurState, Is.SameAs(body.MoveState), "공중에서 다시 점프했다");
        }

        // ── 대시 · 점프 선입력 ───────────────────────────

        private Command Next() => PlayerPilot.NextCommand(body, false, Vector3.zero);

        [Test]
        public void DashPressedJustBeforeCooldownEnds_ComesOut()
        {
            body.StartDashCooldown();
            body.TickPilotTimers(0.5f);   // 쿨 0.6 중 0.1 남음
            PlayerPilot.BufferPresses(body, false, false, true);
            Assert.That(Next(), Is.EqualTo(Command.None), "쿨이 남았는데 나갔다");

            body.TickPilotTimers(0.12f);
            Assert.That(Next(), Is.EqualTo(Command.Dash), "쿨 끝나기 직전에 누른 대시가 사라졌다");
        }

        [Test]
        public void DashPressedTooEarly_IsForgotten()
        {
            body.StartDashCooldown();
            PlayerPilot.BufferPresses(body, false, false, true);
            body.TickPilotTimers(0.7f);

            Assert.That(Next(), Is.EqualTo(Command.None));
        }

        [Test]
        public void JumpPressedInTheAir_WaitsForTheGround()
        {
            PlayerPilot.BufferPresses(body, false, true, false);
            Assert.That(Next(), Is.EqualTo(Command.Jump), "전제 — 땅에서는 바로 나간다");

            body.Physics.Jump(2.5f, 0.35f);
            Assert.That(Next(), Is.EqualTo(Command.None));
            Assert.That(body.HasJumpBuffer, Is.True, "공중에서 누른 점프를 착지 전에 버렸다");
        }

        [Test]
        public void LastPressWins()
        {
            PlayerPilot.BufferPresses(body, false, false, true);
            PlayerPilot.BufferPresses(body, false, true, false);
            Assert.That(Next(), Is.EqualTo(Command.Jump));

            PlayerPilot.BufferPresses(body, true, false, false);
            Assert.That(Next(), Is.EqualTo(Command.None), "평타를 눌렀는데 앞서 누른 점프가 나간다");
        }

        [Test]
        public void Dash_BurnsCooldownOnlyWhenTheBodyTakesIt()
        {
            body.IsPiloted = true;
            PlayerPilot.BufferPresses(body, false, false, true);

            body.StateMachine.TryChangeState(body.HitState);   // 명령을 안 받는 상태
            body.Drive(Next(), Vector3.zero);
            body.StateMachine.Tick(0.016f);
            Assert.That(body.DashReady, Is.True, "몸은 안 나갔는데 쿨만 탔다");
            Assert.That(body.HasDashBuffer, Is.True);

            body.StateMachine.TryChangeState(body.IdleState);
            body.Drive(Next(), Vector3.zero);
            body.StateMachine.Tick(0.016f);
            Assert.That(body.DashReady, Is.False);
            Assert.That(body.HasDashBuffer, Is.False, "한 번 누른 대시가 두 번 나간다");
        }

        [Test]
        public void Jump_UsesTheBufferOnce()
        {
            body.StateMachine.TryChangeState(body.IdleState);
            PlayerPilot.BufferPresses(body, false, true, false);
            body.Drive(Next(), Vector3.zero);
            body.StateMachine.Tick(0.016f);

            Assert.That(body.StateMachine.CurState, Is.SameAs(body.JumpState));
            Assert.That(body.HasJumpBuffer, Is.False);
        }

        [Test]
        public void ClearIntent_DropsWaitingMoves()
        {
            PlayerPilot.BufferPresses(body, false, false, true);
            body.ClearIntent();

            Assert.That(body.HasDashBuffer, Is.False);
        }

        // ── 달리기 점프 ─────────────────────────────────

        private float WalkSpeed => body.Stats.GetValue(StatType.MoveSpeed);

        private void Jump(bool running)
        {
            body.StateMachine.TryChangeState(body.IdleState);
            body.Drive(Command.Jump, Vector3.right);
            body.WantsRun = running;
            body.StateMachine.Tick(0.016f);
            Assert.That(body.StateMachine.CurState, Is.SameAs(body.JumpState), "전제 — 점프했다");
        }

        [Test]
        public void RunningJump_KeepsRunSpeedInTheAir()
        {
            Jump(running: true);
            body.StateMachine.Tick(0.016f);

            Assert.That(body.JumpState.AirSpeed, Is.EqualTo(WalkSpeed * MoveState.RunMultiplier).Within(0.001f));
        }

        [Test]
        public void WalkingJump_StaysSlowerThanWalking_EvenIfRunStartsMidAir()
        {
            Jump(running: false);
            body.WantsRun = true;
            body.StateMachine.Tick(0.016f);

            Assert.That(body.JumpState.AirSpeed, Is.LessThan(WalkSpeed));
        }

        [Test]
        public void RunningJump_LosesRunSpeed_WhenDirectionIsDropped()
        {
            Jump(running: true);

            body.WantsRun = false;
            body.StateMachine.Tick(0.016f);
            body.WantsRun = true;
            body.StateMachine.Tick(0.016f);

            Assert.That(body.JumpState.AirSpeed, Is.LessThan(WalkSpeed), "공중에서 달리기가 다시 붙었다");
        }
    }
}
