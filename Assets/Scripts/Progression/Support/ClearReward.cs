using System;
using System.Collections.Generic;

namespace Prototype
{
    /// <summary>전투 노드 클리어 보상 판정 결과. 바닥 드랍과 자동 습득 연출이 이 결과를 읽는다.</summary>
    public readonly struct ClearRewardResult
    {
        public int Gold { get; }
        public int SkillChoices { get; }
        public bool Elite { get; }
        public int FoodCount { get; }
        public float FoodHealRatio { get; }
        public ScrollData Scroll { get; }
        public RelicData Relic { get; }
        public bool RelicAutoTaken { get; }

        /// <summary>보유 한도가 차서 바닥에 놓아야 하는 유물. 바로 들어갔거나 유물이 없으면 null.</summary>
        public RelicData DroppedRelic => RelicAutoTaken ? null : Relic;

        public bool IsEmpty => Gold <= 0 && SkillChoices <= 0 && FoodCount <= 0 && Scroll == null && Relic == null;

        public ClearRewardResult(int gold, int skillChoices, bool elite,
                                 int foodCount, float foodHealRatio,
                                 ScrollData scroll, RelicData relic, bool relicAutoTaken)
        {
            Gold = gold;
            SkillChoices = skillChoices;
            Elite = elite;
            FoodCount = foodCount;
            FoodHealRatio = foodHealRatio;
            Scroll = scroll;
            Relic = relic;
            RelicAutoTaken = relicAutoTaken;
        }
    }

    /// <summary>
    /// 전투 노드 클리어 보상 결정 규칙. 순수 함수라 씬 없이 검증한다(<c>ClearRewardTests</c>).
    /// 유물은 보유 한도에 여유가 있으면 바로 <see cref="RunProgression"/>에 넣고, 한도가 찼을 때만 바닥 드랍으로 넘긴다.
    /// </summary>
    public static class ClearReward
    {
        public static ClearRewardResult Resolve(NodeReward reward, MapNodeKind kind, RunProgression run,
                                                IReadOnlyList<ScrollData> scrollPool,
                                                Func<MapNodeKind, RelicData> rollRelic,
                                                int maxRelics, Func<float> roll)
        {
            if (reward == null) return default;

            bool elite = kind == MapNodeKind.Elite;
            int foodCount = reward.food != null && roll != null ? FoodRules.DropCount(reward.food, roll()) : 0;
            float foodHealRatio = reward.food != null ? reward.food.healRatio : 0f;

            ScrollData scroll = scrollPool != null && roll != null
                ? ScrollDropRules.Roll(reward.scrollChance, scrollPool, roll(), roll())
                : null;

            RelicData relic = reward.relic && rollRelic != null ? rollRelic(kind) : null;
            bool taken = relic != null && run != null && run.AddRelic(relic, maxRelics);

            return new ClearRewardResult(reward.gold, reward.skillChoices, elite,
                                         foodCount, foodHealRatio, scroll, relic, taken);
        }
    }
}
