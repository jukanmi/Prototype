using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 골드 · 비전투 칸 · 이벤트 선택지의 규칙. 씬 없이 도는 순수 판단만 본다.
    /// 창이 제대로 그려지는지는 씬을 재생해서 눈으로 본다.
    /// </summary>
    public class NodeRulesTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        private PartyMemberData Member(string id, Role role)
        {
            var m = ScriptableObject.CreateInstance<PartyMemberData>();
            m.memberId = id;
            m.role = role;
            spawned.Add(m);
            return m;
        }

        private SkillData Skill(Role role)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.role = role;
            s.skillName = role + "_테스트";
            spawned.Add(s);
            return s;
        }

        // ── 런 골드 ─────────────────────────────────────

        [Test]
        public void TrySpendGold_Short_ChangesNothing()
        {
            var run = new RunProgression();
            run.AddGold(30);

            Assert.That(run.TrySpendGold(50), Is.False);
            Assert.That(run.Gold, Is.EqualTo(30));
        }

        [Test]
        public void TrySpendGold_Exact_EmptiesPurse()
        {
            var run = new RunProgression();
            run.AddGold(50);

            Assert.That(run.TrySpendGold(50), Is.True);
            Assert.That(run.Gold, Is.EqualTo(0));
        }

        [Test]
        public void AddGold_IgnoresNonPositive_AndSpendRejectsNegative()
        {
            var run = new RunProgression();
            run.AddGold(-10);
            run.AddGold(0);

            Assert.That(run.Gold, Is.EqualTo(0));
            Assert.That(run.TrySpendGold(-5), Is.False);
            Assert.That(run.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Reset_ClearsGold()
        {
            var run = new RunProgression();
            run.AddGold(120);
            run.Reset();

            Assert.That(run.Gold, Is.EqualTo(0));
        }

        // ── 몸 없는 체력 증감 ───────────────────────────

        [Test]
        public void ChangeHp_ReachesUnrecordedMembers()
        {
            PartyMemberData war = Member("War", Role.Warrior);
            var state = new PartyState();

            state.ChangeHp(-0.25f, new[] { war });

            Assert.That(state.HpRatioOf(war), Is.EqualTo(0.75f).Within(1e-4f));
            Assert.That(state.HeroHpRatio, Is.EqualTo(0.75f).Within(1e-4f));
            Assert.That(state.HasSnapshot, Is.True, "안 켜면 다음 전투의 PartyAssembler가 기록을 무시한다");
        }

        [Test]
        public void ChangeHp_CapsAtFull_AndNeverDropsToZero()
        {
            PartyMemberData war = Member("War", Role.Warrior);
            var state = new PartyState();
            state.Record(war, 0.9f);

            state.ChangeHp(0.3f, new[] { war });
            Assert.That(state.HpRatioOf(war), Is.EqualTo(1f));

            state.ChangeHp(-5f, new[] { war });
            Assert.That(state.HpRatioOf(war), Is.GreaterThan(0f));
            Assert.That(state.HeroHpRatio, Is.GreaterThan(0f));
        }

        // ── 이벤트 선택지 ───────────────────────────────

        [Test]
        public void CanChoose_CostNeedsGold_GainNeedsNothing()
        {
            var pay = new RunEventChoice { goldDelta = -50 };
            var gain = new RunEventChoice { goldDelta = 40 };

            Assert.That(RunEventRules.CanChoose(in pay, 49), Is.False);
            Assert.That(RunEventRules.CanChoose(in pay, 50), Is.True);
            Assert.That(RunEventRules.CanChoose(in gain, 0), Is.True);
        }

        [Test]
        public void Apply_Refused_ChangesNothing()
        {
            var run = new RunProgression();
            run.AddGold(10);
            var choice = new RunEventChoice { goldDelta = -30, hpDelta = 0.5f, grantSkill = true };

            bool ok = RunEventRules.Apply(in choice, run, null, new[] { Skill(Role.Warrior) }, () => 0f,
                                          out SkillData granted);

            Assert.That(ok, Is.False);
            Assert.That(granted, Is.Null);
            Assert.That(run.Gold, Is.EqualTo(10));
            Assert.That(run.OwnedSkills, Is.Empty);
            Assert.That(run.Party.HasSnapshot, Is.False);
        }

        [Test]
        public void Apply_PaysHurtsAndGrantsTogether()
        {
            var run = new RunProgression();
            run.AddGold(80);
            SkillData skill = Skill(Role.Warrior);
            var choice = new RunEventChoice { goldDelta = -30, hpDelta = -0.1f, grantSkill = true };

            bool ok = RunEventRules.Apply(in choice, run, null, new[] { skill }, () => 0f, out SkillData granted);

            Assert.That(ok, Is.True);
            Assert.That(run.Gold, Is.EqualTo(50));
            Assert.That(run.Party.HeroHpRatio, Is.EqualTo(0.9f).Within(1e-4f));
            Assert.That(granted, Is.SameAs(skill));
            Assert.That(run.CountOf(skill.skillName), Is.EqualTo(1), "뽑은 스킬이 보유 목록에 들어온다");
        }

        /// <summary>표 배선이 빠져 뽑을 스킬이 없어도 골드 · 체력은 적용된다.</summary>
        [Test]
        public void Apply_EmptyPool_StillAppliesTheRest()
        {
            var run = new RunProgression();
            var choice = new RunEventChoice { goldDelta = 25, grantSkill = true };

            bool ok = RunEventRules.Apply(in choice, run, null, new SkillData[0], () => 0f, out SkillData granted);

            Assert.That(ok, Is.True);
            Assert.That(granted, Is.Null);
            Assert.That(run.Gold, Is.EqualTo(25));
        }

        [Test]
        public void Summary_ListsOnlyWhatChanges()
        {
            Assert.That(RunEventRules.Summary(new RunEventChoice()), Is.EqualTo("아무 일도 없었다"));
            Assert.That(RunEventRules.Summary(new RunEventChoice { goldDelta = 40 }), Is.EqualTo("골드 +40"));
            Assert.That(RunEventRules.Summary(new RunEventChoice { goldDelta = -20, grantSkill = true }),
                        Is.EqualTo("골드 -20 · 스킬 1개"));
        }

        [Test]
        public void EventAssets_PreserveGrantSkill_FromLegacyGrantCardField()
        {
            var merchant = AssetDatabase.LoadAssetAtPath<RunEventData>("Assets/Data/Events/Event_Merchant.asset");
            var spring = AssetDatabase.LoadAssetAtPath<RunEventData>("Assets/Data/Events/Event_Spring.asset");

            Assert.That(merchant, Is.Not.Null);
            Assert.That(merchant.choices[0].grantSkill, Is.True, "Event_Merchant의 첫 선택지 grantCard: 1이 보존돼야 한다");
            Assert.That(merchant.choices[1].grantSkill, Is.False);

            Assert.That(spring, Is.Not.Null);
            Assert.That(spring.choices[0].grantSkill, Is.False);
            Assert.That(spring.choices[1].grantSkill, Is.True, "Event_Spring의 둘째 선택지 grantCard: 1이 보존돼야 한다");
            Assert.That(spring.choices[2].grantSkill, Is.False);
        }

        [Test]
        public void Pick_SkipsNulls_AndSelectsByRoll_IncludingBoundaryOne()
        {
            var e0 = ScriptableObject.CreateInstance<RunEventData>();
            var e1 = ScriptableObject.CreateInstance<RunEventData>();
            spawned.Add(e0);
            spawned.Add(e1);
            var candidates = new RunEventData[] { null, e0, null, e1, null };

            Assert.That(RunEventRules.Pick(candidates, () => 0f), Is.SameAs(e0));
            Assert.That(RunEventRules.Pick(candidates, () => 0.49f), Is.SameAs(e0));
            Assert.That(RunEventRules.Pick(candidates, () => 0.5f), Is.SameAs(e1));
            Assert.That(RunEventRules.Pick(candidates, () => 1f), Is.SameAs(e1));
        }

        [Test]
        public void Pick_EmptyOrAllNullOrNullRoll_ReturnsNull()
        {
            var e0 = ScriptableObject.CreateInstance<RunEventData>();
            spawned.Add(e0);

            Assert.That(RunEventRules.Pick(null, () => 0f), Is.Null);
            Assert.That(RunEventRules.Pick(new RunEventData[0], () => 0f), Is.Null);
            Assert.That(RunEventRules.Pick(new RunEventData[] { null, null }, () => 0f), Is.Null);
            Assert.That(RunEventRules.Pick(new[] { e0 }, null), Is.Null);
        }
    }
}
