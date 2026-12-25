// 카드 한 장 = 스킬 에셋 하나. 동료 장비(Ally) · 덱(Deck) · 보상(Run)이 다 들고 다니므로
// 스킬 층에 둔다.

using System;
using UnityEngine;

namespace Prototype
{
    // ══ ComboCard ═══════════════════════════════════════════

    /// <summary>
    /// 덱에 들어가는 카드 한 장. SkillData 에셋을 가리킨다.
    /// </summary>
    [Serializable]
    public class ComboCard
    {
        [SerializeField] private SkillData data;

        public SkillData Data => data;

        /// <summary>시동기 여부. 지정하지 않으면 스킬의 공격 유형으로 판단한다.</summary>
        public bool IsStarter => data != null && data.IsStarterType;

        public Role Role => data != null ? data.role : Role.Tanker;

        public ComboCard(SkillData data)
        {
            this.data = data;
        }

        public ComboCard Clone() => new ComboCard(data);
    }
}
