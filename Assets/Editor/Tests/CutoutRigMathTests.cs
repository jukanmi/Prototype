using System.Collections.Generic;
using NUnit.Framework;
using Prototype.EditorTools;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// Spine 키프레임 → 한 시각의 값(<see cref="CutoutRigMath"/>). 컷아웃 클립은 전부 이 값으로 구워지므로,
    /// 여기가 틀리면 모든 고블린 동작이 조용히 어긋난다 — 씬에서 눈으로 잡기 가장 어려운 종류다.
    /// </summary>
    public class CutoutRigMathTests
    {
        private static SpineKey Key(float time, float a, float b = 0f) => new SpineKey { time = time, a = a, b = b };

        private static SpineKey Bez(float time, float a, float cx1, float cy1, float cx2, float cy2)
            => new SpineKey { time = time, a = a, curve = SpineCurve.Bezier, cx1 = cx1, cy1 = cy1, cx2 = cx2, cy2 = cy2 };

        // ── 베지어 ──

        [Test]
        public void Bezier_EndpointsAreFixed()
        {
            Assert.That(CutoutRigMath.Bezier(0f, 0.25f, 0f, 0.75f, 1f), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(CutoutRigMath.Bezier(1f, 0.25f, 0f, 0.75f, 1f), Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Bezier_LinearControlPoints_IsIdentity()
        {
            // 제어점이 대각선 위에 있으면 직선이다.
            for (float x = 0f; x <= 1f; x += 0.1f)
                Assert.That(CutoutRigMath.Bezier(x, 1f / 3f, 1f / 3f, 2f / 3f, 2f / 3f), Is.EqualTo(x).Within(1e-3f));
        }

        [Test]
        public void Bezier_EaseInOut_IsSymmetricAndSlowAtEnds()
        {
            // 원본 고블린이 가장 많이 쓰는 곡선(0.25, 0, 0.75, 1).
            Assert.That(CutoutRigMath.Bezier(0.5f, 0.25f, 0f, 0.75f, 1f), Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(CutoutRigMath.Bezier(0.1f, 0.25f, 0f, 0.75f, 1f), Is.LessThan(0.1f), "시작이 느려야 한다");
            Assert.That(CutoutRigMath.Bezier(0.9f, 0.25f, 0f, 0.75f, 1f), Is.GreaterThan(0.9f), "끝이 느려야 한다");
        }

        // ── 회전 ──

        [Test]
        public void RotateAt_NoKeys_IsZero()
        {
            Assert.That(CutoutRigMath.RotateAt(null, 0.3f), Is.EqualTo(0f));
            Assert.That(CutoutRigMath.RotateAt(new List<SpineKey>(), 0.3f), Is.EqualTo(0f));
        }

        [Test]
        public void RotateAt_ClampsOutsideKeys()
        {
            var keys = new List<SpineKey> { Key(0.2f, 10f), Key(0.6f, 30f) };
            Assert.That(CutoutRigMath.RotateAt(keys, 0f), Is.EqualTo(10f));
            Assert.That(CutoutRigMath.RotateAt(keys, 1f), Is.EqualTo(30f));
        }

        [Test]
        public void RotateAt_Linear_Midpoint()
        {
            var keys = new List<SpineKey> { Key(0f, 0f), Key(1f, 40f) };
            Assert.That(CutoutRigMath.RotateAt(keys, 0.5f), Is.EqualTo(20f).Within(1e-4f));
        }

        [Test]
        public void RotateAt_TakesShortWay()
        {
            // 170 → -170 은 340°를 거꾸로 도는 게 아니라 20°를 더 간다.
            var keys = new List<SpineKey> { Key(0f, 170f), Key(1f, -170f) };
            Assert.That(CutoutRigMath.RotateAt(keys, 0.5f), Is.EqualTo(180f).Within(1e-3f));
        }

        [Test]
        public void RotateAt_Stepped_HoldsUntilNextKey()
        {
            var keys = new List<SpineKey>
            {
                new SpineKey { time = 0f, a = 5f, curve = SpineCurve.Stepped },
                Key(1f, 50f),
            };
            Assert.That(CutoutRigMath.RotateAt(keys, 0.99f), Is.EqualTo(5f));
            Assert.That(CutoutRigMath.RotateAt(keys, 1f), Is.EqualTo(50f));
        }

        [Test]
        public void RotateAt_Bezier_FollowsCurve()
        {
            var keys = new List<SpineKey> { Bez(0f, 0f, 0.25f, 0f, 0.75f, 1f), Key(1f, 100f) };
            float expected = 100f * CutoutRigMath.Bezier(0.25f, 0.25f, 0f, 0.75f, 1f);
            Assert.That(CutoutRigMath.RotateAt(keys, 0.25f), Is.EqualTo(expected).Within(1e-3f));
        }

        // ── 이동 · 배율 ──

        [Test]
        public void PairAt_NoKeys_ReturnsFallback()
        {
            Assert.That(CutoutRigMath.PairAt(null, 0.5f, Vector2.one), Is.EqualTo(Vector2.one));
        }

        [Test]
        public void PairAt_InterpolatesBothAxes()
        {
            var keys = new List<SpineKey> { Key(0f, 0f, 10f), Key(1f, 4f, 20f) };
            Vector2 v = CutoutRigMath.PairAt(keys, 0.25f, Vector2.zero);
            Assert.That(v.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(v.y, Is.EqualTo(12.5f).Within(1e-4f));
        }

        // ── 첨부 ──

        [Test]
        public void AttachmentAt_BeforeFirstKey_IsSetup()
        {
            var keys = new List<SpineAttachmentKey> { new SpineAttachmentKey { time = 0.25f, name = "Mouth_Attack" } };
            Assert.That(CutoutRigMath.AttachmentAt(keys, 0.1f, "Mouth_Idle"), Is.EqualTo("Mouth_Idle"));
            Assert.That(CutoutRigMath.AttachmentAt(keys, 0.25f, "Mouth_Idle"), Is.EqualTo("Mouth_Attack"));
        }

        [Test]
        public void AttachmentAt_NullKey_Hides()
        {
            // 폭탄광 고블린: 던지는 순간(0.56) 손의 폭탄이 사라지고 0.8에 다시 쥔다.
            var keys = new List<SpineAttachmentKey>
            {
                new SpineAttachmentKey { time = 0f, name = "Bomb" },
                new SpineAttachmentKey { time = 0.56f, name = null },
                new SpineAttachmentKey { time = 0.8f, name = "Bomb" },
            };
            Assert.That(CutoutRigMath.AttachmentAt(keys, 0.5f, "Bomb"), Is.EqualTo("Bomb"));
            Assert.That(CutoutRigMath.AttachmentAt(keys, 0.6f, "Bomb"), Is.Null);
            Assert.That(CutoutRigMath.AttachmentAt(keys, 0.9f, "Bomb"), Is.EqualTo("Bomb"));
        }

        // ── 각도 이어 붙이기 ──

        [Test]
        public void Unwrap_KeepsCurveContinuous()
        {
            Assert.That(CutoutRigMath.Unwrap(359f, 1f), Is.EqualTo(361f).Within(1e-3f));
            Assert.That(CutoutRigMath.Unwrap(-179f, 179f), Is.EqualTo(-181f).Within(1e-3f));
            Assert.That(CutoutRigMath.Unwrap(10f, 20f), Is.EqualTo(20f).Within(1e-3f));
        }

        [TestCase(190f, -170f)]
        [TestCase(-190f, 170f)]
        [TestCase(540f, -180f)]
        [TestCase(0f, 0f)]
        public void Wrap180(float input, float expected)
        {
            Assert.That(CutoutRigMath.Wrap180(input), Is.EqualTo(expected).Within(1e-3f));
        }

        // ── 판정 시점 대조 ──

        [Test]
        public void TimingMatches_WithinTolerance()
        {
            // 전사 평타 0.5/0.9 = 0.556, 고블린 이벤트 0.56/1.0.
            Assert.That(CutoutRigMath.TimingMatches(0.5f, 0.9f, 0.56f, 1f), Is.True);
        }

        [Test]
        public void TimingMatches_RejectsFarOff()
        {
            Assert.That(CutoutRigMath.TimingMatches(0.2f, 0.9f, 0.56f, 1f), Is.False);
            Assert.That(CutoutRigMath.TimingMatches(0.5f, 0.9f, -1f, 1f), Is.False, "이벤트가 없으면 일치가 아니다");
        }
    }
}
