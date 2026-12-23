using System;
using System.Collections.Generic;

namespace Prototype
{
    /// <summary>유물의 보유 · 합산 · 뽑기 규칙. 순수 함수라 씬 없이 검증한다.</summary>
    public static class RelicRules
    {
        /// <param name="maxHeld">보유 한도. 0이면 제한 없음.</param>
        public static bool CanHold(IReadOnlyList<RelicData> held, RelicData relic, int maxHeld)
        {
            if (relic == null) return false;
            if (maxHeld > 0 && held.Count >= maxHeld) return false;

            return relic.stackable || !Contains(held, relic);
        }

        /// <summary>
        /// <paramref name="index"/>번째를 새 유물로 바꾼 뒤의 보유 목록. 원래 목록은 안 건드린다 — 교체 창의 미리보기도 이걸 쓴다.
        /// 자리가 없거나 남는 유물과 겹치면 null.
        /// </summary>
        public static List<RelicData> Replaced(IReadOnlyList<RelicData> held, int index, RelicData relic)
        {
            if (index < 0 || index >= held.Count) return null;

            var after = new List<RelicData>(held);
            after.RemoveAt(index);
            if (!CanHold(after, relic, 0)) return null;

            after.Insert(index, relic);
            return after;
        }

        /// <summary>전투가 시작할 때마다 저절로 쓰는 무작위 스크롤 개수의 합.</summary>
        public static int TotalBattleStartScrolls(IReadOnlyList<RelicData> held)
        {
            int sum = 0;
            for (int i = 0; i < held.Count; i++) sum += held[i].battleStartScrolls;
            return sum;
        }

        /// <summary>보유 유물이 그 스탯에 거는 비율의 합. 0.2면 +20%. -100% 아래로는 안 내려간다.</summary>
        public static float TotalPercent(IReadOnlyList<RelicData> held, RelicStat stat)
        {
            float sum = 0f;
            for (int i = 0; i < held.Count; i++) sum += Sum(held[i].bonuses, stat);

            return Math.Max(-1f, sum);
        }

        private static float Sum(List<RelicBonus> bonuses, RelicStat stat)
        {
            float sum = 0f;
            foreach (RelicBonus b in bonuses)
                if (b.stat == stat) sum += b.percent;

            return sum;
        }

        /// <summary>
        /// 하나 뽑는다. <b>등급을 먼저, 그 등급 안에서 고르게</b> — 등급 확률이 그 등급의 유물 개수에 안 흔들린다.
        /// 못 가지는 유물은 후보에서 빠지고, 후보가 없는 등급도 빠진다. 아무것도 없으면 null.
        /// </summary>
        /// <param name="rarityRoll">[0, 1) 난수 — 등급.</param>
        /// <param name="pickRoll">[0, 1) 난수 — 등급 안에서.</param>
        public static RelicData Pick(IReadOnlyList<RelicData> pool, IReadOnlyList<RelicData> held, int maxHeld,
                                     Func<RelicRarity, float> weightOf, float rarityRoll, float pickRoll)
        {
            var byRarity = new SortedDictionary<RelicRarity, List<RelicData>>();
            float total = 0f;

            for (int i = 0; i < pool.Count; i++)
            {
                RelicData r = pool[i];
                if (!CanHold(held, r, maxHeld) || weightOf(r.rarity) <= 0f) continue;

                if (!byRarity.TryGetValue(r.rarity, out List<RelicData> list))
                {
                    byRarity[r.rarity] = list = new List<RelicData>();
                    total += weightOf(r.rarity);
                }

                if (!list.Contains(r)) list.Add(r);
            }

            List<RelicData> chosen = null;
            float at = rarityRoll * total;
            foreach (KeyValuePair<RelicRarity, List<RelicData>> kv in byRarity)
            {
                chosen = kv.Value;   // 반올림으로 끝을 넘겨도 마지막 등급이 남는다
                at -= weightOf(kv.Key);
                if (at < 0f) break;
            }

            return chosen?[Math.Min(chosen.Count - 1, (int)(pickRoll * chosen.Count))];
        }

        private static bool Contains(IReadOnlyList<RelicData> held, RelicData relic)
        {
            for (int i = 0; i < held.Count; i++)
                if (held[i] == relic) return true;

            return false;
        }
    }
}
