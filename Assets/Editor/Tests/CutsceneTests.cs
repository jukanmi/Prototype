using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>컷신을 고르는 규칙과 저작된 에셋. 화면은 플레이해야 돌아 여기서 못 본다.</summary>
    public class CutsceneTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        private CutsceneData Make(string name, CutsceneMoment moment = CutsceneMoment.NodeEnter)
        {
            var c = ScriptableObject.CreateInstance<CutsceneData>();
            spawned.Add(c);
            c.name = name;
            c.moment = moment;
            c.pages.Add(new CutsceneData.Page { text = "글" });
            return c;
        }

        private static string[] Pick(IEnumerable<CutsceneData> all, int floor = 1, MapNodeKind kind = MapNodeKind.Battle,
                                     string run = null, string ever = null)
            => CutsceneRules.Pick(all, CutsceneMoment.NodeEnter, floor, kind, id => id == run, id => id == ever)
                            .Select(c => c.name).ToArray();

        [Test]
        public void Pick_FiltersByMomentFloorAndKind()
        {
            CutsceneData any = Make("a"), third = Make("b"), boss = Make("c"), start = Make("d", CutsceneMoment.RunStart);
            third.floor = 3;
            boss.onlyKind = true;
            var all = new[] { any, third, boss, start };

            Assert.That(Pick(all), Is.EqualTo(new[] { "a" }));
            Assert.That(Pick(all, floor: 3), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(Pick(all, kind: MapNodeKind.Boss), Is.EqualTo(new[] { "a", "c" }));
        }

        [Test]
        public void Pick_OnceIsOnce_AndEveryRunComesBackNextRun()
        {
            CutsceneData c = Make("a");
            Assert.That(Pick(new[] { c }, ever: "a"), Is.Empty);

            c.everyRun = true;
            Assert.That(Pick(new[] { c }, ever: "a"), Is.EqualTo(new[] { "a" }));
            Assert.That(Pick(new[] { c }, run: "a"), Is.Empty, "지고 다시 해도 한 런에 한 번");
        }

        [Test]
        public void Pick_SkipsUnusedAndEmpty_AndSortsByOrder()
        {
            CutsceneData late = Make("a"), early = Make("b"), off = Make("c"), empty = Make("d");
            late.order = 2;
            early.order = 1;
            off.use = false;
            empty.pages.Clear();

            Assert.That(Pick(new[] { late, early, off, empty }), Is.EqualTo(new[] { "b", "a" }));
        }

        [Test]
        public void Reveal_KeepsTheWholeText_SoLinesDoNotJump()
        {
            Assert.That(CutsceneRules.Reveal("가나다", 1), Is.EqualTo("가<color=#00000000>나다</color>"));
            Assert.That(CutsceneRules.Reveal("가나다", 3), Is.EqualTo("가나다"));
            Assert.That(CutsceneRules.Reveal(null, 0), Is.Empty);
        }

        [Test]
        public void NewRun_ForgetsWhatWasSeenThisRun()
        {
            var run = new RunProgression();
            run.MarkCutscene("a");
            Assert.That(run.SawCutscene("a"), Is.True);

            run.Reset();
            Assert.That(run.SawCutscene("a"), Is.False);
        }

        [Test]
        public void EveryAuthoredCutscene_HasTextOnEveryPage()
        {
            foreach (CutsceneData c in Resources.LoadAll<CutsceneData>(Cutscenes.ResourceFolder))
            {
                Assert.That(c.pages, Is.Not.Empty, c.name);
                foreach (CutsceneData.Page p in c.pages)
                    Assert.That(string.IsNullOrWhiteSpace(p.text) && p.picture == null, Is.False, $"{c.name} — 빈 장이 있다");
            }
        }
    }
}
