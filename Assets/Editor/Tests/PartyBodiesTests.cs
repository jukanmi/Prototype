using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>몸 → 기록. 전투 칸과 비전투 칸이 같은 길(<see cref="PartyBodies"/>)을 쓴다.</summary>
    public class PartyBodiesTests
    {
        private GameObject body;
        private IRunHost before;

        private sealed class Host : IRunHost
        {
            public RunProgression Run { get; } = new RunProgression();
            public SkillStartupMode SkillStartupMode => SkillStartupMode.Party;
            public PartyLoadout Loadout => null;
        }

        [SetUp]
        public void SetUp()
        {
            before = RunHost.Current;
            RunHost.Current = new Host();
            body = new GameObject("Hero");
            body.AddComponent<Player>();
        }

        [TearDown]
        public void TearDown()
        {
            RunHost.Current = before;
            Object.DestroyImmediate(body);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Capture_FindsHero_EvenWhenTurnedOff(bool active)
        {
            body.SetActive(active);

            PartyBodies.Capture();

            Assert.That(RunProgression.Current.Party.HasSnapshot, Is.True);
        }
    }

    /// <summary>두뇌의 성격. EnemyControl · ScrollWatcher가 타입 대신 이 답을 본다.</summary>
    public class EnemyBrainTraitTests
    {
        [TestCase(typeof(StandardBrainAsset), false, true, true)]
        [TestCase(typeof(BossBrainAsset), true, true, false)]
        [TestCase(typeof(DummyBrainAsset), false, false, false)]
        public void Traits(System.Type type, bool boss, bool attacks, bool patrols)
        {
            var brain = (EnemyBrainAsset)ScriptableObject.CreateInstance(type);

            Assert.That(brain.IsBoss, Is.EqualTo(boss));
            Assert.That(brain.Attacks, Is.EqualTo(attacks));
            Assert.That(brain.Patrols, Is.EqualTo(patrols));

            Object.DestroyImmediate(brain);
        }
    }
}
