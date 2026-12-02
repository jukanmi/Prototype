using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 공중에서는 대시가 없다(<see cref="Entity.CanDash"/>). 점프 · 공중 평타 상태는 대시 명령을 안 받는데,
    /// 조종사가 쿨을 먼저 태우고 명령을 내던 탓에 "안 나가는데 쿨만 도는" 대시가 됐다 — 고친 버그다.
    /// </summary>
    public class AirDashTests
    {
        private GameObject go;
        private Player body;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Hero");
            body = go.AddComponent<Player>();
            InvokeAwake(body.Physics, typeof(Physics));
            InvokeAwake(body.Combat, typeof(Combat));
            InvokeAwake(body, typeof(Entity));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(go);

        private static void InvokeAwake(object instance, System.Type type)
            => type.GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(instance, null);

        [Test]
        public void OnTheGround_WithCooldownReady_CanDash()
        {
            Assert.That(body.CanDash, Is.True);
        }

        [Test]
        public void InTheAir_CannotDash_EvenWithCooldownReady()
        {
            body.Physics.Jump(2.5f, 0.35f);

            Assert.That(body.DashReady, Is.True, "전제 — 쿨은 돌아 있다");
            Assert.That(body.CanDash, Is.False, "공중인데 대시 명령이 나간다 — 쿨만 탄다");
        }

        [Test]
        public void OnCooldown_CannotDash()
        {
            body.StartDashCooldown();

            Assert.That(body.CanDash, Is.False);
        }
    }
}
