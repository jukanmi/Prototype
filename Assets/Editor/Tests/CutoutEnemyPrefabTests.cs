using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Prototype.EditorTools;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 컷아웃 리그 적(도적 · 폭탄광 고블린, 사냥개)의 <b>구운 결과물</b> 검사. 굽던 빌더는 다 굽고 지웠다 —
    /// 아래 경로 · 값은 그때 구운 그대로다. 리그 · 클립 · 컨트롤러 배선은 셋 다 같은 규칙이고,
    /// 데이터 · 패턴 세부는 고블린만 본다.
    /// </summary>
    public class CutoutEnemyPrefabTests
    {
        private const string SpecialTelegraph = "Special_Telegraph";
        private const string SpecialActive = "Special_Active";
        private const float ExpireDamageScale = 0.5f;
        private const float VariantChance = 0.5f;

        private sealed class Spec
        {
            public string art, prefab, data, baseData;
        }

        private static readonly Spec Dagger = new Spec
        {
            art = "GoblinSoldier",
            prefab = "Assets/Prefabs/Enemy/Enemy_GoblinDagger.prefab",
            data = "Assets/Data/Enemy/Enemy_GoblinDagger.asset",
            baseData = "Assets/Data/Enemy/Enemy_Melee.asset",
        };

        private static readonly Spec Bomber = new Spec
        {
            art = "GoblinBomber",
            prefab = "Assets/Prefabs/Enemy/Enemy_GoblinBomber.prefab",
            data = "Assets/Data/Enemy/Enemy_GoblinBomber.asset",
            baseData = "Assets/Data/Enemy/Enemy_Ranged.asset",
        };

        private static readonly Spec Hound = new Spec
        {
            art = "Hound",
            prefab = "Assets/Prefabs/Enemy/Enemy_Hound.prefab",
            data = "Assets/Data/Enemy/Enemy_Hound.asset",
        };

        /// <summary>고블린 둘 — 데이터 · 패턴 세부까지 본다.</summary>
        private static readonly string[] Prefabs = { Dagger.prefab, Bomber.prefab };

        /// <summary>컷아웃 리그 전부 — 리그 · 클립 · 컨트롤러 배선만 본다.</summary>
        private static readonly string[] RigPrefabs = { Dagger.prefab, Bomber.prefab, Hound.prefab };

        private static GameObject Load(string path)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(root, Is.Not.Null, $"{path} 가 없다");
            return root;
        }

        private static Spec SpecOf(string path)
            => path == Dagger.prefab ? Dagger : path == Bomber.prefab ? Bomber : Hound;

        [TestCaseSource(nameof(RigPrefabs))]
        public void Controller_HasEverySharedState_AndSpecialStates(string path)
        {
            GameObject root = Load(path);
            var controller = root.GetComponent<Animator>().runtimeAnimatorController as AnimatorController;
            Assert.That(controller, Is.Not.Null, $"{root.name}: 컨트롤러가 없다");

            var names = controller.layers[0].stateMachine.states.Select(s => s.state.name).ToList();
            foreach (string shared in CutoutRigBuilder.SharedStateNames("Assets/Data/Animation/EntityAnimator.controller"))
                Assert.That(names, Contains.Item(shared), $"{root.name}: 공용 상태 '{shared}'가 없다 — 그 상태에서 직전 자세로 굳는다");

            Assert.That(names, Contains.Item(SpecialTelegraph));
            Assert.That(names, Contains.Item(SpecialActive));

            foreach (var s in controller.layers[0].stateMachine.states)
            {
                Assert.That(s.state.motion, Is.Not.Null, $"{s.state.name}: 모션이 비었다");
                Assert.That(s.state.writeDefaultValues, Is.False, $"{s.state.name}: writeDefaultValues가 켜져 있다");
            }
        }

        [TestCaseSource(nameof(RigPrefabs))]
        public void EveryCurvePath_ResolvesInRig(string path)
        {
            GameObject root = Load(path);
            RuntimeAnimatorController controller = root.GetComponent<Animator>().runtimeAnimatorController;

            foreach (AnimationClip clip in controller.animationClips)
            {
                var bindings = AnimationUtility.GetCurveBindings(clip)
                    .Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip));
                foreach (EditorCurveBinding b in bindings)
                    Assert.That(string.IsNullOrEmpty(b.path) ? root.transform : root.transform.Find(b.path), Is.Not.Null,
                        $"{root.name} / {clip.name}: 경로 '{b.path}'가 계층에 없다 ({b.propertyName})");
            }
        }

        [TestCaseSource(nameof(RigPrefabs))]
        public void EveryClip_KeysEverySlotSprite(string path)
        {
            // 규격 3.4 "모든 클립에 모든 커브" — 빠지면 공격에서 바뀐 입이 걷기에서도 남는다.
            GameObject root = Load(path);
            var visual = root.transform.Find(CutoutRigBuilder.SpritePath).GetComponent<LayeredCharacterVisual>();
            Assert.That(visual, Is.Not.Null);

            var parts = new SerializedObject(visual).FindProperty("parts");
            RuntimeAnimatorController controller = root.GetComponent<Animator>().runtimeAnimatorController;

            foreach (AnimationClip clip in controller.animationClips.Distinct())
            {
                var spritePaths = new HashSet<string>(AnimationUtility.GetObjectReferenceCurveBindings(clip)
                    .Where(b => b.propertyName == "m_Sprite").Select(b => b.path));

                for (int i = 0; i < parts.arraySize; i++)
                {
                    var part = (SpriteRenderer)parts.GetArrayElementAtIndex(i).objectReferenceValue;
                    string partPath = AnimationUtility.CalculateTransformPath(part.transform, root.transform);
                    Assert.That(spritePaths, Contains.Item(partPath), $"{clip.name}: 부위 '{part.name}'의 그림 키가 없다");
                }
            }
        }

        [TestCaseSource(nameof(RigPrefabs))]
        public void Rig_IsWiredToProxy_AndUntinted(string path)
        {
            GameObject root = Load(path);
            Transform sprite = root.transform.Find(CutoutRigBuilder.SpritePath);
            var proxy = sprite.GetComponent<SpriteRenderer>();
            var visual = new SerializedObject(sprite.GetComponent<LayeredCharacterVisual>());

            Assert.That(visual.FindProperty("source").objectReferenceValue, Is.SameAs(proxy));
            Assert.That(proxy.color, Is.EqualTo(Color.white), "원본 적의 몸 틴트가 부위로 복사된다");

            Transform orient = sprite.Find(SpecOf(path).art + "Rig/Orient");
            Assert.That(orient, Is.Not.Null, "원본 방향 보정 노드가 없다");
            Assert.That(orient.localScale.x, Is.EqualTo(-1f), "원본(고블린 · 사냥개)은 왼쪽을 본다");
        }

        [TestCaseSource(nameof(Prefabs))]
        public void Data_PointsToOriginalStats_AndUsesAttackTurn(string path)
        {
            GameObject root = Load(path);
            Spec spec = SpecOf(path);

            var data = AssetDatabase.LoadAssetAtPath<EnemyData>(spec.data);
            Assert.That(data, Is.Not.Null);
            Assert.That(data.statSource, Is.SameAs(AssetDatabase.LoadAssetAtPath<EnemyData>(spec.baseData)));
            Assert.That(data.prefab, Is.SameAs(root));
            Assert.That(data.specialOnAttackTurn, Is.True);
            Assert.That(data.specialRange, Is.EqualTo(0f), "평타 사거리 밖에서 따로 나가면 공격 빈도가 늘어난다");
            Assert.That(data.specialInterval, Is.GreaterThan(data.statSource.attackInterval),
                "특수 쿨이 평타 쿨보다 짧으면 평타가 한 번도 안 나간다");
            Assert.That(data.specialInterval / data.statSource.attackInterval, Is.InRange(2.01f, 3f),
                "추가 공격은 세 번에 한 번이다. 원본의 평타 쿨을 바꾸면 특수 쿨도 2.5배로 맞춘다");

            Assert.That(root.GetComponent<Enemy>().Data, Is.SameAs(data));
        }

        [TestCaseSource(nameof(Prefabs))]
        public void Pattern_UsesSpecialStates(string path)
        {
            GameObject root = Load(path);
            var action = root.GetComponent<EnemyPatternAction>();
            Assert.That(action, Is.Not.Null);
            Assert.That(action.Count, Is.EqualTo(1));

            EnemyPattern p = action.Patterns[0];
            Assert.That(p.telegraphClip, Is.EqualTo(SpecialTelegraph));
            Assert.That(p.activeClip, Is.EqualTo(SpecialActive));
            Assert.That(p.firstHitDelay, Is.GreaterThan(0f).And.LessThan(p.active), "판정이 발동 구간 안에 있어야 한다");
        }

        [Test]
        public void Dagger_HeavyHitbox_IsABoxOnTheBody()
        {
            GameObject root = Load(Dagger.prefab);
            EnemyPattern p = root.GetComponent<EnemyPatternAction>().Patterns[0];

            Assert.That(p.hitbox, Is.Not.Null, "강타 전용 히트박스가 없다");
            Assert.That(p.hitbox.GetComponent<BoxCollider>(), Is.Not.Null, "바닥 범위 표시는 상자만 읽는다");
            Assert.That(p.hitbox.transform.IsChildOf(root.transform), Is.True);
            Assert.That(p.throwProjectile, Is.Null);
        }

        [Test]
        public void Bomber_ThrowsBombs()
        {
            GameObject root = Load(Bomber.prefab);
            EnemyPattern p = root.GetComponent<EnemyPatternAction>().Patterns[0];
            BasicAttackProfile profile = root.GetComponent<BasicAttackProfile>();

            Assert.That(p.throwProjectile, Is.Not.Null, "곡사 폭탄 투사체가 없다");
            Assert.That(p.blastRadius, Is.GreaterThan(0f));
            Assert.That(p.arcHeight, Is.GreaterThan(0f));
            Assert.That(profile.ProjectileBlast, Is.GreaterThan(0f), "평타 폭탄이 안 터진다");

            // 폭발 연출 · 사거리 끝/벽 폭발 배선 (docs/Bomb_Explosion_Plan.md)
            Assert.That(profile.ProjectileBurst, Is.True, "평타 폭탄에 폭발 중심 연출이 꺼져 있다");
            Assert.That(profile.ProjectileDetonateOnExpire, Is.True, "평타 폭탄이 사거리 끝 · 벽에서 안 터진다");
            Assert.That(profile.ProjectileExpireDamageScale, Is.EqualTo(ExpireDamageScale));
            Assert.That(profile.ProjectileBlastVfx.castClip, Is.Not.Null, "평타 폭탄의 폭발 시트가 비어 있다");
            Assert.That(profile.ProjectileBlastVfx.castClip.IsValid, Is.True);
            Assert.That(profile.ProjectileBlastVfx.castClip.useSkillColor, Is.True, "폭발 시트에 주황 틴트가 먹어야 한다");

            Assert.That(p.throwBurst, Is.True, "곡사 폭탄에 폭발 중심 연출이 꺼져 있다");
            Assert.That(p.blastVfx.castClip, Is.Not.Null, "곡사 폭탄의 폭발 시트가 비어 있다");
            Assert.That(p.blastVfx.castClip.IsValid, Is.True);

            var data = AssetDatabase.LoadAssetAtPath<EnemyData>(Bomber.data);
            Assert.That(data.basicProjectile, Is.SameAs(p.throwProjectile), "평타와 곡사가 같은 폭탄을 던진다");
        }

        [TestCase("Assets/Prefabs/StageDirector.prefab")]
        [TestCase("Assets/Prefabs/StageRunner.prefab")]
        public void Spawners_HaveVariants(string path)
        {
            Load(Dagger.prefab);

            var spawner = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<EnemySpawnService>(true);
            Assert.That(spawner.VariantFor(EnemyRole.Melee),
                Is.SameAs(AssetDatabase.LoadAssetAtPath<EnemyData>(Dagger.data)));
            Assert.That(spawner.VariantFor(EnemyRole.Ranged),
                Is.SameAs(AssetDatabase.LoadAssetAtPath<EnemyData>(Bomber.data)));
            Assert.That(spawner.VariantFor(EnemyRole.Charger), Is.Null, "돌진 자리는 바뀌지 않는다");
            Assert.That(spawner.VariantFor(EnemyRole.Boss), Is.Null, "보스 자리는 바뀌지 않는다");
            Assert.That(spawner.VariantChance, Is.EqualTo(VariantChance));
        }

        /// <summary>원본 칸에 변형을 넣으면 확률이 무의미해지고, 기본 · 궁수 고블린이 영영 안 나온다.</summary>
        [TestCase("Assets/Prefabs/StageDirector.prefab")]
        [TestCase("Assets/Prefabs/StageRunner.prefab")]
        public void Spawners_OriginalSlots_HoldOriginals(string path)
        {
            var spawner = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<EnemySpawnService>(true);
            Assert.That(spawner.DataFor(EnemyRole.Melee),
                Is.SameAs(AssetDatabase.LoadAssetAtPath<EnemyData>(Dagger.baseData)));
            Assert.That(spawner.DataFor(EnemyRole.Ranged),
                Is.SameAs(AssetDatabase.LoadAssetAtPath<EnemyData>(Bomber.baseData)));
            Assert.That(spawner.CanSpawn(EnemyRole.Melee), Is.True);
            Assert.That(spawner.CanSpawn(EnemyRole.Ranged), Is.True);
        }

        /// <summary>궁수는 폭탄광 프리팹을 같이 쓴다 — 데이터를 넣으면 폭발이 꺼지고 화살이 나가야 한다.</summary>
        [Test]
        public void Archer_OnBomberPrefab_ShootsWithoutBlast()
        {
            var archer = AssetDatabase.LoadAssetAtPath<EnemyData>(Bomber.baseData);
            GameObject body = Object.Instantiate(archer.prefab);
            try
            {
                body.GetComponent<Enemy>().ApplyData(archer);
                var profile = body.GetComponent<BasicAttackProfile>();

                Assert.That(profile.Projectile, Is.SameAs(archer.basicProjectile));
                Assert.That(profile.ProjectileBlast, Is.EqualTo(0f));
                Assert.That(profile.ProjectileBurst, Is.False);
                Assert.That(profile.ProjectileDetonateOnExpire, Is.False);
            }
            finally { Object.DestroyImmediate(body); }
        }

        /// <summary>튜토리얼은 정해진 적으로 조작을 가르친다 — 변형 확률이 씬에서 0으로 덮여 있어야 한다.</summary>
        [TestCase("Assets/Scenes/Tutorial/Tutorial_01.unity")]
        [TestCase("Assets/Scenes/Tutorial/Tutorial_02.unity")]
        [TestCase("Assets/Scenes/Tutorial/Tutorial_03.unity")]
        [TestCase("Assets/Scenes/Tutorial/Tutorial_04.unity")]
        public void TutorialScenes_DisableVariants(string scenePath)
        {
            string text = File.ReadAllText(scenePath);
            int at = text.IndexOf("propertyPath: variantChance", System.StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThanOrEqualTo(0), $"{scenePath}: variantChance 덮어쓰기가 없다 — 고블린이 섞여 나온다");

            string value = text.Substring(at).Split('\n')[1].Trim();
            Assert.That(value, Is.EqualTo("value: 0"), $"{scenePath}: variantChance가 0이 아니다");
        }
    }
}
