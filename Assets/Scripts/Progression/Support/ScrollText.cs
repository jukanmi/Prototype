namespace Prototype
{
    /// <summary>스크롤을 화면에 적는 글.</summary>
    public static class ScrollText
    {
        /// <summary>언제 저절로 쓰이는가.</summary>
        public static string Trigger(ScrollData scroll)
        {
            switch (scroll.trigger)
            {
                case ScrollTrigger.BattleStart: return "전투 시작";
                case ScrollTrigger.EliteSpawn:  return "강화 개체 · 보스 등장";
                case ScrollTrigger.Death:       return "쓰러지는 순간";
                case ScrollTrigger.LowHealth:   return $"체력 {scroll.triggerValue:0%} 이하";
                case ScrollTrigger.Shop:        return "상점 이용";
                case ScrollTrigger.Rest:        return "모닥불 휴식";
                default:                        return scroll.trigger.ToString();
            }
        }

        /// <summary>버프칸 툴팁 본문.</summary>
        public static string Tooltip(ScrollData scroll) => $"<b>발동 조건</b>  {Trigger(scroll)}\n{scroll.description}";
    }
}
