using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Prototype.Tests
{
    /// <summary>
    /// 눈으로 보던 플레이 확인을 대신하는 시나리오. <b>실제 씬을 재생해서</b> 웨이브 · 시전 · 보상을 끝까지 굴린다.
    /// 재생 중 에러 로그가 하나라도 나면 그 시나리오는 실패한다.
    ///
    /// 그림이 어색한지, 손맛이 맞는지는 여기서 못 본다. 규칙이 도는지만 본다.
    /// </summary>
    [Category("PlayScenario")]
    public class PlayScenarioTests
    {
        private const string N01 = "Assets/Scenes/Level/S01_N01.unity";
        private const string N02A = "Assets/Scenes/Level/S01_N02A.unity";
        private const string N02B = "Assets/Scenes/Level/S01_N02B.unity";
        private const string N03A = "Assets/Scenes/Level/S01_N03A.unity";
        private const string N03B = "Assets/Scenes/Level/S01_N03B.unity";
        private const string N04 = "Assets/Scenes/Level/S01_N04.unity";
        private const string N05 = "Assets/Scenes/Level/S01_N05.unity";
        private const string N05E = "Assets/Scenes/Level/S01_N05E.unity";
        private const string Tutorial3 = "Assets/Scenes/Tutorial/Tutorial_03.unity";
        private const string BossStage = "Assets/Scenes/Level/Stage_Boss.unity";

        /// <summary>죽으면 시나리오가 끊기는 몸(주인공 · 맞는 적)에게 주는 체력.</summary>
        private const float Sturdy = 1000000f;

        private string reopen;
        private Player hero;

        [SetUp]
        public void SetUp() => reopen = SceneManager.GetActiveScene().path;

        [UnityTearDown]
        public IEnumerator LeavePlayMode()
        {
            Time.timeScale = 1f;
            if (Application.isPlaying) yield return new ExitPlayMode();

            TimeControl.Reset();
            BattleRegistry.Clear();
            if (!string.IsNullOrEmpty(reopen) && reopen != SceneManager.GetActiveScene().path)
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
        }

        // ── 1 ~ 5층 ──────────────────────────────────────

        /// <summary>1층이 웨이브 3개를 다 내보내고 끝나는지.</summary>
        [UnityTest]
        public IEnumerator FirstFloor_RunsAllThreeWaves()
        {
            Open(N01);
            yield return new EnterPlayMode();
            yield return PartyReady();
            yield return RunEveryWave(3);
        }

        /// <summary>2층 A — 통로를 지나 둘째 아레나까지.</summary>
        [UnityTest]
        public IEnumerator SecondFloorA_RunsBothWaves()
        {
            Open(N02A);
            yield return new EnterPlayMode();
            yield return PartyReady();
            yield return RunEveryWave(2);
        }

        /// <summary>2층 B — 아레나 하나에서 웨이브 둘이 잇달아 나온다.</summary>
        [UnityTest]
        public IEnumerator SecondFloorB_RunsBothWaves()
        {
            Open(N02B);
            yield return new EnterPlayMode();
            yield return PartyReady();
            yield return RunEveryWave(2);
        }

        /// <summary>3층 A — 폭탄광이 섞여 나온다.</summary>
        [UnityTest]
        public IEnumerator ThirdFloorA_RunsBothWaves()
        {
            Open(N03A);
            yield return new EnterPlayMode();
            yield return PartyReady();
            yield return RunEveryWave(2);
        }

        /// <summary>3층 B — 폭탄광이 섞여 나온다.</summary>
        [UnityTest]
        public IEnumerator ThirdFloorB_RunsBothWaves()
        {
            Open(N03B);
            yield return new EnterPlayMode();
            yield return PartyReady();
            yield return RunEveryWave(2);
        }

        /// <summary>4층 전투 — 사냥개가 섞이고, 둘째 아레나에서 웨이브 둘이 잇달아 나온다.</summary>
        [UnityTest]
        public IEnumerator FourthFloor_RunsAllThreeWaves()
        {
            Open(N04);
            yield return new EnterPlayMode();
            yield return PartyReady();
            yield return RunEveryWave(3);
        }

        /// <summary>5층 일반 — 통로 한가운데서 매복이 열리고, 마지막 웨이브는 고블린이 벽에서 다시 나온다.</summary>
        [UnityTest]
        public IEnumerator FifthFloor_RunsAmbushAndReinforcements()
        {
            Open(N05);
            yield return new EnterPlayMode();
            yield return PartyReady();
            yield return RunEveryWave(4);
        }

        /// <summary>5층 정예 — 웨이브마다 강화 개체가 하나씩 있다.</summary>
        [UnityTest]
        public IEnumerator FifthFloorElite_RunsBothWaves()
        {
            Open(N05E);
            yield return new EnterPlayMode();
            yield return PartyReady();
            yield return RunEveryWave(2);
        }

        /// <summary>적은 나오는 대로 잡고, 문이 열리면 다음 아레나로 옮긴다. 저작한 마릿수가 다 나와야 한다.</summary>
        private IEnumerator RunEveryWave(int waves)
        {
            Time.timeScale = 3f;

            var director = Object.FindAnyObjectByType<StageDirector>();
            var board = Object.FindAnyObjectByType<StageWaveBoard>();
            var met = new HashSet<Entity>();
            int lastWave = 0;

            float deadline = Time.realtimeSinceStartup + 50f;
            while (director.ThreatsRemaining)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline),
                            $"{lastWave}웨이브에서 멈췄다. 살아 있는 적 {BattleRegistry.AliveEnemyCount()}");

                lastWave = Mathf.Max(lastWave, director.CurrentWaveNumber);
                KillEveryone(met);

                if (director.AwaitingEntry)
                {
                    EncounterSite site = board.EncounterAt(director.CurrentWaveNumber).site;
                    hero.Physics.Teleport(new Vector3(site.TriggerLine + 1f, 0f, hero.transform.position.z), 0f);
                }
                yield return null;
            }

            int authored = Enumerable.Range(0, waves).Select(board.WaveAt)
                                     .Sum(w => w.TotalSpawnCount + (w.HasReinforcements ? w.reinforceCap : 0));
            Assert.That(board.WaveCount, Is.EqualTo(waves));
            Assert.That(lastWave, Is.EqualTo(waves));
            Assert.That(met.Count, Is.EqualTo(authored), "기획한 마릿수가 다 안 나왔다");
        }

        // ── 벽 ───────────────────────────────────────────

        /// <summary>
        /// 통로가 있는 방에서 주인공이 벽과 닫힌 문을 못 뚫는지. 걷는 속도와 대쉬 속도로 사방을 밀어 본다.
        /// 둘째 아레나의 문은 주인공이 문턱을 <b>걸어서</b> 넘는 순간 닫힌다 — 그래도 안쪽에 서야 한다.
        /// </summary>
        [UnityTest]
        public IEnumerator CorridorStage_WallsHoldTheHero([Values(5f, 18f)] float speed)
        {
            Open(N01);
            yield return new EnterPlayMode();
            yield return PartyReady();
            hero.Combat.SetMaxHealth(Sturdy);
            var director = Object.FindAnyObjectByType<StageDirector>();
            var board = Object.FindAnyObjectByType<StageWaveBoard>();
            var shove = hero.gameObject.AddComponent<Shove>();
            var broken = new List<string>();

            yield return Until(() => BattleRegistry.AliveEnemyCount() > 0, 10f, "적이 안 나온다");
            yield return PushAround(shove, speed, "첫 아레나", -9f, 9f, broken);

            var met = new HashSet<Entity>();
            yield return Until(() => { KillEveryone(met); return director.AwaitingEntry; }, 20f, "첫 방이 안 끝난다");
            hero.Physics.Teleport(new Vector3(20f, 0f, 0f), 0f);
            foreach (Vector3 dir in new[] { Vector3.forward, Vector3.back })
                yield return Push(shove, dir * speed, 1f);
            if (Mathf.Abs(hero.transform.position.z) > 3f) broken.Add($"통로: {hero.transform.position}");

            // 문턱을 걸어서 넘고, 문이 닫힌 뒤 되돌아가 본다.
            hero.Physics.Teleport(new Vector3(33f, 0f, 0f), 0f);
            shove.velocity = Vector3.right * speed;
            yield return Until(() => !director.AwaitingEntry, 10f, "둘째 아레나에 못 들어갔다");
            shove.velocity = Vector3.zero;
            float crossed = hero.transform.position.x;
            yield return Push(shove, Vector3.zero, 0.6f);
            float settled = hero.transform.position.x;
            Debug.Log($"[벽] 속도 {speed}: 문턱 {crossed:0.00} → 문이 닫힌 뒤 {settled:0.00}");
            yield return PushAround(shove, speed, $"둘째 아레나(문턱 {crossed:0.00} → {settled:0.00})",
                                    board.EncounterAt(1).site.MinX, 53.73f, broken);

            // 콜라이더에 겹쳐 바닥 밑으로 밀려나도 제 높이로 돌아와야 벽에 다시 막힌다.
            Vector3 sunk = hero.transform.position + Vector3.down * 0.5f;
            hero.transform.position = sunk;
            hero.Physics.Rigidbody.position = sunk;
            yield return Push(shove, Vector3.zero, 0.2f);
            Assert.That(hero.transform.position.y, Is.EqualTo(0f).Within(0.05f), "바닥 밑에 남았다");

            Assert.That(broken, Is.Empty, string.Join("\n", broken));
        }

        private IEnumerator PushAround(Shove shove, float speed, string where, float minX, float maxX, List<string> broken)
        {
            foreach (Vector3 dir in new[] { Vector3.left, Vector3.forward, Vector3.right, Vector3.back })
            {
                yield return Push(shove, dir * speed, dir.x != 0f ? 25f / speed : 1.5f);
                Vector3 at = hero.transform.position;
                if (at.x < minX || at.x > maxX || Mathf.Abs(at.z) > 3f || at.y < -0.1f) broken.Add($"{where}: {dir} 쪽으로 빠져나갔다 — {at}");
            }
        }

        private static IEnumerator Push(Shove shove, Vector3 velocity, float seconds)
        {
            shove.velocity = velocity;
            float end = Time.fixedTime + seconds;
            yield return Until(() => Time.fixedTime >= end, seconds * 3f + 10f, "물리가 안 돈다");
            shove.velocity = Vector3.zero;
        }

        /// <summary>입력 없이 몸을 일정한 속도로 민다.</summary>
        private class Shove : MonoBehaviour
        {
            public Vector3 velocity;
            private Physics body;
            private void Awake() => body = GetComponent<Physics>();
            private void FixedUpdate() => body.AddForce(velocity, velocity.magnitude);
        }

        // ── 튜토리얼 · 보상 ──────────────────────────────

        /// <summary>튜토리얼 3을 깨면 새 스킬 4개가 들어와 총공격 칸을 채운다.</summary>
        [UnityTest]
        public IEnumerator Tutorial3_GrantsFourNewSkills()
        {
            Open(Tutorial3);
            yield return new EnterPlayMode();
            yield return PartyReady();
            Time.timeScale = 3f;
            var met = new HashSet<Entity>();

            string[] want = { "사슬 견인", "올려베기", "관통 연사", "서리 파동" };
            yield return Until(() =>
            {
                CloseDialogue();
                KillEveryone(met);
                return want.All(n => RunProgression.Current.CountOf(n) > 0);
            }, 40f, "적을 다 잡았는데 스킬이 안 들어왔다");

            Assert.That(RunProgression.Current.AssaultSlots, Is.EqualTo(want));
            foreach (string name in want)
                Assert.That(RunProgression.Current.Resolve(name).phase, Is.Not.EqualTo(SkillPhase.None), $"{name}: 옛 스킬이다");
        }

        /// <summary>총공격이 네 칸을 순서대로 다 쓴다. 보상 후보에는 옛 스킬이 없다.</summary>
        [UnityTest]
        public IEnumerator Assault_CastsAllFourSlots()
        {
            Open(N01);
            yield return new EnterPlayMode();
            yield return PartyReady();
            yield return SturdyEnemy(_ => { });

            var tactic = Object.FindAnyObjectByType<CombatCoordinator>();
            List<SkillData> pool = tactic.AvailableSkillPool();
            Assert.That(pool.Count, Is.EqualTo(28), "보상 후보 수");
            Assert.That(pool.Where(s => s.phase == SkillPhase.None).Select(s => s.name), Is.Empty, "옛 스킬이 보상에 섞였다");

            string[] order = { "사슬 견인", "올려베기", "관통 연사", "서리 파동" };
            RunProgression run = RunProgression.Current;
            for (int i = 0; i < order.Length; i++)
            {
                run.AddSkill(run.Resolve(order[i]));
                run.SetAssaultSlot(i, order[i]);
            }
            tactic.Gauge.Recover(tactic.Gauge.MaxValue);

            var cast = new List<string>();
            void Record(Entity caster, SkillData skill, Entity target) => cast.Add(skill.skillName);
            CombatEvents.OnAnySkillCast += Record;
            try
            {
                Assert.That(tactic.TryFireAssault(), Is.EqualTo(AssaultBlock.None), "총공격이 안 나갔다");
                yield return Until(() => cast.Count >= 4 && !tactic.Director.IsResolving, 30f, "총공격이 안 끝났다");
            }
            finally { CombatEvents.OnAnySkillCast -= Record; }

            Assert.That(cast, Is.EqualTo(order));
        }

        // ── 새 스킬 전부 ─────────────────────────────────

        /// <summary>새 스킬을 실제 동료가 하나씩 써서 전부 적에게 피해를 주는지. 실패한 것은 모아서 한 번에 알린다.</summary>
        [UnityTest]
        public IEnumerator EveryNewSkill_HurtsAnEnemy()
        {
            Open(N01);
            yield return new EnterPlayMode();
            yield return PartyReady();
            Enemy victim = null;
            yield return SturdyEnemy(e => victim = e);

            var tactic = Object.FindAnyObjectByType<CombatCoordinator>();
            float dealt = 0f;
            void Count(Combat from, Combat to, float amount)
            {
                if (to != null && to.Owner is Enemy) dealt += amount;
            }

            var failed = new List<string>();
            CombatEvents.OnAnyDamageDealt += Count;
            try
            {
                foreach (SkillData skill in SkillCatalog.Get().Skills)
                {
                    yield return Until(() => IsCalm(victim), 8f, $"{skill.skillName} 전에 적이 회복하지 못했다");
                    ClearLeftovers();
                    victim.Physics.Teleport(hero.Physics.GroundPosition + Vector3.right * 2f, 0f);
                    yield return null;

                    dealt = 0f;
                    Ally caster = tactic.ResolveCaster(skill.role);
                    Assert.That(caster, Is.Not.Null, $"{skill.role} 동료가 없다");
                    // 총공격용 시전(bulletTime)은 총공격이 도는 동안에만 받아 준다. 여기는 평소의 자동 시전이다.
                    CastTicket ticket = tactic.Director.Cast(
                        new CastRequest(caster, skill, caster.AutoTarget(skill), 1f, false, victim));
                    if (ticket == null) { failed.Add($"{skill.skillName}: 시전이 접수되지 않았다"); continue; }

                    float deadline = Time.realtimeSinceStartup + 8f;
                    while ((!ticket.IsDone || dealt <= 0f) && Time.realtimeSinceStartup < deadline)
                        yield return null;

                    if (!ticket.IsDone) failed.Add($"{skill.skillName}: 시전이 안 끝났다");
                    else if (ticket.WasCancelled) failed.Add($"{skill.skillName}: 시전이 끊겼다");
                    else if (dealt <= 0f) failed.Add($"{skill.skillName}: 피해가 없다");
                }
            }
            finally { CombatEvents.OnAnyDamageDealt -= Count; }

            Assert.That(failed, Is.Empty, string.Join("\n", failed));
        }

        // ── 탱커 바운드 ──────────────────────────────────

        /// <summary>방패 파동에 밀린 적이 벽에 부딪혀 더 아프고 튕겨 오른다. 벽에 붙어 있던 적도 같다.</summary>
        [UnityTest]
        public IEnumerator ShieldWave_IntoTheWall_HurtsMoreAndBounces()
        {
            Open(N01);
            yield return new EnterPlayMode();
            yield return PartyReady();
            Enemy victim = null;
            yield return SturdyEnemy(e => victim = e);
            SkillData wave = SkillCatalog.Get().Skills.First(s => s.skillName == "방패 파동");

            foreach (float gap in new[] { 1.5f, 0f })
            {
                yield return Until(() => IsCalm(victim), 8f, "적이 진정하지 않는다");
                Vector3 at = hero.Physics.GroundPosition;
                float toWall = WallFinder.DistanceToWall(at, Vector3.right, victim.Physics.WallMask);
                Assert.That(toWall, Is.LessThan(100f), "오른쪽 벽이 없다");
                float half = victim.HurtboxSize.x * 0.5f;
                hero.Physics.Teleport(at + Vector3.right * (toWall - gap - half - 3f), 0f);
                victim.Physics.Teleport(at + Vector3.right * (toWall - gap - half - 0.02f), 0f);
                yield return new WaitForFixedUpdate();

                float dealt = 0f, highest = 0f;
                yield return CastOn(wave, victim, amount => dealt += amount, () => highest = Mathf.Max(highest, victim.Physics.Height));

                Assert.That(dealt, Is.EqualTo(12f * DamageScaleOf(wave)).Within(0.1f), $"벽까지 {gap}: 75% + 45%");
                Assert.That(highest, Is.EqualTo(0.6f).Within(0.2f), $"벽까지 {gap}: 반동 높이");
            }
        }

        /// <summary>성채 투하가 뜬 적을 꽂고, 바닥에서 다시 튕겨 올린다. 추가 피해는 한 번만 들어간다.</summary>
        [UnityTest]
        public IEnumerator Fortress_SlamsAnAerialEnemy_ThenItBounces()
        {
            Open(N01);
            yield return new EnterPlayMode();
            yield return PartyReady();
            Enemy victim = null;
            yield return SturdyEnemy(e => victim = e);
            SkillData fortress = SkillCatalog.Get().Skills.First(s => s.skillName == "성채 투하");
            yield return Until(() => IsCalm(victim), 8f, "적이 진정하지 않는다");
            victim.Physics.Teleport(hero.Physics.GroundPosition + Vector3.right * 2f, 0f);
            yield return null;

            // 선딜 0.35초 뒤에도 떠 있어야 한다.
            var toss = new HitData { nextState = CombatState.AerialHit, mode = KnockbackMode.Up, airborneHeight = 2.5f, hitStunDuration = 0.3f };
            victim.Combat.Hit(in toss, hero.Combat);

            float dealt = 0f, rebound = 0f;
            float shield = 0f;
            bool hit = false, landed = false;
            victim.Physics.OnLand += () => landed |= hit;
            yield return CastOn(fortress, victim, amount => { dealt += amount; hit = true; },
                                () =>
                                {
                                    shield = Mathf.Max(shield, hero.Combat.Shield);
                                    if (landed) rebound = Mathf.Max(rebound, victim.Physics.Height);
                                });

            Assert.That(landed, Is.True, "바닥에 안 꽂혔다");
            Assert.That(dealt, Is.EqualTo(19f * DamageScaleOf(fortress)).Within(0.1f), "120% + 70%");
            Assert.That(rebound, Is.EqualTo(0.8f).Within(0.2f), "바닥 반동 높이");
            Assert.That(shield, Is.EqualTo(15f).Within(0.01f), "주인공 보호막");
        }

        // ── 전사 파쇄 ────────────────────────────────────

        /// <summary>그로기 적에게 갑옷 부수기 → 분쇄 회전 → 파쇄 일격을 이어 쓰면 취약 · 치명타 · 충격파가 다 붙는다.</summary>
        [UnityTest]
        public IEnumerator BreakChain_OnAGroggyEnemy_StacksUp()
        {
            Open(N01);
            yield return new EnterPlayMode();
            yield return PartyReady();
            Enemy victim = null;
            yield return SturdyEnemy(e => victim = e);
            yield return Until(() => IsCalm(victim), 8f, "적이 진정하지 않는다");

            // 어깨 들이받기 한 번(강인도 15)에 깨지는 적으로 만든다.
            victim.Combat.SetGuard(15f, 60f);
            foreach (var (name, damage) in new[]
                     { ("어깨 들이받기", 5f), ("갑옷 부수기", 4.5f + 4.5f * 1.3f), ("분쇄 회전", 9f * 1.5f * 1.3f), ("파쇄 일격", 19.5f * 1.3f) })
            {
                SkillData skill = SkillCatalog.Get().Skills.First(s => s.skillName == name);
                victim.Physics.Teleport(hero.Physics.GroundPosition + Vector3.right * 2f, 0f);
                yield return new WaitForFixedUpdate();

                // 취약 4초는 스킬 사이를 기다리는 동안 끝난다. 여기서는 걸린 채로 두고 본다.
                if (name != "어깨 들이받기" && name != "갑옷 부수기") Vulnerability.Apply(victim.Combat, 1.3f, 4f);

                float dealt = 0f;
                yield return CastOn(skill, victim, amount => dealt += amount, () => { });
                Assert.That(dealt, Is.EqualTo(damage * DamageScaleOf(skill)).Within(0.1f), name);
                Assert.That(victim.Combat.IsGuardBroken, Is.True, $"{name}: 그로기가 아니다");
                if (name == "갑옷 부수기") Assert.That(Vulnerability.IsOn(victim.Combat), Is.True, "취약이 안 걸렸다");
            }
        }

        /// <summary>한 타를 대신 치는 근접 스킬(방패 파동 · 성채 투하 · 분쇄 회전 · 파쇄 일격)도 파괴물을 부순다.</summary>
        [UnityTest]
        public IEnumerator AreaMeleeSkills_HitBreakables()
        {
            Open(N01);
            yield return new EnterPlayMode();
            yield return PartyReady();
            Enemy victim = null;
            yield return SturdyEnemy(e => victim = e);

            foreach (var (name, hits) in new[] { ("방패 파동", 1), ("성채 투하", 1), ("분쇄 회전", 3), ("파쇄 일격", 1) })
            {
                yield return Until(() => IsCalm(victim), 8f, "적이 진정하지 않는다");
                victim.Physics.Teleport(hero.Physics.GroundPosition + Vector3.right * 2f, 0f);
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.position = victim.Physics.GroundPosition + new Vector3(1.2f, 0.5f, 0f);
                box.transform.localScale = Vector3.one * 0.5f;
                var crate = box.AddComponent<FakeCrate>();
                yield return new WaitForFixedUpdate();

                yield return CastOn(SkillCatalog.Get().Skills.First(s => s.skillName == name), victim, _ => { }, () => { });
                Assert.That(crate.Hits, Is.EqualTo(hits), name);
                Object.Destroy(box);
            }
        }

        private class FakeCrate : MonoBehaviour, IHittable
        {
            public int Hits { get; private set; }
            public bool Hit(in HitData hit, Combat attacker) { Hits++; return true; }
        }

        /// <summary>그 직업의 동료가 한 번 시전하고 적이 가라앉을 때까지 본다. 피해는 그 적이 받은 것만 센다.</summary>
        private IEnumerator CastOn(SkillData skill, Enemy victim, Action<float> onDamage, Action everyFrame)
        {
            var tactic = Object.FindAnyObjectByType<CombatCoordinator>();
            Ally caster = tactic.ResolveCaster(skill.role);
            void Count(Combat from, Combat to, float amount) { if (to == victim.Combat && from == caster.Combat) onDamage(amount); }

            CombatEvents.OnAnyDamageDealt += Count;
            try
            {
                CastTicket ticket = tactic.Director.Cast(
                    new CastRequest(caster, skill, caster.AutoTarget(skill), 1f, false, victim));
                Assert.That(ticket, Is.Not.Null, "시전이 접수되지 않았다");
                yield return Until(() => { everyFrame(); return ticket.IsDone; }, 8f, "시전이 안 끝났다");
                float until = Time.time + 1.5f;
                while (Time.time < until) { everyFrame(); yield return null; }
            }
            finally { CombatEvents.OnAnyDamageDealt -= Count; }
        }

        private static float DamageScaleOf(SkillData skill)
        {
            Ally caster = Object.FindAnyObjectByType<CombatCoordinator>().ResolveCaster(skill.role);
            return caster.SkillDamageScale * caster.Combat.OutgoingDamageScale;
        }

        // ── 독 ───────────────────────────────────────────

        /// <summary>독이 피해를 주는 동안 화면이 안 흔들린다. 직접 때리면 흔들린다.</summary>
        [UnityTest]
        public IEnumerator PoisonTicks_DoNotShakeTheCamera()
        {
            Open(N01);
            yield return new EnterPlayMode();
            yield return PartyReady();
            Enemy victim = null;
            yield return SturdyEnemy(e => victim = e);

            var cam = Object.FindAnyObjectByType<CameraFollow>();
            FieldInfo left = typeof(CameraFollow).GetField("_shakeLeft", BindingFlags.Instance | BindingFlags.NonPublic);
            bool wasOn = CameraFollow.ShakeEnabled;
            CameraFollow.ShakeEnabled = true;
            try
            {
                yield return Until(() => (float)left.GetValue(cam) <= 0f, 5f, "흔들림이 안 멎는다");
                float full = victim.Combat.Health.CurValue;
                Poison.Apply(victim.Combat, 5);

                float shaken = 0f, until = Time.time + 2.5f;
                while (Time.time < until)
                {
                    shaken = Mathf.Max(shaken, (float)left.GetValue(cam));
                    yield return null;
                }
                Assert.That(victim.Combat.Health.CurValue, Is.LessThan(full), "독이 피해를 안 줬다");
                Assert.That(shaken, Is.Zero, "독 피해에 화면이 흔들렸다");

                var hit = new HitData { damageData = new DamageData(1f), nextState = CombatState.LightHit };
                victim.Combat.Hit(in hit, hero.Combat);
                yield return Until(() => (float)left.GetValue(cam) > 0f, 1f, "직접 때렸는데 안 흔들린다");
            }
            finally { CameraFollow.ShakeEnabled = wasOn; }
        }

        // ── 빙결 · 동상 ──────────────────────────────────

        /// <summary>냉기 3스택에 적이 얼어 제자리에 서고, 시간이 지나면 풀린다.</summary>
        [UnityTest]
        public IEnumerator ThreeChills_FreezeAnEnemy_ThenThaw()
        {
            Open(N01);
            yield return new EnterPlayMode();
            yield return PartyReady();
            Enemy victim = null;
            yield return SturdyEnemy(e => victim = e);
            yield return Until(() => IsCalm(victim), 8f, "적이 진정하지 않는다");

            Chill.Apply(victim.Combat, 3, hero.Combat);
            Assert.That(victim.Combat.HasDebuff(Debuff.Freeze), Is.True);

            yield return new WaitForSecondsRealtime(0.3f);
            Vector3 held = victim.transform.position;
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(victim.Combat.HasDebuff(Debuff.Freeze), Is.True, "2초를 못 채우고 풀렸다");
            Assert.That(Vector3.Distance(held, victim.transform.position), Is.LessThan(0.1f), "언 채로 움직였다");

            yield return Until(() => !victim.Combat.HasDebuff(Debuff.Freeze), 3f, "안 풀린다");
        }

        /// <summary>보스는 얼지 않고 느려지기만 하며, 시간이 지나면 제 속도로 돌아온다.</summary>
        [UnityTest]
        public IEnumerator Boss_GetsFrostbite_NotFreeze()
        {
            Open(BossStage);
            yield return new EnterPlayMode();
            yield return PartyReady();
            Enemy boss = null;
            yield return Until(() => (boss = Object.FindObjectsByType<Enemy>().FirstOrDefault(e => e.IsBoss)) != null, 10f, "보스가 없다");
            Assert.That(boss.Combat.HasGuard, Is.True, "보스에게 강인도가 없다");

            float speed = boss.AttackSpeedScale;
            Chill.Apply(boss.Combat, 3, hero.Combat);
            yield return new WaitForSecondsRealtime(0.5f);

            Assert.That(boss.Combat.HasDebuff(Debuff.Freeze), Is.False, "보스가 얼었다");
            Assert.That(boss.AttackSpeedScale, Is.EqualTo(speed * 0.6f).Within(0.01f));
            yield return Until(() => Mathf.Abs(boss.AttackSpeedScale - speed) < 0.01f, 5f, "느려진 채로 남았다");
        }

        // ── 헬퍼 ─────────────────────────────────────────

        /// <summary>
        /// 재생할 씬을 연다. <see cref="EnterPlayMode"/>는 <b>테스트 본문이 직접</b> yield 해야 한다 —
        /// 헬퍼 코루틴 안에서 하면 테스트 프레임워크가 못 알아보고 재생 없이 지나간다.
        /// </summary>
        private static void Open(string scene) => EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);

        /// <summary>파티가 나올 때까지 기다리고, 주인공은 죽지 않게 만든다.</summary>
        private IEnumerator PartyReady()
        {
            Assert.That(Application.isPlaying, Is.True, "재생이 시작되지 않았다");
            yield return Until(() => (hero = Object.FindAnyObjectByType<Player>()) != null && hero.Party.Count(a => a != null) == 4,
                               10f, "주인공이나 동료 넷이 안 나왔다");
            hero.Combat.SetMaxHealth(Sturdy);
        }

        /// <summary>벽에서 다 걸어 나온 적 하나를 골라 튼튼하게 만든다. 나온 적은 전부 튼튼해진다.</summary>
        private IEnumerator SturdyEnemy(Action<Enemy> found)
        {
            Enemy ready = null;
            yield return Until(() => (ready = BattleRegistry.Enemies.OfType<Enemy>().FirstOrDefault(e => e.IsTargetable)) != null,
                               15f, "적이 안 나온다");
            foreach (Enemy e in BattleRegistry.Enemies.OfType<Enemy>()) e.Combat.SetMaxHealth(Sturdy);
            found(ready);
        }

        /// <summary>앞 스킬이 남긴 투사체 · 설치물 · 독을 치운다. 남겨 두면 다음 스킬의 피해로 잘못 센다.</summary>
        private static void ClearLeftovers()
        {
            Projectile.CancelCastEffects();
            foreach (Installation field in Installation.Live.ToArray()) Object.Destroy(field.gameObject);
            foreach (Entity e in BattleRegistry.Enemies.ToArray()) Poison.Consume(e.Combat);
        }

        private static bool IsCalm(Enemy e)
            => e.Combat.CombatState == CombatState.Neutral && !e.Combat.HasDebuff(Debuff.All)
               && e.Physics.PhysicsState != PhysicsState.Aerial;

        private static void KillEveryone(HashSet<Entity> met)
        {
            foreach (Entity e in BattleRegistry.Enemies.ToArray())
            {
                if (e == null || e.Combat.IsDead || !e.IsTargetable) continue;
                met.Add(e);
                e.Combat.TakeDamage(new DamageData(Sturdy));
            }
        }

        /// <summary>떠 있는 대화를 ESC로 닫은 것처럼 닫는다. 키 입력은 테스트에서 못 넣는다.</summary>
        private static void CloseDialogue()
        {
            var window = Object.FindAnyObjectByType<DialogueWindow>();
            if (window == null || !DialogueWindow.IsOpen) return;
            typeof(DialogueWindow).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
        }

        private static IEnumerator Until(Func<bool> done, float seconds, string message)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), message);
                yield return null;
            }
        }
    }
}
