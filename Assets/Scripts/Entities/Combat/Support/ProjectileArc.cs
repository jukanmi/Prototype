using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 곡사 투사체의 그림 높이. 순수 함수라 테스트가 직접 부른다.
    ///
    /// 포물선 <c>4h·t(1−t)</c> — 출발(t=0)과 도착(t=1)에서 0, 한가운데서 <paramref name="peak"/>.
    /// 비행 시간 대신 <b>진행도</b>를 받는 이유: 불릿타임으로 시간이 멈추면 투사체도 멈추는데,
    /// 시간 기준이면 높이만 계속 변해 공중에서 오르내린다.
    /// </summary>
    public static class ProjectileArc
    {
        public static float Height(float progress, float peak)
        {
            if (peak <= 0f) return 0f;

            float t = Mathf.Clamp01(progress);
            return 4f * peak * t * (1f - t);
        }
    }
}
