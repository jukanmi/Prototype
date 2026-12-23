using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 무작위로 나올 수 있는 버프 스크롤 전부. <see cref="RelicCatalog"/>와 같은 방식으로 이름으로 읽는다.
    /// 비어 있으면 무작위 스크롤이 안 나온다.
    /// </summary>
    [CreateAssetMenu(fileName = "BuffScrollCatalog", menuName = "Prototype/Buff Scroll Catalog")]
    public class BuffScrollCatalog : ScriptableObject
    {
        /// <summary><c>Assets/Data/Resources/</c> 아래 이 이름으로 둬야 잡힌다.</summary>
        public const string ResourcePath = "BuffScrollCatalog";

        [Tooltip("나올 수 있는 버프 스크롤 전부.")]
        [SerializeField] private List<BuffScrollData> scrolls = new List<BuffScrollData>();

        public IReadOnlyList<BuffScrollData> Scrolls => scrolls;

        /// <summary>표에 든 스크롤. 표가 없으면 빈 목록.</summary>
        public static IReadOnlyList<BuffScrollData> All()
        {
            var catalog = Resources.Load<BuffScrollCatalog>(ResourcePath);
            return catalog != null ? catalog.scrolls : (IReadOnlyList<BuffScrollData>)Array.Empty<BuffScrollData>();
        }

        /// <summary>
        /// <paramref name="count"/>개를 고르게 뽑는다. <b>한 번에 뽑는 것끼리는 안 겹친다</b> —
        /// 종류가 모자라면 전부 한 번씩 나온 뒤에 다시 채운다. 표가 비었으면 빈 목록.
        /// </summary>
        /// <param name="roll">[0, 1) 난수.</param>
        public static List<BuffScrollData> Pick(IReadOnlyList<BuffScrollData> pool, int count, Func<float> roll)
        {
            var picked = new List<BuffScrollData>();
            var bag = new List<BuffScrollData>();

            while (picked.Count < count)
            {
                if (bag.Count == 0)
                {
                    foreach (BuffScrollData s in pool)
                        if (s != null) bag.Add(s);
                    if (bag.Count == 0) break;
                }

                int i = Mathf.Min(bag.Count - 1, (int)(roll() * bag.Count));
                picked.Add(bag[i]);
                bag.RemoveAt(i);
            }

            return picked;
        }
    }
}
