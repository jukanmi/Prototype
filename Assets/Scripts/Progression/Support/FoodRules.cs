using UnityEngine;

namespace Prototype
{
    /// <summary>떨어질 음식 개수. 순수 함수라 씬 없이 검증한다(<c>FoodRulesTests</c>).</summary>
    public static class FoodRules
    {
        /// <param name="roll">[0, 1) 사이 난수 하나.</param>
        public static int DropCount(FoodDropTable table, float roll)
        {
            if (table == null) return 0;

            int count = Mathf.Max(0, table.guaranteed);
            if (table.bonuses == null) return count;

            float acc = 0f;
            foreach (FoodBonus b in table.bonuses)
            {
                acc += Mathf.Max(0f, b.chance);
                if (roll < acc) return count + Mathf.Max(0, b.extra);
            }

            return count;
        }
    }
}
