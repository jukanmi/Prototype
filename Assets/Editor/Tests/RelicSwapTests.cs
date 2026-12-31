using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>유물 교체(UC17) — 바꾸는 규칙 · 미리보기 글 · 창의 결정.</summary>
    public class RelicSwapTests
    {
        private readonly List<Object> made = new List<Object>();

        [SetUp]
        public void SetUp() => RunProgression.Current.Reset();

        [TearDown]
        public void TearDown()
        {
            if (RelicSwapWindow.Current != null) Object.DestroyImmediate(RelicSwapWindow.Current.gameObject);
            PlayerInputController.SetSuspended(false);
            RunProgression.Current.Reset();

            foreach (Object o in made) Object.DestroyImmediate(o);
            made.Clear();
        }

        [Test]
        public void Replace_KeepsTheSeat_AndTellsBodies()
        {
            var run = new RunProgression();
            RelicData a = Relic("가"), b = Relic("나"), c = Relic("다");
            run.AddRelic(a);
            run.AddRelic(b);

            int told = 0;
            run.OnRelicsChanged += () => told++;

            Assert.That(run.ReplaceRelic(0, c), Is.True);
            Assert.That(run.Relics, Is.EqualTo(new[] { c, b }));
            Assert.That(told, Is.EqualTo(1));
        }

        [Test]
        public void Replace_RefusesDuplicate_AndBadSeat()
        {
            var run = new RunProgression();
            RelicData a = Relic("가"), b = Relic("나");
            run.AddRelic(a);
            run.AddRelic(b);

            Assert.That(run.ReplaceRelic(0, b), Is.False, "남는 유물과 겹친다");
            Assert.That(run.ReplaceRelic(2, Relic("다")), Is.False);
            Assert.That(run.ReplaceRelic(-1, Relic("다")), Is.False);
            Assert.That(run.Relics, Is.EqualTo(new[] { a, b }));
        }

        [Test]
        public void Changes_ListOnlyWhatDiffers()
        {
            RelicData hp = Relic("체력", RelicStat.MaxHealth, 0.1f), hp2 = Relic("체력2", RelicStat.MaxHealth, 0.1f);
            RelicData speed = Relic("속도", RelicStat.MoveSpeed, 0.2f);

            List<string> lines = RelicText.Changes(new[] { hp }, new[] { speed });
            Assert.That(lines.Count, Is.EqualTo(2));
            Assert.That(lines[0], Does.StartWith("최대 체력  +10%").And.Contain(">0%<"));
            Assert.That(lines[1], Does.StartWith("이동 속도  0%").And.Contain(">+20%<"));

            Assert.That(RelicText.Changes(new[] { hp }, new[] { hp2 }), Is.Empty);
        }

        [Test]
        public void Window_NeedsTwoPresses_ToReplace()
        {
            RelicData a = Relic("가"), b = Relic("나"), c = Relic("다");
            RunProgression.Current.AddRelic(a);
            RunProgression.Current.AddRelic(b);

            var results = new List<RelicSwapResult>();
            RelicSwapWindow.Open(c, results.Add);
            RelicSwapWindow ui = RelicSwapWindow.Current;
            Assert.That(ui.RowCount, Is.EqualTo(2));

            ui.Confirm();
            Assert.That(results, Is.Empty, "고르기 전에는 안 바뀐다");

            ui.Pick(1);
            Assert.That(results, Is.Empty);
            Assert.That(RunProgression.Current.Relics, Is.EqualTo(new[] { a, b }));

            ui.Pick(1);
            ui.Decline();
            Assert.That(results, Is.EqualTo(new[] { RelicSwapResult.Replaced }), "결정은 한 번뿐이다");
            Assert.That(RunProgression.Current.Relics, Is.EqualTo(new[] { a, c }));
        }

        [Test]
        public void Window_Decline_KeepsEverything()
        {
            RelicData a = Relic("가");
            RunProgression.Current.AddRelic(a);

            RelicSwapResult? result = null;
            RelicSwapWindow.Open(Relic("나"), r => result = r);
            RelicSwapWindow.Current.Decline();

            Assert.That(result, Is.EqualTo(RelicSwapResult.Declined));
            Assert.That(RunProgression.Current.Relics, Is.EqualTo(new[] { a }));
        }

        private RelicData Relic(string label, RelicStat stat = RelicStat.AttackPower, float percent = 0.1f)
        {
            var r = ScriptableObject.CreateInstance<RelicData>();
            r.relicName = label;
            r.bonuses.Add(new RelicBonus { stat = stat, percent = percent });
            made.Add(r);
            return r;
        }
    }
}
