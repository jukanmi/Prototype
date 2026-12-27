using System;
using UnityEngine;

namespace Prototype
{
    /// <summary>영구 진행의 숫자. 계산은 <see cref="MetaRules"/>가 한다. 값은 모두 임시다.</summary>
    [CreateAssetMenu(fileName = "MetaBalance", menuName = "Prototype/Balance/Meta")]
    public class MetaBalance : BalanceAsset
    {
        [Header("기억 조각")]
        [Tooltip("끝낸 노드 하나당 받는 기억 조각.")]
        [Min(0)] [SerializeField] private int perNode = 10;

        [Tooltip("보스 층까지 끝냈을 때 더 받는 기억 조각.")]
        [Min(0)] [SerializeField] private int bossBonus = 50;

        [Tooltip("[처음부터]로 런을 버릴 때 받는 비율(%). 전액을 주면 \"나쁜 지도면 리셋\"이 공짜가 된다. 클리어, 패배, ESC 이탈은 100이다.")]
        [Range(0, 100)] [SerializeField] private int restartPercent = 50;

        [Tooltip("잠긴 동료 한 명을 고용하는 값.")]
        [Min(0)] [SerializeField] private int hireCost = 100;

        [Header("유산 제단")]
        [Tooltip("강화마다 한 줄. 줄이 없는 강화는 살 수 없다.\n\n" +
                 "부활은 한 번이 스탯 한 단계보다 훨씬 세서 비싸고 적게 둔다.")]
        [SerializeField] private MetaUpgradeRow[] upgrades = new MetaUpgradeRow[0];

        public int PerNode => perNode;
        public int BossBonus => bossBonus;
        public int RestartPercent => restartPercent;
        public int HireCost => hireCost;

        /// <summary>그 강화의 줄. 없으면 최대 단계가 0인 빈 줄.</summary>
        public MetaUpgradeRow RowOf(MetaUpgrade u) => Array.Find(upgrades, r => r.kind == u);
    }

    /// <summary>강화 하나의 숫자.</summary>
    [Serializable]
    public struct MetaUpgradeRow
    {
        public MetaUpgrade kind;

        [Tooltip("살 수 있는 최대 단계.")]
        [Min(0)] public int maxLevel;

        [Tooltip("1단계의 값(기억 조각). 2단계는 이 값의 2배, 3단계는 3배다.")]
        [Min(1)] public int costPerLevel;

        [Tooltip("한 단계마다 더해지는 효과.\n\n" +
                 "몸 강화, 상점 할인, 휴식 회복량은 비율이다(0.05 = 5%). 받는 피해와 대시 쿨타임은 줄어야 하므로 음수로 적는다.\n" +
                 "시작 골드는 골드, 부활 횟수는 횟수다.")]
        public float effectPerLevel;
    }
}
