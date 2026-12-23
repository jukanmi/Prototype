using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 전투 칸 클리어 때 스크롤이 떨어질 확률. <see cref="BattleSceneController"/>의 인스펙터에서 조절한다.
    /// 값은 임시다 — 명세에 확률이 없다.
    /// </summary>
    [Serializable]
    public class ScrollDropTable
    {
        [Tooltip("일반 전투를 깼을 때 스크롤 1개가 떨어질 확률(0~1).")]
        [Range(0f, 1f)] public float chance = 0.35f;

        [Tooltip("정예를 깼을 때의 확률(0~1).")]
        [Range(0f, 1f)] public float eliteChance = 0.6f;
    }

    /// <summary>떨어질 스크롤 뽑기. 순수 함수라 씬 없이 검증한다(<c>ScrollDropTests</c>).</summary>
    public static class ScrollDropRules
    {
        /// <summary>떨어질 스크롤 하나. 확률에 안 걸렸거나 표가 비었으면 null. 종류는 고르게 나온다.</summary>
        /// <param name="chanceRoll">[0, 1) 난수 — 나오는가.</param>
        /// <param name="pickRoll">[0, 1) 난수 — 어느 것인가.</param>
        public static ScrollData Roll(ScrollDropTable table, bool elite, IReadOnlyList<ScrollData> pool,
                                      float chanceRoll, float pickRoll)
        {
            if (table == null || pool.Count == 0) return null;
            if (chanceRoll >= (elite ? table.eliteChance : table.chance)) return null;

            return pool[Mathf.Clamp((int)(pickRoll * pool.Count), 0, pool.Count - 1)];
        }
    }
}
