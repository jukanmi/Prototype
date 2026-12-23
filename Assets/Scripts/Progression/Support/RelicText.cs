using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>유물을 화면에 적는 글.</summary>
    public static class RelicText
    {
        public static string Rarity(RelicRarity rarity)
        {
            switch (rarity)
            {
                case RelicRarity.Common:    return "커먼";
                case RelicRarity.Rare:      return "레어";
                case RelicRarity.Epic:      return "에픽";
                case RelicRarity.Legendary: return "레전더리";
                case RelicRarity.Boss:      return "보스";
                default:                    return rarity.ToString();
            }
        }

        public static Color RarityColor(RelicRarity rarity)
        {
            switch (rarity)
            {
                case RelicRarity.Rare:      return UiTheme.Guard;
                case RelicRarity.Epic:      return UiTheme.Debuff;
                case RelicRarity.Legendary: return UiTheme.Gold;
                case RelicRarity.Boss:      return UiTheme.Hp;
                default:                    return UiTheme.TextSub;
            }
        }

        /// <summary>이름과 등급 한 줄(리치 텍스트).</summary>
        public static string Title(RelicData relic)
            => $"{relic.Label}  <size={UiTheme.Size.Caption}>{UiText.Paint(Rarity(relic.rarity), RarityColor(relic.rarity))}</size>";

        /// <summary>
        /// 보유 목록이 <paramref name="before"/>에서 <paramref name="after"/>로 바뀔 때 달라지는 수치만 한 줄씩.
        /// 달라지는 것이 없으면 빈 목록.
        /// </summary>
        public static List<string> Changes(IReadOnlyList<RelicData> before, IReadOnlyList<RelicData> after)
        {
            var lines = new List<string>();

            foreach (RelicStat stat in (RelicStat[])Enum.GetValues(typeof(RelicStat)))
                Add(lines, Stat(stat), RelicRules.TotalPercent(before, stat), RelicRules.TotalPercent(after, stat), Percent);

            Add(lines, "전투 시작 무작위 스크롤", RelicRules.TotalBattleStartScrolls(before),
                RelicRules.TotalBattleStartScrolls(after), v => $"{v:0}개");
            return lines;
        }

        private static void Add(List<string> lines, string label, float before, float after, Func<float, string> show)
        {
            if (Mathf.Approximately(before, after)) return;

            Color color = after > before ? UiTheme.Buff : UiTheme.Hp;
            lines.Add($"{label}  {show(before)} → {UiText.Paint(show(after), color)}");
        }

        private static string Percent(float v) => v.ToString("+0%;-0%;0%", System.Globalization.CultureInfo.InvariantCulture);

        private static string Stat(RelicStat stat)
        {
            switch (stat)
            {
                case RelicStat.MaxHealth:   return "최대 체력";
                case RelicStat.AttackPower: return "평타 데미지";
                case RelicStat.MoveSpeed:   return "이동 속도";
                default:                    return stat.ToString();
            }
        }
    }
}
