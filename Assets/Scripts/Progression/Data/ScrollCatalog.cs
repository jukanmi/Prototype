using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 무작위로 나올 수 있는 스크롤 전부. <see cref="RelicCatalog"/>와 같은 방식으로 이름으로 읽는다.
    /// 비어 있으면 무작위 스크롤이 안 나온다.
    /// </summary>
    [CreateAssetMenu(fileName = "ScrollCatalog", menuName = "Prototype/Scroll Catalog")]
    public class ScrollCatalog : ScriptableObject
    {
        /// <summary><c>Assets/Data/Resources/</c> 아래 이 이름으로 둬야 잡힌다.</summary>
        public const string ResourcePath = "ScrollCatalog";

        [Tooltip("나올 수 있는 스크롤 전부.")]
        [SerializeField] private List<ScrollData> scrolls = new List<ScrollData>();

        public IReadOnlyList<ScrollData> Scrolls => scrolls;

        /// <summary>표에 든 스크롤. 표가 없으면 빈 목록.</summary>
        public static IReadOnlyList<ScrollData> All()
        {
            var catalog = Resources.Load<ScrollCatalog>(ResourcePath);
            return catalog != null ? catalog.scrolls : (IReadOnlyList<ScrollData>)Array.Empty<ScrollData>();
        }

        /// <summary>
        /// 전투 시작에 쓰이는 스크롤 중 <paramref name="count"/>개를 고르게 뽑는다. 서로 안 겹치고
        /// <paramref name="except"/>에 있는 것도 뺀다 — 후보가 모자라면 있는 만큼만 나온다.
        /// </summary>
        /// <param name="roll">[0, 1) 난수.</param>
        public static List<ScrollData> PickBattleStart(IReadOnlyList<ScrollData> pool, int count,
                                                       IReadOnlyList<ScrollData> except, Func<float> roll)
        {
            var bag = new List<ScrollData>();
            foreach (ScrollData s in pool)
                if (s != null && s.trigger == ScrollTrigger.BattleStart && !bag.Contains(s) && !except.Contains(s))
                    bag.Add(s);

            var picked = new List<ScrollData>();
            while (picked.Count < count && bag.Count > 0)
            {
                int i = Mathf.Min(bag.Count - 1, (int)(roll() * bag.Count));
                picked.Add(bag[i]);
                bag.RemoveAt(i);
            }

            return picked;
        }
    }
}
