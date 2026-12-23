using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 런에서 나올 수 있는 유물 전부와 보유 한도 · 등급 확률. <see cref="SkillCatalog"/>와 같은 방식으로 이름으로 읽는다.
    /// 비어 있으면 유물이 안 나온다.
    /// </summary>
    [CreateAssetMenu(fileName = "RelicCatalog", menuName = "Prototype/Relic Catalog")]
    public class RelicCatalog : ScriptableObject
    {
        /// <summary><c>Assets/Data/Resources/</c> 아래 이 이름으로 둬야 잡힌다.</summary>
        public const string ResourcePath = "RelicCatalog";

        [Tooltip("나올 수 있는 유물 전부.")]
        [SerializeField] private List<RelicData> relics = new List<RelicData>();

        [Tooltip("한 런에 가질 수 있는 개수(겹친 것도 하나씩 센다). 0이면 제한 없음. 임시값 — 기획 미정(TBD).")]
        [Min(0)] [SerializeField] private int maxHeld = 5;

        [Header("등급이 뽑힐 비중 — 임시값(기획 미정)")]
        [Min(0f)] [SerializeField] private float common = 60f;
        [Min(0f)] [SerializeField] private float rare = 25f;
        [Min(0f)] [SerializeField] private float epic = 12f;
        [Min(0f)] [SerializeField] private float legendary = 3f;

        public IReadOnlyList<RelicData> Relics => relics;
        public int MaxHeld => maxHeld;

        public float WeightOf(RelicRarity rarity)
        {
            switch (rarity)
            {
                case RelicRarity.Common:    return common;
                case RelicRarity.Rare:      return rare;
                case RelicRarity.Epic:      return epic;
                case RelicRarity.Legendary: return legendary;
                default:                    return 0f;
            }
        }

        /// <summary>그 칸에서 이 등급이 뽑힐 비중. 보스 칸은 보스 등급만 나온다.</summary>
        public float WeightOf(RelicRarity rarity, MapNodeKind kind)
            => kind == MapNodeKind.Boss ? (rarity == RelicRarity.Boss ? 1f : 0f) : WeightOf(rarity);

        private static RelicCatalog cached;
        private static bool loaded;

        /// <summary>없으면 null. 그 판에는 유물이 안 나온다.</summary>
        public static RelicCatalog Get()
        {
            if (loaded) return cached;

            loaded = true;
            cached = Resources.Load<RelicCatalog>(ResourcePath);
            return cached;
        }

        /// <summary>Domain Reload가 꺼져 있으면 static이 플레이 세션을 넘어 살아남는다.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            cached = null;
            loaded = false;
        }
    }
}
