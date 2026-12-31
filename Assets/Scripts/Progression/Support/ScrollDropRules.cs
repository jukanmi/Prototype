using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>떨어질 스크롤 뽑기. 순수 함수라 씬 없이 검증한다(<c>ScrollDropTests</c>).</summary>
    public static class ScrollDropRules
    {
        /// <summary>떨어질 스크롤 하나. 확률에 안 걸렸거나 뽑을 스크롤이 없으면 null. 종류는 고르게 나온다.</summary>
        /// <param name="chance">떨어질 확률(<see cref="NodeReward.scrollChance"/>).</param>
        /// <param name="chanceRoll">[0, 1) 난수 — 나오는가.</param>
        /// <param name="pickRoll">[0, 1) 난수 — 어느 것인가.</param>
        public static ScrollData Roll(float chance, IReadOnlyList<ScrollData> pool,
                                      float chanceRoll, float pickRoll)
        {
            if (pool == null || pool.Count == 0 || chanceRoll >= chance) return null;

            return pool[Mathf.Clamp((int)(pickRoll * pool.Count), 0, pool.Count - 1)];
        }
    }
}
