using System;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 스테이지 하나 — 지도, 노드 종류별 클리어 보상, 상점, 휴식. 스테이지마다 에셋을 하나씩 만든다.
    /// <c>GameManager</c>가 지금 도는 스테이지를 든다. 전투 방 하나(<c>Stage_01</c> 씬, <c>StageRoom</c>)와는 다른 말이다.
    ///
    /// 보상은 스테이지와 노드 종류로만 정해진다. 같은 스테이지의 같은 종류는 보상이 모두 같다.
    /// </summary>
    [CreateAssetMenu(fileName = "RunStage_", menuName = "Prototype/런 스테이지", order = 39)]
    public class RunStageData : ScriptableObject
    {
        [Tooltip("이 스테이지의 지도 레시피.")]
        public RunMapRecipe map;

        [Tooltip("노드 종류마다 한 줄. 줄이 없는 종류는 클리어 보상이 없다.\n\n" +
                 "지도의 마지막 노드(보스)는 런이 끝나므로 줄이 있어도 보상이 안 떨어진다.")]
        public NodeReward[] rewards = new NodeReward[0];

        public ShopData shop = new ShopData();

        public RestData rest = new RestData();

        /// <summary>그 종류의 전투 노드를 깼을 때 받는 보상. 줄이 없으면 null.</summary>
        public NodeReward RewardOf(MapNodeKind kind) => Array.Find(rewards, r => r.kind == kind);
    }

    /// <summary>한 노드 종류의 클리어 보상.</summary>
    [Serializable]
    public class NodeReward
    {
        public MapNodeKind kind;

        [Min(0)] public int gold;

        [Tooltip("스킬 상자를 열면 나오는 스킬 개수. 그중 하나를 고른다. 0이면 상자가 없다.")]
        [Min(0)] public int skillChoices;

        [Tooltip("유물을 하나 주는가.")]
        public bool relic;

        [Tooltip("스크롤 1개가 떨어질 확률(0~1).")]
        [Range(0f, 1f)] public float scrollChance;

        public FoodDropTable food = new FoodDropTable();
    }

    /// <summary>상점이 파는 것의 값과 재고. 값은 모두 할인 전이다(<see cref="ShopStock.PriceNow"/>).</summary>
    [Serializable]
    public class ShopData
    {
        [Tooltip("스킬 하나의 값(골드).")]
        [Min(0)] public int skillPrice = 50;

        [Tooltip("파는 스킬 개수. 상점 창에는 4개까지 들어간다.")]
        [Range(0, 4)] public int skillStock = 3;

        [Tooltip("음식 한 개의 값(골드).")]
        [Min(0)] public int foodPrice = 30;

        [Tooltip("음식을 사는 즉시 파티 전원이 회복하는 체력(최대 체력 대비 비율).")]
        [Range(0f, 1f)] public float foodHealRatio = 0.25f;

        [Tooltip("한 번 방문에 살 수 있는 음식 개수. 0이면 음식을 안 판다.")]
        [Min(0)] public int foodStock = 1;

        [Tooltip("스킬 하나를 지우는 값(골드).")]
        [Min(0)] public int removePrice = 70;

        [Tooltip("한 번 방문에 지울 수 있는 횟수. 0이면 스킬 삭제가 없다. 임시값.")]
        [Min(0)] public int removeStock = 1;
    }

    /// <summary>휴식 노드.</summary>
    [Serializable]
    public class RestData
    {
        [Tooltip("모닥불에서 한 번 쉬면 파티 전원이 회복하는 체력(최대 체력 대비 비율).\n\n" +
                 "유산 제단의 휴식 회복량 강화가 여기에 더해진다.")]
        [Range(0f, 1f)] public float healRatio = 0.3f;
    }

    /// <summary>추가로 더 떨어지는 음식 한 줄 — 이 확률로 이만큼 더.</summary>
    [Serializable]
    public struct FoodBonus
    {
        [Tooltip("이 줄이 뽑힐 확률(0~1).")]
        [Range(0f, 1f)] public float chance;

        [Tooltip("뽑히면 확정 개수에 더하는 개수.")]
        [Min(0)] public int extra;
    }

    /// <summary>
    /// 전투 노드 클리어 때 떨어지는 음식 — 개수 표와 하나당 회복량. <see cref="NodeReward"/>가 노드 종류마다 하나씩 든다.
    /// </summary>
    [Serializable]
    public class FoodDropTable
    {
        [Tooltip("확정으로 떨어지는 개수.")]
        [Min(0)] public int guaranteed = 1;

        [Tooltip("추가 개수. 한 번 굴린 값으로 위에서부터 차례로 확률을 쌓아 하나만 고른다(겹치지 않는다).\n" +
                 "기본: 25% 1개 더 · 10% 2개 더 · 나머지 65%는 확정분만.")]
        public FoodBonus[] bonuses =
        {
            new FoodBonus { chance = 0.25f, extra = 1 },
            new FoodBonus { chance = 0.10f, extra = 2 },
        };

        [Tooltip("하나 먹으면 파티 전원이 회복하는 체력(최대 체력 대비 비율). 모닥불과 같은 방식이다.")]
        [Range(0f, 1f)] public float healRatio = 0.2f;
    }
}
