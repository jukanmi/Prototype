using System;
using System.Collections;
using System.Collections.Generic;

namespace Prototype
{
    /// <summary>
    /// 한 런의 보유 유물 목록. <see cref="RunProgression"/>이 소유하며, 씬을 넘어 살아남는다.
    ///
    /// <see cref="IReadOnlyList{T}"/>를 직접 구현해 기존 읽기 호출(<c>run.Relics[i]</c>, <c>run.Relics.Count</c>)을
    /// 수정 없이 그대로 유지한다.
    /// </summary>
    public sealed class RunRelics : IReadOnlyList<RelicData>
    {
        private readonly List<RelicData> held = new List<RelicData>();

        /// <summary>보유 유물. 얻은 순서대로이고, 겹치는 유물은 개수만큼 들어 있다.</summary>
        public IReadOnlyList<RelicData> Held => held;

        public int Count => held.Count;

        public RelicData this[int index] => held[index];

        /// <summary>보유 유물이 바뀌면 발화. 서 있는 몸이 스탯을 다시 계산한다(<c>PartyAssembler</c>).</summary>
        public event Action OnChanged;

        /// <summary>유물을 얻는다. 이미 있거나(겹치지 않는 유물) 한도가 찼으면 거짓이고 아무 일도 없다.</summary>
        /// <param name="maxHeld">보유 한도(<see cref="RelicCatalog.MaxHeld"/>). 0이면 제한 없음.</param>
        public bool Add(RelicData relic, int maxHeld = 0)
        {
            if (!RelicRules.CanHold(held, relic, maxHeld)) return false;

            held.Add(relic);
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// 표(<see cref="RelicCatalog"/>)에서 하나 뽑는다. <b>아직 얻지는 않는다</b> — 한도가 차 있어도 나오고,
        /// 그때는 받는 쪽이 교체 창을 연다. 나올 유물이 없으면 null.
        /// </summary>
        /// <param name="kind">깬 칸. 보스는 보스 등급만, 나머지는 일반 등급만 나온다(<see cref="RelicCatalog.WeightOf"/>).</param>
        public RelicData Roll(MapNodeKind kind)
        {
            RelicCatalog catalog = RelicCatalog.Get();
            if (catalog == null) return null;

            return RelicRules.Pick(catalog.Relics, held, 0, r => catalog.WeightOf(r, kind),
                                   UnityEngine.Random.value, UnityEngine.Random.value);
        }

        /// <summary><paramref name="index"/>번째 유물을 버리고 그 자리에 새 유물을 넣는다. 못 바꾸면 거짓이고 아무 일도 없다.</summary>
        public bool Replace(int index, RelicData relic)
        {
            List<RelicData> after = RelicRules.Replaced(held, index, relic);
            if (after == null) return false;

            held.Clear();
            held.AddRange(after);
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>새 런 초기화.</summary>
        public void Clear()
        {
            held.Clear();
            OnChanged?.Invoke();
        }

        public IEnumerator<RelicData> GetEnumerator() => held.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => held.GetEnumerator();
    }
}
