using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 주인공 평타 표가 손맛 규칙대로 저작돼 있는지 본다 — 숫자는 튜닝이라 크기만 본다.
    /// <list type="bullet">
    /// <item>연타는 <b>마지막 타만</b> 방향키 쪽으로 조금 나간다(<see cref="BasicAttackStage.advanceSpeed"/>).</item>
    /// <item>달리기 공격은 기본 판정보다 넓게 친다(<see cref="BasicAttackStage.hitboxScale"/>).</item>
    /// </list>
    /// </summary>
    public class HeroAttackDataTests
    {
        private const string HeroPrefab = "Assets/Prefabs/Player/Player.prefab";
        private const string HeroData = "Assets/Data/Resources/Party/Hero_Player.asset";

        [Test]
        public void Combo_OnlyTheLastHitSteps()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefab);
            Assert.That(prefab, Is.Not.Null, $"{HeroPrefab} 가 없다");

            BasicAttackProfile profile = prefab.GetComponentInChildren<BasicAttackProfile>(true);
            Assert.That(profile, Is.Not.Null, "주인공에 평타 표가 없다");
            Assert.That(profile.StageCount, Is.GreaterThan(1), "연타가 아니다");

            int last = profile.StageCount - 1;
            Assert.That(profile.AdvanceFor(last), Is.GreaterThan(0f), "마지막 타가 안 나간다");

            for (int i = 0; i < last; i++)
                Assert.That(profile.AdvanceFor(i), Is.EqualTo(0f), $"{i + 1}타가 나간다 — 마지막 타만 나가야 한다");
        }

        [Test]
        public void RunAttack_HitsWiderThanTheBasicBox()
        {
            var data = AssetDatabase.LoadAssetAtPath<PlayerData>(HeroData);
            Assert.That(data, Is.Not.Null, $"{HeroData} 가 없다");

            Assert.That(data.runAttack.hitboxScale, Is.GreaterThan(1f), "달리기 공격 판정이 기본 크기 그대로다");
        }

        /// <summary>숫자만 적히고 콜라이더에는 안 걸린 적이 있다 — 평타 판정이 상자가 아니라 캡슐이라서였다.</summary>
        [Test]
        public void RunAttack_ReallyWidensTheCollider_ThenRestoresIt()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefab);
            var data = AssetDatabase.LoadAssetAtPath<PlayerData>(HeroData);

            // 열려 있는 씬의 몸을 때리지 않게 멀리 세운다.
            GameObject go = Object.Instantiate(prefab, new Vector3(5000f, 0f, 5000f), Quaternion.identity);
            try
            {
                var hero = go.GetComponent<Entity>();
                Attack box = hero.BasicAttack;
                var capsule = box.GetComponent<CapsuleCollider>();
                Assert.That(capsule, Is.Not.Null, "평타 판정이 캡슐이 아니다 — 이 테스트를 새 모양에 맞출 것");

                // 에디트 모드는 Awake를 안 부른다. 기본 크기를 기억하도록 직접 부른다.
                typeof(Attack).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(box, null);
                float radius = capsule.radius, height = capsule.height;
                Vector3 at = box.transform.localPosition;
                float tip = at.z + radius;

                hero.ConfigureRunAttack(in data.runAttack);
                hero.RunAttack = true;
                box.Begin(hero.BuildBasicHit(0), default, hero.GetBasicStageHitbox(0));

                Assert.That(capsule.radius, Is.EqualTo(radius * data.runAttack.hitboxScale).Within(0.001f));
                Assert.That(box.transform.localPosition.z + capsule.radius, Is.GreaterThan(tip), "앞으로 더 안 닿는다");

                box.End();

                Assert.That(capsule.radius, Is.EqualTo(radius).Within(0.001f), "다음 평타가 넓은 채로 나간다");
                Assert.That(capsule.height, Is.EqualTo(height).Within(0.001f));
                Assert.That(box.transform.localPosition, Is.EqualTo(at));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
