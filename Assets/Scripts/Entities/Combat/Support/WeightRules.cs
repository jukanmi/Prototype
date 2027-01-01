namespace Prototype
{
    /// <summary>
    /// 무게 등급별 밀림 · 띄움 배율. 판단만 하고 상태를 들지 않는다.
    ///
    /// 강인도가 남은 몸은 지금 <see cref="Combat.Hit"/>의 슈퍼아머에서 먼저 걸러져 아예 안 밀린다 —
    /// 기획의 0.3배는 그 분기를 열어야 실제로 나타난다.
    /// </summary>
    public static class WeightRules
    {
        public const float LightPush = 1.5f;
        public const float LightLaunch = 1.3f;
        public const float ToughPush = 0.3f;

        /// <summary>밀림 거리 배율.</summary>
        public static float PushScale(WeightClass weight, bool guardBroken)
        {
            switch (weight)
            {
                case WeightClass.Light: return LightPush;
                case WeightClass.Tough: return guardBroken ? 1f : ToughPush;
                default:                return 1f;
            }
        }

        /// <summary>띄움 <b>높이</b> 배율(속도가 아니다). 0이면 띄울 수 없다.</summary>
        public static float LaunchScale(WeightClass weight, bool guardBroken)
        {
            switch (weight)
            {
                case WeightClass.Light: return LightLaunch;
                case WeightClass.Tough: return guardBroken ? 1f : 0f;
                default:                return 1f;
            }
        }

        /// <summary>
        /// 배율을 곱한 타격 사본. 음수 높이(내려찍기)는 띄우기가 아니므로 그대로 둔다.
        /// </summary>
        public static HitData Scale(in HitData hit, WeightClass weight, bool guardBroken)
        {
            HitData scaled = hit;
            float launch = LaunchScale(weight, guardBroken);

            scaled.pushDistance *= PushScale(weight, guardBroken);
            if (scaled.airborneHeight > 0f) scaled.airborneHeight *= launch;
            if (scaled.aerialAirborneHeight > 0f) scaled.aerialAirborneHeight *= launch;

            return scaled;
        }
    }
}
