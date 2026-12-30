using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 전투가 시작될 때 쓰이는 스크롤과 유물. 전투 칸(<see cref="BattleSceneController"/>)과
    /// 이벤트 싸움(<see cref="NodeSceneController"/>)이 같이 부른다. "발동!" 글은 <see cref="BuffBarHUD"/>가 띄운다.
    /// </summary>
    public static class BattleStartEffects
    {
        public static void Fire()
        {
            List<ScrollData> used = RunProgression.Current.BeginBattle(ScrollCatalog.All(), () => Random.value);
            if (used.Count > 0)
                BattleLog.Log(LogCategory.State, $"전투 시작 스크롤 — {string.Join(" · ", used.Select(s => s.Label))}");
        }
    }
}
