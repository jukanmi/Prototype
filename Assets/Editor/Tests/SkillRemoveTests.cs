using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>스킬 삭제(UC16) — 지우는 규칙 · 확인을 거치는 창 · 이벤트 선택지.</summary>
    public class SkillRemoveTests
    {
        private readonly List<Object> made = new List<Object>();
        private static RunProgression Run => RunProgression.Current;

        [SetUp]
        public void SetUp() => Run.Reset();

        [TearDown]
        public void TearDown()
        {
            if (SkillRemoveWindow.Current != null) Object.DestroyImmediate(SkillRemoveWindow.Current.gameObject);
            PlayerInputController.SetSuspended(false);
            Run.Reset();

            foreach (Object o in made) Object.DestroyImmediate(o);
            made.Clear();
        }

        [Test]
        public void Remove_TakesEveryCopyAndTheSlot_LeavesTheRest()
        {
            var run = new RunProgression();
            run.AddSkill(Skill("가"), 3);
            run.AddSkill(Skill("나"), 2);
            run.SetAssaultSlot(0, "가");
            run.SetAssaultSlot(1, "나");

            Assert.That(run.RemoveSkill("가"), Is.True);
            Assert.That(run.CountOf("가"), Is.EqualTo(0));
            Assert.That(run.CountOf("나"), Is.EqualTo(2));
            Assert.That(run.AssaultSlots, Is.EqualTo(new[] { null, "나", null, null }), "뒤 칸은 안 당긴다");
        }

        [Test]
        public void Remove_Unowned_ChangesNothing()
        {
            var run = new RunProgression();
            run.AddSkill(Skill("가"));

            int told = 0;
            run.OnChanged += () => told++;

            Assert.That(run.RemoveSkill("나"), Is.False);
            Assert.That(run.RemoveSkill(null), Is.False);
            Assert.That(told, Is.EqualTo(0));
            Assert.That(run.CountOf("가"), Is.EqualTo(1));
        }

        [Test]
        public void Window_DoesNotOpen_WithoutSkills()
        {
            Assert.That(SkillRemoveWindow.Open(_ => Assert.Fail("안 열린 창이 답했다")), Is.False);
            Assert.That(SkillRemoveWindow.IsOpen, Is.False);
        }

        [Test]
        public void Window_AsksOnce_ThenGivesTheName()
        {
            Run.AddSkill(Skill("가"));
            Run.AddSkill(Skill("나"));

            var results = new List<string>();
            Assert.That(SkillRemoveWindow.Open(results.Add), Is.True);
            SkillRemoveWindow ui = SkillRemoveWindow.Current;
            Assert.That(ui.Names, Is.EquivalentTo(new[] { "가", "나" }));

            ui.Accept();
            Assert.That(results, Is.Empty, "고르기 전에는 [삭제]가 없다");

            ui.Ask("나");
            Assert.That(results, Is.Empty, "한 번 더 확인받는다");
            Assert.That(ui.Asked, Is.EqualTo("나"));

            ui.Accept();
            ui.Back();
            Assert.That(results, Is.EqualTo(new[] { "나" }), "답은 한 번뿐이다");
            Assert.That(Run.CountOf("나"), Is.EqualTo(1), "창은 고르기만 한다");
        }

        [Test]
        public void Window_CancelFromTheList_GivesNull()
        {
            Run.AddSkill(Skill("가"));

            var results = new List<string>();
            SkillRemoveWindow.Open(results.Add);
            SkillRemoveWindow.Current.Back();

            Assert.That(results, Is.EqualTo(new string[] { null }));
        }

        [Test]
        public void EventChoice_IsLockedOnlyWithoutSkills()
        {
            var run = new RunProgression();
            var remove = new RunEventChoice { removeSkill = true };
            var fight = new RunEventChoice { removeSkill = true, fight = true };

            Assert.That(RunEventRules.LacksSkillToRemove(in remove, run), Is.True);
            Assert.That(RunEventRules.LacksSkillToRemove(in fight, run), Is.False, "이긴 뒤에 지운다");
            Assert.That(RunEventRules.LacksSkillToRemove(new RunEventChoice(), run), Is.False);

            run.AddSkill(Skill("가"));
            Assert.That(RunEventRules.LacksSkillToRemove(in remove, run), Is.False);
            Assert.That(RunEventRules.Summary(in remove), Is.EqualTo("스킬 1개 삭제"));
        }

        private SkillData Skill(string label)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.skillName = label;
            made.Add(s);
            return s;
        }
    }
}
