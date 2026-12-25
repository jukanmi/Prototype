using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

namespace Prototype.Tests
{
    /// <summary>
    /// 액션 자산이 <see cref="InputActionNames"/>가 기대하는 모양 그대로인지 본다.
    ///
    /// 입력은 코드가 아니라 자산에 들어 있어서 컴파일러가 안 잡아 준다.
    /// 인스펙터에서 액션 이름 하나 고치면 런타임에 조용히 죽는 걸
    /// 여기서 잡는 게 이 파일의 전부다.
    /// </summary>
    public class InputActionAssetTests
    {
        private const string AssetPath = "Assets/Settings/InputSystem_Actions.inputactions";

        private InputActionAsset asset;

        [SetUp]
        public void SetUp()
        {
            asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            Assert.That(asset, Is.Not.Null, $"{AssetPath} 를 못 찾았다.");
        }

        private InputActionMap Map(string name)
        {
            InputActionMap map = asset.FindActionMap(name);
            Assert.That(map, Is.Not.Null, $"맵 '{name}' 이 자산에 없다.");
            return map;
        }

        private InputAction Action(string mapName, string actionName)
        {
            InputAction action = Map(mapName).FindAction(actionName);
            Assert.That(action, Is.Not.Null, $"액션 '{mapName}/{actionName}' 이 자산에 없다.");
            return action;
        }

        private static IEnumerable<string> KeyboardPaths(InputAction action)
            => action.bindings.Where(b => !InputBindingUtility.IsGamepad(b)).Select(b => b.path);

        // ── 맵 · 액션이 전부 있는가 ─────────────────────────

        [Test]
        public void AllExpectedMaps_Exist()
        {
            Assert.That(asset.actionMaps.Select(m => m.name),
                Is.EquivalentTo(new[]
                {
                    InputActionNames.Gameplay.Map,
                    InputActionNames.BulletTime.Map,
                    InputActionNames.UI.Map,
                }));
        }

        [Test]
        public void GameplayMap_HasAllActions()
        {
            var expected = new List<string>
            {
                InputActionNames.Gameplay.Move,
                InputActionNames.Gameplay.Attack,
                InputActionNames.Gameplay.Jump,
                InputActionNames.Gameplay.Dash,
                InputActionNames.Gameplay.BulletTime,
                InputActionNames.Gameplay.Interact,
                InputActionNames.Gameplay.Assault,
            };

            Assert.That(Map(InputActionNames.Gameplay.Map).actions.Select(a => a.name),
                Is.EquivalentTo(expected));
        }

        [Test]
        public void Assault_HasItsOwnKey_ApartFromTheEditor()
        {
            // 총공격은 키를 눌러야만 나간다. 편집창 키(E)와 한 키를 쓰면 "열기"와 "쏘기"가 한 번에 터진다.
            InputAction assault = Action(InputActionNames.Gameplay.Map, InputActionNames.Gameplay.Assault);
            InputAction editor = Action(InputActionNames.Gameplay.Map, InputActionNames.Gameplay.BulletTime);

            Assert.That(assault.type, Is.EqualTo(InputActionType.Button));
            Assert.That(KeyboardPaths(assault), Is.EquivalentTo(new[] { "<Keyboard>/space" }));
            Assert.That(assault.bindings.Select(b => b.path).Intersect(editor.bindings.Select(b => b.path)), Is.Empty);
        }

        [Test]
        public void BulletTimeMap_HasOnlyNavigate()
        {
            // 편집창 칸 이동(Navigate) 하나뿐이다. 액션을 더 두면 같은 키가
            // Navigate와 겹쳐 한 번 누른 키가 두 액션을 함께 터뜨린다.
            Assert.That(Map(InputActionNames.BulletTime.Map).actions.Select(a => a.name),
                Is.EquivalentTo(new[] { InputActionNames.BulletTime.Navigate }));
        }

