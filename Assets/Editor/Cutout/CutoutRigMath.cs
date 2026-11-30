using System.Collections.Generic;
using UnityEngine;

namespace Prototype.EditorTools
{
    /// <summary>
    /// Spine 키프레임을 한 시각의 값으로 푸는 순수 계산. 빌더는 이것만으로 샘플을 뽑고,
    /// 테스트(<c>CutoutRigMathTests</c>)가 씬 없이 검증한다.
    ///
    /// 셋업 자세와 합치는 규칙(docs/Cutout_Character_Spec.md 3.4): 회전 · 이동은 <b>더하고</b>, 배율은 <b>곱한다</b>.
    /// 여기 함수들은 타임라인 값(셋업 기준 상대값)만 돌려준다 — 합치는 건 부르는 쪽이다.
    /// </summary>
    public static class CutoutRigMath
    {
        /// <summary>
        /// Spine 3.8 베지어. 키의 <c>curve, c2, c3, c4</c> = (cx1, cy1, cx2, cy2)이고 양 끝은 (0,0) · (1,1)이다.
        /// 시간 진행도 <paramref name="x"/>에 대한 값 진행도를 돌려준다.
        /// x(t)가 단조라 이분법으로 t를 찾는다 — 24번이면 1e-7 안쪽이다.
        /// </summary>
        public static float Bezier(float x, float cx1, float cy1, float cx2, float cy2)
        {
            x = Mathf.Clamp01(x);
            float lo = 0f, hi = 1f, t = x;

            for (int i = 0; i < 24; i++)
            {
                t = (lo + hi) * 0.5f;
                if (Cubic(t, cx1, cx2) < x) lo = t;
                else hi = t;
            }

            return Cubic(t, cy1, cy2);
        }

        /// <summary>끝점이 0 · 1인 3차 베지어 한 축.</summary>
        private static float Cubic(float t, float p1, float p2)
        {
            float u = 1f - t;
            return 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t;
        }

        /// <summary>키 <paramref name="from"/>에서 다음 키로 가는 값 진행도. 계단이면 끝까지 0이다.</summary>
        public static float Percent(in SpineKey from, float x)
        {
            switch (from.curve)
            {
                case SpineCurve.Stepped: return 0f;
                case SpineCurve.Bezier: return Bezier(x, from.cx1, from.cy1, from.cx2, from.cy2);
                default: return Mathf.Clamp01(x);
            }
        }

        /// <summary>[-180, 180)으로 접는다.</summary>
        public static float Wrap180(float degrees)
        {
            float d = (degrees + 180f) % 360f;
            if (d < 0f) d += 360f;
            return d - 180f;
        }

        /// <summary>
        /// 회전 타임라인의 값. Spine은 두 키 사이를 <b>짧은 쪽</b>으로 돈다 — 170° → -170°는 20°만 움직인다.
        /// 키가 없으면 0(셋업 그대로).
        /// </summary>
        public static float RotateAt(List<SpineKey> keys, float time)
        {
            if (keys == null || keys.Count == 0) return 0f;
            if (time <= keys[0].time) return keys[0].a;

            for (int i = 0; i < keys.Count - 1; i++)
            {
                SpineKey a = keys[i], b = keys[i + 1];
                if (time >= b.time) continue;

                float span = b.time - a.time;
                float x = span > 0f ? (time - a.time) / span : 1f;
                return a.a + Wrap180(b.a - a.a) * Percent(in a, x);
            }

            return keys[keys.Count - 1].a;
        }

        /// <summary>이동 · 배율 타임라인의 (x, y). 키가 없으면 <paramref name="fallback"/>.</summary>
        public static Vector2 PairAt(List<SpineKey> keys, float time, Vector2 fallback)
        {
            if (keys == null || keys.Count == 0) return fallback;
            if (time <= keys[0].time) return new Vector2(keys[0].a, keys[0].b);

            for (int i = 0; i < keys.Count - 1; i++)
            {
                SpineKey a = keys[i], b = keys[i + 1];
                if (time >= b.time) continue;

                float span = b.time - a.time;
                float p = Percent(in a, span > 0f ? (time - a.time) / span : 1f);
                return new Vector2(Mathf.LerpUnclamped(a.a, b.a, p), Mathf.LerpUnclamped(a.b, b.b, p));
            }

            SpineKey last = keys[keys.Count - 1];
            return new Vector2(last.a, last.b);
        }

        /// <summary>
        /// 그 시각에 보이는 첨부. 첫 키보다 앞이면 셋업 첨부다. 이름이 null이면 숨김.
        /// </summary>
        public static string AttachmentAt(List<SpineAttachmentKey> keys, float time, string setup)
        {
            if (keys == null || keys.Count == 0 || time < keys[0].time) return setup;

            string current = setup;
            foreach (SpineAttachmentKey k in keys)
            {
                if (k.time > time) break;
                current = k.name;
            }
            return current;
        }

        /// <summary>
        /// 각도 이어 붙이기. <paramref name="current"/>를 360° 배수만큼 옮겨 <paramref name="previous"/>에 가장 가깝게 한다 —
        /// 커브가 359° → 1°를 거꾸로 한 바퀴 돌며 보간하지 않게.
        /// </summary>
        public static float Unwrap(float previous, float current)
            => previous + Wrap180(current - previous);

        /// <summary>
        /// 판정 시점 대조(규격 4.3). 클립은 코드가 정한 길이에 맞춰 늘어나므로,
        /// 비율(선딜/전체)과 이벤트 비율(이벤트 시각/클립 길이)이 같아야 그림과 판정이 같은 순간이다.
        /// </summary>
        public static bool TimingMatches(float windup, float total, float eventTime, float clipLength,
                                         float tolerance = 0.03f)
        {
            if (total <= 0f || clipLength <= 0f || eventTime < 0f) return false;
            return Mathf.Abs(windup / total - eventTime / clipLength) <= tolerance;
        }
    }
}
