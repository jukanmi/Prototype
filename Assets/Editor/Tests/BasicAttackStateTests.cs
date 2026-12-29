using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Prototype.Tests
{
    public class BasicAttackStateTests
    {
        [UnityTearDown]
        public IEnumerator LeavePlayMode()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator GroundAttack_ZeroWindupOpensHitboxOnFirstAndNextStage()
        {
            yield return new EnterPlayMode();

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player.prefab");
            var player = Object.Instantiate(prefab, new Vector3(1000f, 0f, 1000f), Quaternion.identity)
                .GetComponent<Player>();
            var stateMachine = player.StateMachine;
            var hitbox = player.BasicAttack;

            // The authored 0.1-second windup still delays the first hit.
            Assert.That(stateMachine.TryChangeState(player.AttackState), Is.True);
            stateMachine.Tick(0.05f);
            Assert.That(hitbox.IsActive, Is.False);
            stateMachine.Tick(0.06f);
            Assert.That(hitbox.IsActive, Is.True);
            int delayedSwing = hitbox.HitData.basicSwing;
            stateMachine.Tick(0.3f);
            Assert.That(stateMachine.CurState, Is.SameAs(player.IdleState));
            Assert.That(hitbox.IsActive, Is.False);

            var immediateStage = new BasicAttackStage { windup = 0f, activeEnd = 0.2f, total = 0.32f };
            player.ConfigureBasicCombo(new[] { immediateStage, immediateStage });

            Assert.That(stateMachine.TryChangeState(player.AttackState), Is.True);
            Assert.That(hitbox.IsActive, Is.True, "The first swing must open its hitbox during state entry.");
            int firstSwing = hitbox.HitData.basicSwing;
            Assert.That(firstSwing, Is.Not.EqualTo(delayedSwing));
            stateMachine.Tick(0.05f);
            Assert.That(hitbox.HitData.basicSwing, Is.EqualTo(firstSwing), "The first tick must not fire a second time.");

            player.BufferAttack(0.25f);
            stateMachine.Tick(0.16f);
            Assert.That(player.AttackState.Stage, Is.EqualTo(1));
            Assert.That(hitbox.IsActive, Is.True, "The follow-up swing must open its hitbox during the combo transition.");
            int secondSwing = hitbox.HitData.basicSwing;
            Assert.That(secondSwing, Is.Not.EqualTo(firstSwing));
            stateMachine.Tick(0.05f);
            Assert.That(hitbox.HitData.basicSwing, Is.EqualTo(secondSwing));
            stateMachine.Tick(0.16f);
            Assert.That(hitbox.IsActive, Is.False, "The hitbox must close at activeEnd.");
        }
    }
}