        [Test]
        public void CardNavigate_IsNotBoundToMouse()
        {
            // 카드 조작 중 마우스는 드래그 앤 드롭이 쓴다. 액션에 묶으면
            // 아무 데나 클릭해도 카드가 집히거나 놓인다.
            InputAction navigate = Action(InputActionNames.BulletTime.Map, InputActionNames.BulletTime.Navigate);

            Assert.That(navigate.bindings.Select(b => b.path), Has.None.StartsWith("<Mouse>"));
        }

        [Test]
        public void UIMap_HasNavigateAndSubmit()
        {
            // 레벨업 보상 창이 키보드로 굴러가려면 이 둘이 있어야 한다.
            // PlayerInputController 는 이름으로 잡으므로 자산에서 사라지면 거기서 예외로 터진다.
            Assert.That(Action(InputActionNames.UI.Map, InputActionNames.UI.Navigate), Is.Not.Null);
            Assert.That(Action(InputActionNames.UI.Map, InputActionNames.UI.Submit), Is.Not.Null);
        }

        [Test]
        public void UIMap_HasCancel()
        {
            Assert.That(Action(InputActionNames.UI.Map, InputActionNames.UI.Cancel), Is.Not.Null);
        }

        [Test]
        public void BulletTime_HasASingleKey()
        {
            // The original bullet-time action handles both entry and execution.
            InputAction action = Action(InputActionNames.Gameplay.Map, InputActionNames.Gameplay.BulletTime);

            Assert.That(KeyboardPaths(action), Is.EquivalentTo(new[] { "<Keyboard>/e" }));
        }

        [Test]
        public void ExecuteAction_IsAbsent_BulletTimeRetainsItsOriginalBinding()
        {
            Assert.That(Map(InputActionNames.Gameplay.Map).FindAction("Execute", false), Is.Null);
            Assert.That(KeyboardPaths(Action(InputActionNames.Gameplay.Map, InputActionNames.Gameplay.BulletTime)),
                Is.EquivalentTo(new[] { "<Keyboard>/e" }));
        }

        [Test]
        public void CompanionSummonActions_AreAbsent()
        {
            Assert.That(Map(InputActionNames.Gameplay.Map).FindAction("Swap", false), Is.Null);
            Assert.That(Map(InputActionNames.Gameplay.Map).FindAction("UniqueSkill", false), Is.Null);
        }

        // ── 컴포지트 모양 ───────────────────────────────────

        [TestCase(InputActionNames.Gameplay.Map, InputActionNames.Gameplay.Move)]
        [TestCase(InputActionNames.BulletTime.Map, InputActionNames.BulletTime.Navigate)]
        public void Vector2Action_IsCompositeWithFourParts(string mapName, string actionName)
        {
            InputAction action = Action(mapName, actionName);

            Assert.That(action.expectedControlType, Is.EqualTo("Vector2"));

            // 파트가 4개여야 리바인드 UI가 상하좌우를 따로 바꿀 수 있다.
            // 컴포지트를 통째로 하나의 바인딩으로 두면 WASD 를 영영 못 고친다.
            // 파트 이름의 대소문자는 유니티 UI에서 손으로 고치면 흔들린다. 런타임 조회도
            // 대소문자를 안 가리므로 여기서도 맞춰 준다.
            var parts = action.bindings
                .Where(b => b.isPartOfComposite)
                .Select(b => b.name.ToLowerInvariant())
                .ToList();
            Assert.That(parts, Is.EquivalentTo(new[] { "up", "down", "left", "right" }),
                $"{mapName}/{actionName} 컴포지트 파트가 상하좌우 4개가 아니다.");

            Assert.That(action.bindings.Count(b => b.isComposite), Is.EqualTo(1));
        }

        // ── 기본 키가 README 조작표와 맞는가 ────────────────

        [TestCase(InputActionNames.Gameplay.Attack, "<Keyboard>/j")]
        [TestCase(InputActionNames.Gameplay.Jump, "<Keyboard>/k")]
        [TestCase(InputActionNames.Gameplay.Dash, "<Keyboard>/leftShift")]
        [TestCase(InputActionNames.Gameplay.BulletTime, "<Keyboard>/e")]
        [TestCase(InputActionNames.Gameplay.Interact, "<Keyboard>/f")]
        [TestCase(InputActionNames.Gameplay.Assault, "<Keyboard>/space")]
        public void GameplayDefaultBinding_MatchesDocumentedKey(string actionName, string path)
        {
            InputAction action = Action(InputActionNames.Gameplay.Map, actionName);
            Assert.That(action.bindings.Select(b => b.path), Does.Contain(path));
        }

