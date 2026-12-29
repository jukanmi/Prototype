using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Prototype.Tests
{
    /// <summary>
    /// <see cref="RunWallet"/> · <see cref="RunRelics"/> · <see cref="RunScrolls"/> 단독 동작과
    /// <see cref="RunProgression"/> 루트 조율을 검증한다.
    /// </summary>
    public class RunSubStoreTests
    {
        private readonly List<Object> assets = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < assets.Count; i++) Object.DestroyImmediate(assets[i]);
            assets.Clear();
        }

        // ── RunWallet ────────────────────────────────────

        [Test]
        public void Wallet_AddAndSpend_UpdatesGoldAndNotifies()
        {
            var wallet = new RunWallet();
            int changes = 0;
            wallet.OnChanged += () => changes++;

            wallet.Add(40);
            Assert.That(wallet.Gold, Is.EqualTo(40));
            Assert.That(changes, Is.EqualTo(1));

            Assert.That(wallet.TrySpend(15), Is.True);
            Assert.That(wallet.Gold, Is.EqualTo(25));
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void Wallet_RejectsNegativeAndOverSpend_ZeroSucceedsSilently()
        {
            var wallet = new RunWallet();
            wallet.Add(20);

            int changes = 0;
            wallet.OnChanged += () => changes++;

            wallet.Add(0);
            wallet.Add(-10);
            Assert.That(wallet.Gold, Is.EqualTo(20));

            Assert.That(wallet.TrySpend(-5), Is.False);
            Assert.That(wallet.TrySpend(25), Is.False);
            Assert.That(wallet.TrySpend(0), Is.True);
            Assert.That(wallet.Gold, Is.EqualTo(20));
            Assert.That(changes, Is.Zero, "실제 잔액 변화가 없으면 알림이 울리지 않는다.");
        }

        [Test]
        public void Wallet_Clear_ResetsGoldToZero()
        {
            var wallet = new RunWallet();
            wallet.Add(75);
            int changes = 0;
            wallet.OnChanged += () => changes++;

            wallet.Clear();

            Assert.That(wallet.Gold, Is.Zero);
            Assert.That(changes, Is.EqualTo(1));
        }

        // ── RunRelics ────────────────────────────────────

        [Test]
        public void Relics_AddAndReplace_RespectsCapAndExposesIReadOnlyList()
        {
            var relics = new RunRelics();
            RelicData a = Relic("A", stackable: false);
            RelicData b = Relic("B", stackable: false);
            RelicData c = Relic("C", stackable: false);

            Assert.That(relics.Add(a, maxHeld: 2), Is.True);
            Assert.That(relics.Add(a, maxHeld: 2), Is.False, "중복 불가 유물은 두 번 못 든다");
            Assert.That(relics.Add(b, maxHeld: 2), Is.True);
            Assert.That(relics.Add(c, maxHeld: 2), Is.False, "보유 한도를 넘기면 거절된다");

            Assert.That(relics.Replace(0, c), Is.True);

            IReadOnlyList<RelicData> asList = relics;
            Assert.That(asList.Count, Is.EqualTo(2));
            Assert.That(asList[0], Is.SameAs(c));
            Assert.That(asList[1], Is.SameAs(b));
        }

        [Test]
        public void Relics_Clear_EmptiesHeldAndNotifies()
        {
            var relics = new RunRelics();
            relics.Add(Relic("A"));
            int changes = 0;
            relics.OnChanged += () => changes++;

            relics.Clear();

            Assert.That(relics.Held, Is.Empty);
            Assert.That(changes, Is.EqualTo(1));
        }

        // ── RunScrolls ───────────────────────────────────

        [Test]
        public void Scrolls_WithoutGoldCallback_FiresGoldScrollSafely()
        {
            var scrolls = new RunScrolls();
            ScrollData goldScroll = Scroll("금화", ScrollTrigger.Shop, ScrollStat.Gold, 30f);
            scrolls.Add(goldScroll);

            List<ScrollData> fired = null;
            Assert.DoesNotThrow(() => fired = scrolls.Fire(ScrollTrigger.Shop));
            Assert.That(fired, Is.EqualTo(new[] { goldScroll }));
            Assert.That(scrolls.Held, Is.Empty);
        }

        [Test]
        public void Scrolls_WithGoldCallback_GrantsGoldAndTracksBonusMaxHealth()
        {
            int credited = 0;
            var scrolls = new RunScrolls(amount => credited += amount);
            ScrollData s = Scroll("축복", ScrollTrigger.Rest, ScrollStat.Gold, 25f);
            s.effects.Add(new ScrollEffect { stat = ScrollStat.MaxHealth, value = 12f });
            scrolls.Add(s);

            scrolls.Fire(ScrollTrigger.Rest);

            Assert.That(credited, Is.EqualTo(25));
            Assert.That(scrolls.BonusMaxHealth, Is.EqualTo(12f).Within(0.0001f));
        }

        [Test]
        public void Scrolls_BeginBattle_UsesBonusCountWithoutRelicDependency()
        {
            var scrolls = new RunScrolls();
            ScrollData a = Scroll("가속", ScrollTrigger.BattleStart, ScrollStat.AttackSpeed, 0.2f);
            ScrollData b = Scroll("힘", ScrollTrigger.BattleStart, ScrollStat.AttackPower, 0.3f);

            List<ScrollData> fired = scrolls.BeginBattle(new[] { a, b }, bonusCount: 1, () => 0f);

            Assert.That(fired.Count, Is.EqualTo(1));
            Assert.That(scrolls.Active.Count, Is.EqualTo(1));
            Assert.That(scrolls.Held, Is.Empty, "무료 발동은 보유 스크롤을 건드리지 않는다");
        }

        [Test]
        public void Scrolls_MarkRestoreAndClear_KeepEntrySnapshotClean()
        {
            var scrolls = new RunScrolls();
            ScrollData s = Scroll("체력", ScrollTrigger.Rest, ScrollStat.MaxHealth, 15f);
            scrolls.Add(s);
            scrolls.Mark();

            scrolls.Fire(ScrollTrigger.Rest);
            Assert.That(scrolls.Held, Is.Empty);
            Assert.That(scrolls.BonusMaxHealth, Is.EqualTo(15f));

            scrolls.Restore();
            Assert.That(scrolls.Held, Is.EqualTo(new[] { s }));
            Assert.That(scrolls.BonusMaxHealth, Is.Zero);

            scrolls.Clear();
            scrolls.Restore();
            Assert.That(scrolls.Held, Is.Empty, "Clear는 이전 스냅샷까지 비워야 한다");
        }

        // ── RunProgression 교차 조율 ─────────────────────

        [Test]
        public void RunProgression_GoldScroll_CreditsWalletThroughRoot()
        {
            var run = new RunProgression();
            ScrollData s = Scroll("상인", ScrollTrigger.Shop, ScrollStat.Gold, 45f);
            run.Scrolls.Add(s);

            run.Scrolls.Fire(ScrollTrigger.Shop);

            Assert.That(run.Wallet.Gold, Is.EqualTo(45));
            Assert.That(run.Gold, Is.EqualTo(45));
        }

        [Test]
        public void RunProgression_Reset_FiresEventsOnceAndClearsAllSubStores()
        {
            var run = new RunProgression();
            run.AddGold(50);
            run.AddRelic(Relic("유물"));
            run.AddScroll(Scroll("스크롤", ScrollTrigger.Rest, ScrollStat.MaxHealth, 10f));
            run.SetRevives(2);
            run.MarkScrolls();

            int changed = 0, relicChanged = 0, scrollChanged = 0;
            run.OnChanged += () => changed++;
            run.OnRelicsChanged += () => relicChanged++;
            run.OnScrollsChanged += () => scrollChanged++;

            run.Reset();

            Assert.That(run.Wallet.Gold, Is.Zero);
            Assert.That(run.Relics.Held, Is.Empty);
            Assert.That(run.Scrolls.Held, Is.Empty);
            Assert.That(run.Revives, Is.Zero);
            Assert.That(relicChanged, Is.EqualTo(1));
            Assert.That(scrollChanged, Is.EqualTo(1));
            Assert.That(changed, Is.EqualTo(1));

            run.RestoreScrolls();
            Assert.That(run.Scrolls.Held, Is.Empty);
            Assert.That(run.Revives, Is.Zero);
        }

        private RelicData Relic(string label, bool stackable = false)
        {
            var r = ScriptableObject.CreateInstance<RelicData>();
            r.relicName = label;
            r.stackable = stackable;
            assets.Add(r);
            return r;
        }

        private ScrollData Scroll(string label, ScrollTrigger trigger, ScrollStat stat, float value)
        {
            var s = ScriptableObject.CreateInstance<ScrollData>();
            s.scrollName = label;
            s.trigger = trigger;
            s.effects.Add(new ScrollEffect { stat = stat, value = value });
            assets.Add(s);
            return s;
        }
    }
}
