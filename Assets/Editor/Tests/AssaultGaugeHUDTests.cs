using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 총공격 게이지 막대의 순수 계산 — 맥박 · 표시 비율.
    /// 막대를 실제로 그리는 건 씬이 있어야 하므로 여기서는 숫자만 본다.
    /// </summary>
    public class AssaultGaugeHUDTests
    {
        private const float Eps = 0.0001f;

        [Test]
        public void Pulse_StaysInsideZeroToOne()
        {
            for (float t = 0f; t < 3f; t += 0.05f)
                Assert.That(AssaultGaugeBar.Pulse(t), Is.InRange(0f, 1f));
        }

        // ── 표시 비율 ────────────────────────────────────

        [Test]
        public void Chase_ZeroDelta_DoesNotMove()
        {
            Assert.That(AssaultGaugeBar.Chase(0.3f, 1f, 0f), Is.EqualTo(0.3f).Within(Eps));
        }

        /// <summary>프레임이 아무리 길어도 목표를 넘어가지 않는다.</summary>
        [Test]
        public void Chase_StaysBetweenEndpoints()
        {
            Assert.That(AssaultGaugeBar.Chase(1f, 0f, 10f), Is.InRange(0f, 1f));
            Assert.That(AssaultGaugeBar.Chase(0f, 1f, 10f), Is.InRange(0f, 1f));
        }

        /// <summary>반 프레임 두 번이 한 프레임과 같다 — 프레임레이트가 흔들려도 같은 시간이면 같은 자리다.</summary>
        [Test]
        public void Chase_TwoHalfSteps_EqualOneFullStep()
        {
            const float dt = 1f / 30f;

            float once = AssaultGaugeBar.Chase(1f, 0f, dt);
            float twice = AssaultGaugeBar.Chase(AssaultGaugeBar.Chase(1f, 0f, dt * 0.5f), 0f, dt * 0.5f);

            Assert.That(twice, Is.EqualTo(once).Within(Eps));
        }
    }
}