        [Test]
        public void MoveDefault_IsWasd()
        {
            InputAction move = Action(InputActionNames.Gameplay.Map, InputActionNames.Gameplay.Move);

            Assert.That(move.bindings.Where(b => b.isPartOfComposite).Select(b => b.path),
                Is.EquivalentTo(new[]
                {
                    "<Keyboard>/w", "<Keyboard>/s", "<Keyboard>/a", "<Keyboard>/d",
                }));
        }

        // ── 게임패드 ────────────────────────────────────────

        [TestCase(InputActionNames.Gameplay.Move, "<Gamepad>/leftStick")]
        [TestCase(InputActionNames.Gameplay.Move, "<Gamepad>/dpad")]
        [TestCase(InputActionNames.Gameplay.Attack, "<Gamepad>/buttonWest")]
        [TestCase(InputActionNames.Gameplay.Jump, "<Gamepad>/buttonSouth")]
        [TestCase(InputActionNames.Gameplay.Dash, "<Gamepad>/buttonEast")]
        [TestCase(InputActionNames.Gameplay.Interact, "<Gamepad>/buttonNorth")]
        [TestCase(InputActionNames.Gameplay.Assault, "<Gamepad>/rightShoulder")]
        [TestCase(InputActionNames.Gameplay.BulletTime, "<Gamepad>/leftShoulder")]
        public void GamepadBinding_IsInTheGamepadScheme(string actionName, string path)
        {
            // 그룹이 비거나 틀리면 PlayerInput이 스킴을 바꿀 때 이 버튼만 조용히 죽는다.
            InputBinding binding = Action(InputActionNames.Gameplay.Map, actionName).bindings.Single(b => b.path == path);
            Assert.That(binding.groups, Is.EqualTo(ActiveInput.GamepadScheme));
            Assert.That(asset.FindControlScheme(ActiveInput.GamepadScheme), Is.Not.Null);
        }

        [Test]
        public void GameplayGamepadButtons_AreAllDifferent()
        {
            Assert.That(Map(InputActionNames.Gameplay.Map).bindings.Where(InputBindingUtility.IsGamepad).Select(b => b.path),
                Is.Unique);
        }

        [Test]
        public void Pause_IsNotOnAGameplayGamepadButton()
        {
            // B(취소)는 전투에서 대시다. 일시정지가 전투 버튼과 겹치면 누를 때마다 창이 뜬다.
            var pause = Action(InputActionNames.UI.Map, InputActionNames.UI.Pause).bindings.Select(b => b.path).ToList();

            Assert.That(pause, Is.EquivalentTo(new[] { "<Keyboard>/escape", "<Gamepad>/start" }));
            Assert.That(Map(InputActionNames.Gameplay.Map).bindings.Select(b => b.path).Intersect(pause), Is.Empty);
        }

        // ── UI 맵이 게임플레이를 침범하지 않는가 ────────────

        [Test]
        public void UINavigate_DoesNotUseWasd()
        {
            // 이 자산을 InputSystemUIInputModule 에 물리면 UI/Navigate 가 항상 살아 있다.
            // 유니티 템플릿 기본값이 WASD 라, 그대로 두면 전투 중 이동키가 UI 포커스까지 움직인다.
            InputAction navigate = Map(InputActionNames.UI.Map).FindAction("Navigate");
            Assert.That(navigate, Is.Not.Null);

            var wasd = new[] { "<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d" };
            var overlap = navigate.bindings.Select(b => b.path).Intersect(wasd).ToList();

            Assert.That(overlap, Is.Empty, $"UI/Navigate 가 이동키를 물고 있다: {string.Join(", ", overlap)}");
        }
    }
}
