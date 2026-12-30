using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Prototype.Tests
{
    /// <summary>
    /// <see cref="RunSkills"/> 단독 동작 — <see cref="RunSkills.KeyOf"/> 격리, 보유 개수,
    /// 총공격 4슬롯, 시드/리시드, 선택지 획득을 검증한다.
    /// </summary>
    public class RunSkillsTests
    {
        private readonly List<Object> assets = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < assets.Count; i++) Object.DestroyImmediate(assets[i]);
            assets.Clear();
        }

        [Test]
        public void KeyOf_ReturnsNullForNullOrEmptyName()
        {
            SkillData empty = Skill("");
            SkillData valid = Skill("회전강타");

            Assert.That(RunSkills.KeyOf(null), Is.Null);
            Assert.That(RunSkills.KeyOf(empty), Is.Null);
            Assert.That(RunSkills.KeyOf(valid), Is.EqualTo("회전강타"));
        }

        [Test]
        public void AddAndRemove_UpdatesCountsOwnedAndClearsAssaultSlot()
        {
            var skills = new RunSkills();
            SkillData a = Skill("회전강타", Role.Warrior);
            SkillData b = Skill("얼음장판", Role.Wizard);

            skills.Add(a, 2);
            skills.Add(b);
            skills.SetAssaultSlot(1, RunSkills.KeyOf(a));

            Assert.That(skills.HasAny, Is.True);
            Assert.That(skills.CountOf("회전강타"), Is.EqualTo(2));
            Assert.That(skills.Owned, Is.EquivalentTo(new[] { a, b }));

            Assert.That(skills.Remove("회전강타"), Is.True);
            Assert.That(skills.CountOf("회전강타"), Is.Zero);
            Assert.That(skills.AssaultSlots[1], Is.Null, "삭제한 스킬은 총공격 슬롯에서도 빠진다");
            Assert.That(skills.Remove("없는스킬"), Is.False);
        }

        [Test]
        public void SetAndSwapAssaultSlots_MovesUniqueSkillAndPreservesHoles()
        {
            var skills = new RunSkills();
            SkillData a = Skill("가", Role.Tanker);
            SkillData b = Skill("나", Role.Warrior);
            skills.Add(a);
            skills.Add(b);

            Assert.That(skills.SetAssaultSlot(0, "가"), Is.True);
            Assert.That(skills.SetAssaultSlot(2, "가"), Is.True, "같은 스킬은 기존 칸에서 옮겨 온다");
            Assert.That(skills.AssaultSlots, Is.EqualTo(new[] { null, null, "가", null }));

            Assert.That(skills.SetAssaultSlot(1, "안가진스킬"), Is.False);
            skills.SetAssaultSlot(1, "나");
            skills.SwapAssaultSlots(1, 2);
            Assert.That(skills.AssaultSlots, Is.EqualTo(new[] { null, "가", "나", null }));
        }

        [Test]
        public void FillEmptyAssaultSlots_SortsByRoleThenKey()
        {
            var skills = new RunSkills();
            skills.Add(Skill("화염구", Role.Wizard));
            skills.Add(Skill("방패강타", Role.Tanker));
            skills.Add(Skill("돌진베기", Role.Warrior));
            skills.SetAssaultSlot(0, "화염구");

            skills.FillEmptyAssaultSlots();

            Assert.That(skills.AssaultSlots, Is.EqualTo(new[] { "화염구", "방패강타", "돌진베기", null }));
        }

        [Test]
        public void SeedReseedAndAcquire_WorkDirectlyWithSkillData()
        {
            var skills = new RunSkills();
            SkillData a = Skill("가");
            SkillData b = Skill("나");
            SkillData c = Skill("다");

            Assert.That(skills.Seed(new[] { a, b, null }), Is.True);
            Assert.That(skills.IsSeeded, Is.True);
            Assert.That(skills.Seed(new[] { c }), Is.False, "두 번째 시드는 거부된다");

            skills.SwapAssaultSlots(0, 1);   // 나, 가
            skills.Reseed(new[] { b, c });   // 가 제거, 다 추가
            Assert.That(skills.AssaultSlots, Is.EqualTo(new[] { "나", "다", null, null }));

            SkillData acquired = skills.Acquire(new SkillOffer { data = a });
            Assert.That(acquired, Is.SameAs(a));
            Assert.That(skills.CountOf("가"), Is.EqualTo(1));

            skills.Clear();
            Assert.That(skills.IsSeeded, Is.False);
            Assert.That(skills.HasAny, Is.False);
            Assert.That(skills.AssaultSlots, Is.EqualTo(new string[RunSkills.AssaultSlotCount]));
        }

        private SkillData Skill(string name, Role role = Role.Warrior)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.skillName = name;
            s.role = role;
            assets.Add(s);
            return s;
        }
    }
}
