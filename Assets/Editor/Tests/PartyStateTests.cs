using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 스테이지를 넘어가는 파티의 몸 상태. 동료는 죽지 않으므로 잔여 체력만 나른다.
    /// </summary>
    public class PartyStateTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned) Object.DestroyImmediate(o);
            spawned.Clear();
        }

        private PartyMemberData Member(string id)
        {
            var m = ScriptableObject.CreateInstance<PartyMemberData>();
            m.memberId = id;
            m.displayName = id;
            spawned.Add(m);
            return m;
        }

        // ── 기본값 ──────────────────────────────────────

        /// <summary>
        /// 기록이 없으면 만피다. 첫 스테이지가 이 상태이므로
        /// 여기서 null이나 0이 나오면 게임이 시작하자마자 이상해진다.
        /// </summary>
        [Test]
        public void NoRecord_IsFullHealth()
        {
            var state = new PartyState();
            PartyMemberData tan = Member("Tan");

            Assert.That(state.HpRatioOf(tan), Is.EqualTo(1f));
            Assert.That(state.HasSnapshot, Is.False);
        }

        [Test]
        public void NullMember_IsHandled()
        {
            var state = new PartyState();

            Assert.That(state.HpRatioOf(null), Is.EqualTo(1f));
            Assert.DoesNotThrow(() => state.Record(null, 0.5f));
        }

        // ── 체력 ────────────────────────────────────────

        [Test]
        public void Record_CarriesHealthRatio()
        {
            var state = new PartyState();
            PartyMemberData war = Member("War");

            state.Record(war, 0.42f);

            Assert.That(state.HpRatioOf(war), Is.EqualTo(0.42f).Within(0.0001f));
        }

        /// <summary>
        /// 동료를 0으로 복원하면 체력은 비었는데 <see cref="CombatState"/>는 살아 있는,
        /// 아무도 못 죽이는 몸이 된다. 최소값으로 물린다.
        /// </summary>
        [Test]
        public void Record_NeverDropsToZero()
        {
            var state = new PartyState();
            PartyMemberData arc = Member("Arc");

            state.Record(arc, 0f);

            Assert.That(state.HpRatioOf(arc), Is.GreaterThan(0f));
        }

        [Test]
        public void Record_ClampsAboveOne()
        {
            var state = new PartyState();
            PartyMemberData wiz = Member("Wiz");

            state.Record(wiz, 5f);

            Assert.That(state.HpRatioOf(wiz), Is.EqualTo(1f));
        }

        // ── 새 런 ───────────────────────────────────────

        /// <summary>
        /// <c>RunProgression.Reset</c>이 이걸 안 부르면 새 런이 지난 런의 깎인 체력을 물고 시작한다.
        /// </summary>
        [Test]
        public void Clear_WipesEverything()
        {
            var state = new PartyState();
            PartyMemberData tan = Member("Tan");

            state.Record(tan, 0.2f);
            state.Clear();

            Assert.That(state.HpRatioOf(tan), Is.EqualTo(1f));
            Assert.That(state.HeroHpRatio, Is.EqualTo(1f));
            Assert.That(state.HasSnapshot, Is.False);
        }

        [Test]
        public void RunProgression_Reset_ClearsPartyState()
        {
            var run = new RunProgression();
            PartyMemberData tan = Member("Tan");

            run.Party.Record(tan, 0.2f);
            run.Reset();

            Assert.That(run.Party.HpRatioOf(tan), Is.EqualTo(1f),
                "RunProgression.Reset 이 파티 상태를 안 비운다.");
        }
    }
}
