using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>유물 등급. 높을수록 효과가 강하고 드물다. 직렬화된 정수가 밀리지 않게 항상 맨 뒤에 붙인다.</summary>
    public enum RelicRarity
    {
        Common,
        Rare,
        Epic,
        Legendary,

        /// <summary>보스 전용 보상. 정예 보상 같은 일반 뽑기에는 안 나온다(<see cref="RelicCatalog.WeightOf"/>가 0).</summary>
        Boss,
    }

    /// <summary>유물이 올릴 수 있는 것. 직렬화된 정수가 밀리지 않게 항상 맨 뒤에 붙인다.</summary>
    public enum RelicStat
    {
        MaxHealth,

        /// <summary>평타 데미지. 스킬 데미지는 스킬 에셋의 값이라 이걸로 안 오른다.</summary>
        AttackPower,

        MoveSpeed,
    }

    /// <summary>유물 효과 한 줄.</summary>
    [Serializable]
    public struct RelicBonus
    {
        public RelicStat stat;

        [Tooltip("기본값 대비 비율. 0.1이면 +10%, -0.1이면 -10%. 여러 유물의 비율은 더한다(10% + 10% = 20%).")]
        public float percent;
    }

    /// <summary>
    /// 유물(기획 용어집의 아티팩트) 하나. <b>에셋 1개 = 유물 1개.</b> 가지고 있는 동안 효과가 파티 전원에게 계속 걸린다.
    /// 런이 끝나면 사라진다 — 보유 목록은 <see cref="RunProgression.Relics"/>에 있다.
    ///
    /// 만든 뒤 <see cref="RelicCatalog"/>에 넣어야 게임에 나온다.
    /// </summary>
    [CreateAssetMenu(fileName = "Relic_", menuName = "Prototype/유물", order = 31)]
    public class RelicData : ScriptableObject
    {
        [Header("표시")]
        public string relicName;
        public Sprite icon;
        [TextArea] public string description;

        [Header("규칙")]
        public RelicRarity rarity;

        [Tooltip("켜면 같은 유물을 여러 개 가질 수 있고 효과가 겹친다. 끄면 하나뿐이다.")]
        public bool stackable;

        [Header("효과")]
        public List<RelicBonus> bonuses = new List<RelicBonus>();

        [Tooltip("전투가 시작할 때마다 저절로 쓰는 무작위 전투 시작 스크롤 개수. 가진 스크롤은 안 줄어든다. 0이면 없음.")]
        [Min(0)] public int battleStartScrolls;

        /// <summary>화면에 적을 이름. 비워 둔 에셋은 파일 이름으로 나온다.</summary>
        public string Label => string.IsNullOrEmpty(relicName) ? name : relicName;
    }
}
