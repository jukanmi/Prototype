using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 전투가 시작될 때 발동하는 유물. 전투 칸(<see cref="BattleSceneController"/>)과
    /// 이벤트 싸움(<see cref="NodeSceneController"/>)이 같이 부른다.
    /// </summary>
    public static class BattleStart
    {
        public static void Fire()
        {
            List<BuffScrollData> used = RunProgression.Current.BeginBattle(BuffScrollCatalog.All(), () => Random.value);
            if (used.Count == 0) return;

            string names = string.Join(" · ", used.Select(s => s.Label));
            BattleLog.Log(LogCategory.State, $"전투 시작 유물 — 버프 스크롤 {names}");

            PartyAssembler party = Object.FindAnyObjectByType<PartyAssembler>();
            if (party != null && party.Hero != null)
                LootPickup.Popup(party.Hero.Physics.GroundPosition, names, UiTheme.Buff);
        }
    }
}
