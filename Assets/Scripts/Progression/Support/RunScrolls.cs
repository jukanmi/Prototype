using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 한 런의 스크롤 보유 · 발동 · 진입 스냅샷 상태. <see cref="RunProgression"/>이 소유하며, 씬을 넘어 살아남는다.
    ///
    /// <see cref="IReadOnlyList{T}"/>는 대기 중인 보유 목록(<see cref="Held"/>)을 그대로 노출해
    /// 기존 읽기 호출(<c>run.Scrolls</c>)을 수정 없이 유지한다.
    /// </summary>
    public sealed class RunScrolls : IReadOnlyList<ScrollData>
    {
        private readonly Action<int> grantGold;
        private readonly List<ScrollData> held = new List<ScrollData>();
        private readonly List<ActiveScroll> active = new List<ActiveScroll>();

        private List<ScrollData> heldAtEntry = new List<ScrollData>();
        private float maxHealthAtEntry;

        /// <param name="grantGold">골드 스크롤(<see cref="ScrollStat.Gold"/>) 발동 시 지급할 창구. 비우면 골드 지급은 건너뛴다.</param>
        public RunScrolls(Action<int> grantGold = null)
        {
            this.grantGold = grantGold;
        }

        /// <summary>버프칸에서 기다리는 스크롤. 얻은 순서대로이고, 겹치면 개수만큼 들어 있다.</summary>
        public IReadOnlyList<ScrollData> Held => held;

        /// <summary>쓰여서 지금 효과가 도는 스크롤. 같은 종류는 한 번에 하나뿐이다.</summary>
        public IReadOnlyList<ActiveScroll> Active => active;

        /// <summary>스크롤이 주인공에게 얹은 최대 체력(양).</summary>
        public float BonusMaxHealth { get; private set; }

        public int Count => held.Count;

        public ScrollData this[int index] => held[index];

        /// <summary>기다리는 스크롤이나 도는 효과가 바뀌면 발화. 서 있는 몸이 스탯을 다시 계산한다(<c>PartyAssembler</c>).</summary>
        public event Action OnChanged;

        /// <summary>방금 쓰인 스크롤. 화면의 "발동!" 글이 받는다.</summary>
        public event Action<IReadOnlyList<ScrollData>> OnFired;

        public void Add(ScrollData scroll)
        {
            if (scroll == null) return;

            held.Add(scroll);
            OnChanged?.Invoke();
        }

        /// <summary>
        /// 이 조건의 스크롤을 <b>종류마다 하나씩</b> 쓰고, 쓴 것을 돌려준다. 이미 효과가 도는 종류는 아낀다.
        /// 골드 · 최대 체력은 여기서 들어가고, 회복 · 부활은 몸을 아는 쪽이 돌려받은 목록으로 한다.
        /// </summary>
        /// <param name="limit">최대 몇 종류까지. 부활처럼 하나면 되는 조건이 1을 준다.</param>
        /// <param name="when">더 따질 조건. 비우면 전부.</param>
        public List<ScrollData> Fire(ScrollTrigger trigger, int limit = int.MaxValue, Predicate<ScrollData> when = null)
        {
            List<ScrollData> fired = Take(trigger, limit, when);
            ApplyFired(fired);
            return fired;
        }

        /// <summary>
        /// 전투가 시작됐다. 기다리던 전투 시작 스크롤을 쓰고, <paramref name="bonusCount"/>만큼 무작위로 더 쓴다(보유분은 안 줄어든다).
        /// 지난 전투의 효과는 먼저 지운다 — 같은 칸을 재시작할 때마다 쌓이지 않게.
        /// </summary>
        /// <param name="bonusCount">유물 등으로 무료 발동할 전투 시작 스크롤 개수.</param>
        /// <param name="roll">[0, 1) 난수.</param>
        public List<ScrollData> BeginBattle(IReadOnlyList<ScrollData> pool, int bonusCount, Func<float> roll)
        {
            EndBattle();

            List<ScrollData> fired = Take(ScrollTrigger.BattleStart, int.MaxValue, null);
            fired.AddRange(ScrollCatalog.PickBattleStart(pool, bonusCount, fired, roll));

            ApplyFired(fired);
            return fired;
        }

        /// <summary>도는 효과를 전부 끝낸다. 칸을 끝낼 때 <c>GameManager</c>가 부른다.</summary>
        public void EndBattle()
        {
            if (active.Count == 0) return;

            active.Clear();
            OnChanged?.Invoke();
        }

        /// <summary>효과 시간이 흐른다.</summary>
        public void Tick(float dt)
        {
            if (dt > 0f && active.RemoveAll(a => a.Tick(dt)) > 0) OnChanged?.Invoke();
        }

        /// <summary>도는 스크롤이 그 효과에 거는 합. 없으면 0.</summary>
        public float Total(ScrollStat stat)
        {
            float sum = 0f;
            for (int i = 0; i < active.Count; i++) sum += active[i].Data.Sum(stat);
            return sum;
        }

        /// <summary>칸에 들어간다. 스크롤과 최대 체력 보너스를 적어 둔다. 패배 재시작 시 <see cref="Restore"/>가 되돌린다.</summary>
        public void Mark()
        {
            heldAtEntry = new List<ScrollData>(held);
            maxHealthAtEntry = BonusMaxHealth;
        }

        /// <summary>칸을 처음부터 다시 한다 — 스크롤과 최대 체력 보너스를 들어올 때로 되돌린다.</summary>
        public void Restore()
        {
            held.Clear();
            held.AddRange(heldAtEntry);
            BonusMaxHealth = maxHealthAtEntry;
            active.Clear();
            OnChanged?.Invoke();
        }

        /// <summary>새 런 초기화. 스냅샷도 빈 상태로 덮어 지난 런의 스크롤이 되살아나지 않게 한다.</summary>
        public void Clear()
        {
            held.Clear();
            active.Clear();
            BonusMaxHealth = 0f;
            Mark();
            OnChanged?.Invoke();
        }

        /// <summary>보유분에서 종류마다 하나씩 뺀다. 알리지는 않는다 — <see cref="ApplyFired"/>가 한다.</summary>
        private List<ScrollData> Take(ScrollTrigger trigger, int limit, Predicate<ScrollData> when)
        {
            var taken = new List<ScrollData>();
            foreach (ScrollData s in held)
            {
                if (taken.Count >= limit) break;
                if (s.trigger != trigger || taken.Contains(s) || active.Exists(a => a.Data == s)) continue;
                if (when == null || when(s)) taken.Add(s);
            }

            foreach (ScrollData s in taken) held.Remove(s);
            return taken;
        }

        private void ApplyFired(List<ScrollData> fired)
        {
            if (fired.Count == 0) return;

            foreach (ScrollData s in fired)
            {
                if (s.Lingers) active.Add(new ActiveScroll(s));

                int gold = Mathf.RoundToInt(s.Sum(ScrollStat.Gold));
                if (gold > 0) grantGold?.Invoke(gold);
                BonusMaxHealth += s.Sum(ScrollStat.MaxHealth);
            }

            OnChanged?.Invoke();
            OnFired?.Invoke(fired);
        }

        public IEnumerator<ScrollData> GetEnumerator() => held.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => held.GetEnumerator();
    }
}
