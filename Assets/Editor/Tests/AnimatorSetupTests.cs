using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Prototype.EditorTools;

namespace Prototype.Tests
{
    /// <summary>
    /// 공용 컨트롤러 한 벌은 <b>시트 캐릭터</b>(동료 · 기준 적)가 같이 본다.
    /// 플레이어 · 보스 · 컷아웃 적은 그림이 달라 자기 컨트롤러를 갖되 상태 이름은 같다
    /// (컷아웃 적은 <c>CutoutEnemyPrefabTests</c>가 본다).
    /// </summary>
    public class AnimatorSetupTests
    {
        private const string ControllerPath = "Assets/Data/Animation/EntityAnimator.controller";

        /// <summary>공용 컨트롤러를 보는 프리팹.</summary>
        private static readonly string[] SharedControllerPrefabs =
        {
            // 경로가 아니라 컴포넌트로 찾는다 — 프리팹을 옮겨도 안 끊긴다.
            PrefabLocator.AllyPath,
            "Assets/Prefabs/Enemy/enemy.prefab",
        };

        /// <summary>몸이 있는 프리팹 전부. 컨트롤러가 무엇이든 배선 규칙은 같다.</summary>
        private static readonly string[] EntityPrefabs =
        {
            PrefabLocator.PlayerPath,
            PrefabLocator.AllyPath,
            "Assets/Prefabs/Enemy/enemy.prefab",
            "Assets/Prefabs/Enemy/Enemy_GoblinDagger.prefab",
            "Assets/Prefabs/Enemy/Enemy_GoblinBomber.prefab",
            "Assets/Prefabs/Enemy/Enemy_Hound.prefab",
            "Assets/Prefabs/Enemy/Enemy_Boss.prefab",
        };

        private static AnimatorController Controller()
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.That(c, Is.Not.Null, $"컨트롤러가 없다: {ControllerPath}");
            return c;
        }

        private static ChildAnimatorState[] States() => Controller().layers[0].stateMachine.states;

        private static Animator RootAnimator(string prefabPath)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.That(root, Is.Not.Null, $"프리팹이 없다: {prefabPath}");

            var animator = root.GetComponent<Animator>();
            Assert.That(animator, Is.Not.Null, $"{root.name}: 루트에 Animator가 없다");
            return animator;
        }

        [TestCaseSource(nameof(SharedControllerPrefabs))]
        public void SheetEntities_ShareOneController(string prefabPath)
        {
            Animator animator = RootAnimator(prefabPath);
            Assert.That(AssetDatabase.GetAssetPath(animator.runtimeAnimatorController),
                Is.EqualTo(ControllerPath), $"{animator.name}: 공용 컨트롤러를 안 본다");
        }

        [TestCaseSource(nameof(EntityPrefabs))]
        public void EveryEntityPrefab_WiresEntityAnimatorToRootAnimator(string prefabPath)
        {
            Animator animator = RootAnimator(prefabPath);
            Assert.That(animator.runtimeAnimatorController, Is.Not.Null, $"{animator.name}: Animator에 컨트롤러가 비었다");

            var entityAnimator = animator.GetComponent<EntityAnimator>();
            Assert.That(entityAnimator, Is.Not.Null, $"{animator.name}: EntityAnimator가 없다");

            // 직렬화된 animator 필드가 비면 Awake의 GetComponentInChildren 폴백에 기대게 된다.
            // 그 폴백은 자식 순서에 의존하므로 프리팹에서는 명시 배선을 강제한다.
            var so = new SerializedObject(entityAnimator);
            Assert.That(so.FindProperty("animator").objectReferenceValue, Is.SameAs(animator),
                $"{animator.name}: EntityAnimator.animator가 루트 Animator를 안 가리킨다");
        }

        /// <summary>
        /// AnimatorOverrideController의 인덱서 키는 <b>원본 클립의 이름</b>이다.
        /// Skill 스테이트에 다른 클립을 꽂으면 EntityAnimator.SwapSkillClip이 조용히 아무 일도 안 한다.
        /// </summary>
        [Test]
        public void SkillState_KeepsOverrideSlotClip()
        {
            ChildAnimatorState skill = States().Single(s => s.state.name == "Skill");
            Assert.That(skill.state.motion, Is.Not.Null, "Skill 스테이트에 모션이 비었다");
            Assert.That(skill.state.motion.name, Is.EqualTo(EntityAnimator.SkillSlotClip));
        }

        // 빙결 · 바인드는 재생 속도를 0으로 멈추고, 스턴은 색 · 게이지로만 표시한다(EntityAnimator.cs).
        private static readonly HashSet<Type> StatesWithoutAnimatorClip = new HashSet<Type>
        {
            typeof(StunState),
            typeof(FrozenState),
            typeof(AirBoundState),
        };

        /// <summary>
        /// EntityAnimator는 상태 클래스 이름에서 "State"를 떼어 Animator 스테이트를 찾는다.
        /// 못 찾으면 HasState 검사에 걸려 조용히 넘어가므로, 오타가 런타임에 드러나지 않는다.
        /// </summary>
        [Test]
        public void EveryEntityState_HasMatchingAnimatorState()
        {
            var names = new HashSet<string>(States().Select(s => s.state.name));

            IEnumerable<Type> stateTypes = typeof(EntityState).Assembly.GetTypes()
                .Where(t => !t.IsAbstract && typeof(EntityState).IsAssignableFrom(t)
                            && !typeof(IAnimatedState).IsAssignableFrom(t)
                            && !StatesWithoutAnimatorClip.Contains(t));

            foreach (Type t in stateTypes)
                Assert.That(names, Contains.Item(AnimatorStateName(t)),
                    $"{t.Name}에 대응하는 Animator 스테이트가 없다");
        }

        /// <summary>EntityAnimator.Apply와 같은 규칙. 스킬 계열은 전부 "Skill" 하나로 모인다.</summary>
        private static string AnimatorStateName(Type t)
        {
            if (typeof(SkillState).IsAssignableFrom(t)) return "Skill";
            return t.Name.EndsWith("State") ? t.Name.Substring(0, t.Name.Length - "State".Length) : t.Name;
        }

        /// <summary>
        /// Skill 스테이트만 모션을 확인하던 구멍. 컨트롤러 병합의 실제 산출물은
        /// 나머지 열 개 스테이트의 모션 배선이므로, 전부 비지 않았고 올바른 클립군을
        /// 가리키는지 여기서 같이 고정한다.
        /// </summary>
        [Test]
        public void EveryState_HasMotion_FromExpectedClipSet()
        {
            foreach (ChildAnimatorState s in States())
            {
                Assert.That(s.state.motion, Is.Not.Null, $"{s.state.name}: 모션이 비었다");
                Assert.That(
                    s.state.motion.name == EntityAnimator.SkillSlotClip ||
                    s.state.motion.name.StartsWith("Ally_"),
                    $"{s.state.name}: 모션 '{s.state.motion.name}'이 예상 클립군(Skill_Placeholder / Ally_*)이 아니다");
            }
        }
    }
}
