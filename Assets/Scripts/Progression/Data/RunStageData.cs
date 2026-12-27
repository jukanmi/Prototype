using System;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 스테이지 하나 — 지도, 노드 종류별 클리어 보상, 상점. 스테이지마다 에셋을 하나씩 만든다.
    /// <c>GameManager</c>가 지금 도는 스테이지를 든다. 전투 방 하나(<c>Stage_01</c> 씬, <c>StageRoom</c>)와는 다른 말이다.
    ///
    /// 보상은 스테이지, 노드 종류, 층으로 정해진다. 층마다 달라지지 않게 하려면 <see cref="NodeReward.goldPerFloor"/>를 0으로 둔다.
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

        /// <summary>그 종류의 전투 노드를 깼을 때 받는 보상. 줄이 없으면 null.</summary>
        public NodeReward RewardOf(MapNodeKind kind) => Array.Find(rewards, r => r.kind == kind);
    }

    /// <summary>한 노드 종류의 클리어 보상.</summary>
    [Serializable]
    public class NodeReward
    {
        public MapNodeKind kind;

        [Tooltip("1층에서 받는 골드.")]
        [Min(0)] public int gold;

        [Tooltip("한 층 올라갈 때마다 더 받는 골드. 0이면 층과 상관없이 같다.")]
        [Min(0)] public int goldPerFloor;

        [Tooltip("스킬 상자(셋 중 하나를 고른다)를 놓는가.")]
        public bool skillChest;

        [Tooltip("유물을 하나 주는가.")]
        public bool relic;

        [Tooltip("스크롤 1개가 떨어질 확률(0~1).")]
        [Range(0f, 1f)] public float scrollChance;

        public FoodDropTable food = new FoodDropTable();

        /// <summary>그 층에서 받는 골드. 층 번호는 1부터 세고, 1보다 작으면 1로 본다.</summary>
        public int GoldAt(int floorNumber) => gold + goldPerFloor * (Mathf.Max(1, floorNumber) - 1);
    }

    /// <summary>상점이 파는 것의 값과 재고. 값은 모두 할인 전이다(<see cref="GoldRules.PriceNow"/>).</summary>
    [Serializable]
    public class ShopData
    {
        [Tooltip("스킬 하나의 값(골드).")]
        [Min(0)] public int skillPrice = 50;

        [Tooltip("음식 한 개의 값(골드).")]
        [Min(0)] public int foodPrice = 30;

        [Tooltip("음식을 사는 즉시 파티 전원이 회복하는 체력(최대 체력 대비 비율).")]
        [Range(0f, 1f)] public float foodHealRatio = 0.25f;

        [Tooltip("한 번 방문에 살 수 있는 음식 개수. 0이면 음식을 안 판다.")]
        [Min(0)] public int foodStock = 1;

        [Tooltip("스킬 하나를 지우는 값(골드). 임시값.")]
        [Min(0)] public int removePrice = 50;

        [Tooltip("한 번 방문에 지울 수 있는 횟수. 0이면 스킬 삭제가 없다. 임시값.")]
        [Min(0)] public int removeStock = 1;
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
