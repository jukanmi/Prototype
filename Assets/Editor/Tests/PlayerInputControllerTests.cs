using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Prototype.Tests
{
    /// <summary>
    /// PlayerInputController의 배선을 본다 — 액션 이름이 전부 풀리는가, 맵이 켜지는가,
    /// Instance 수명이 맞는가.
    ///
    /// 실제 키를 눌러 보는 테스트는 없다. 그러려면 Input System의 <c>InputTestFixture</c>가
    /// 필요한데, 그건 별도 어셈블리(Unity.InputSystem.TestFramework)라 asmdef 없이는 참조를 못 건다.
    /// 게임 코드가 asmdef로 쪼개지기 전까지는 여기까지가 한계다.
    /// </summary>
    public class PlayerInputControllerTests
    {
        private const string AssetPath = "Assets/Settings/InputSystem_Actions.inputactions";

        private GameObject rig;
        private InputActionAsset actions;
        private PlayerInputController controller;

        [SetUp]
        public void SetUp()
        {
            var source = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            Assert.That(source, Is.Not.Null, $"{AssetPath} 를 못 찾았다.");

            // 프로젝트 자산을 직접 쓰면 테스트가 맵을 켜고 끈 흔적이 에셋에 남는다. 복제해서 쓴다.
            actions = Object.Instantiate(source);
            actions.name = source.name;

            // 비활성으로 만들어 두고 조립한다 — 활성 상태면 AddComponent 하는 순간 Awake가 돌아
            // PlayerInput에 자산을 넣기도 전에 PlayerInputController가 먼저 깨어난다.
            rig = new GameObject("InputRig");
            rig.SetActive(false);

            var playerInput = rig.AddComponent<PlayerInput>();
            playerInput.actions = actions;
            playerInput.defaultActionMap = InputActionNames.Gameplay.Map;

            controller = rig.AddComponent<PlayerInputController>();

            // PlayerInput은 디바이스 짝짓기에 실패하면 로그를 남긴다. 테스트 러너가 그걸
            // 실패로 세지 않도록 조립 구간에만 잠깐 막는다.
            LogAssert.ignoreFailingMessages = true;
            rig.SetActive(true);
            EditModeLifecycle.AwakeComponent(controller);
            LogAssert.ignoreFailingMessages = false;
        }

        [TearDown]
        public void TearDown()
        {
            if (rig != null) EditModeLifecycle.DestroyWithLifecycle(rig);
            if (actions != null) Object.DestroyImmediate(actions);
        }

        // ── 수명 ────────────────────────────────────────────

        [Test]
        public void Awake_SetsInstance()
        {
            Assert.That(PlayerInputController.Instance, Is.SameAs(controller));
        }

        [Test]
        public void Destroy_ClearsInstance()
        {
            EditModeLifecycle.DestroyWithLifecycle(rig);
            rig = null;

            // 남아 있으면 씬을 다시 로드한 뒤 UI가 죽은 컨트롤러를 붙들고 입력을 못 읽는다.
            Assert.That(PlayerInputController.Instance, Is.Null);
        }

        // ── 배선 ────────────────────────────────────────────

        [Test]
        public void Actions_IsThePlayerInputAsset()
        {
            // 직렬화한 자산을 따로 들고 있으면 런타임 리바인드가 다른 인스턴스에 얹혀
            // 화면에 보이는 키와 실제로 먹는 키가 갈린다.
            Assert.That(controller.Actions, Is.SameAs(rig.GetComponent<PlayerInput>().actions));
        }

        [Test]
        public void Enable_EnablesGameplayAndUiMaps()
        {
            Assert.That(controller.Actions.FindActionMap(InputActionNames.Gameplay.Map).enabled, Is.True);
            Assert.That(controller.Actions.FindActionMap(InputActionNames.UI.Map).enabled, Is.True);
        }

        [Test]
        public void Enable_LeavesBulletTimeMapsClosed()
        {
            // 카드 조작 맵은 InputMapSwitcher가 총공격 편집창을 보고 연다.
            // 여기서 켜 두면 실시간 전투 중 이동키가 편집창 이동으로도 먹는다.
            Assert.That(controller.Actions.FindActionMap(InputActionNames.BulletTime.Map).enabled, Is.False);
        }

        [Test]
        public void Disable_LeavesUiMapAlone()
        {
            EditModeLifecycle.DisableComponent(controller);

            // UI 맵은 InputSystemUIInputModule과 공유한다. 같이 끄면 화면 버튼이 전부 죽는다.
            Assert.That(controller.Actions.FindActionMap(InputActionNames.UI.Map).enabled, Is.True);
            Assert.That(controller.Actions.FindActionMap(InputActionNames.Gameplay.Map).enabled, Is.False);
        }

        // ── 맵 개폐 ─────────────────────────────────────────

        [Test]
        public void BulletTimeMapEnabled_TogglesTheMap()
        {
            controller.BulletTimeMapEnabled = true;
            Assert.That(controller.Actions.FindActionMap(InputActionNames.BulletTime.Map).enabled, Is.True);
            Assert.That(controller.BulletTimeMapEnabled, Is.True);

            controller.BulletTimeMapEnabled = false;
            Assert.That(controller.Actions.FindActionMap(InputActionNames.BulletTime.Map).enabled, Is.False);
            Assert.That(controller.BulletTimeMapEnabled, Is.False);
        }



        [Test]
        public void ReEnablingCardMap_DoesNotReportPhantomStep()
        {
            // 맵을 다시 켠 첫 프레임은 기준값을 새로 잡고 스텝을 내지 않는다.
            // 안 그러면 조준을 마치고 돌아오는 순간 W를 쥐고 있던 손이 곧바로
            // 조준으로 되튀거나, 카드 한 칸이 공짜로 넘어간다.
            controller.BulletTimeMapEnabled = true;
            controller.BulletTimeMapEnabled = false;
            controller.BulletTimeMapEnabled = true;

            Assert.That(controller.NavigateStep, Is.EqualTo(Vector2Int.zero));
        }

        // ── 무입력 기본값 ───────────────────────────────────




        [Test]
        public void NoInput_NavigateStepIsZero()
        {
            Assert.That(controller.NavigateStep, Is.EqualTo(Vector2Int.zero));
        }

        [Test]
        public void NoInput_UiNavigateStepIsZero()
        {
            Assert.That(controller.UiNavigateStep, Is.EqualTo(Vector2Int.zero));
        }

        [Test]
        public void NoInput_UiSubmitIsNotPressed()
        {
            Assert.That(controller.UiSubmitPressed, Is.False);
        }

        [Test]
        public void ResyncUiNavigate_DoesNotReportPhantomStep()
        {
            // 모달이 뜨는 순간 이미 눌려 있던 방향키는 첫 스텝으로 치지 않는다.
            // 안 그러면 창을 띄운 그 손이 커서를 한 칸 공짜로 밀고 들어간다.
            controller.ResyncUiNavigate();

            Assert.That(controller.UiNavigateStep, Is.EqualTo(Vector2Int.zero));
        }

        [Test]
        public void UiNavigate_SurvivesGameplaySuspend()
        {
            // 모달이 조작을 잠그는 동안에도 커서는 움직여야 한다. UI 맵은 잠그지 않는다.
            controller.GameplaySuspended = true;

            Assert.That(controller.UiNavigateStep, Is.EqualTo(Vector2Int.zero));
            Assert.That(controller.UiSubmitPressed, Is.False);

            controller.GameplaySuspended = false;
        }

        [Test]
        public void SetSuspended_ClosingUpperWindow_KeepsLowerWindowLock()
        {
            // 상점 위에 설정 창을 띄웠다 닫는다. 상점이 아직 떠 있으니 몸은 계속 잠겨 있어야 한다.
            InputActionMap gameplay = controller.Actions.FindActionMap(InputActionNames.Gameplay.Map);

            PlayerInputController.SetSuspended(true, "Shop");
            PlayerInputController.SetSuspended(true, "Pause");
            PlayerInputController.SetSuspended(false, "Pause");

            Assert.That(controller.GameplaySuspended, Is.True);
            Assert.That(gameplay.enabled, Is.False);

            PlayerInputController.SetSuspended(false, "Shop");

            Assert.That(controller.GameplaySuspended, Is.False);
            Assert.That(gameplay.enabled, Is.True);
        }

        [Test]
        public void SetSuspended_SameOwnerTwice_ReleasesOnce()
        {
            // 일시정지 창은 떠 있는 동안 매 프레임 다시 잠근다. 횟수로 세면 영영 안 풀린다.
            PlayerInputController.SetSuspended(true);
            PlayerInputController.SetSuspended(true);
            PlayerInputController.SetSuspended(false);

            Assert.That(controller.GameplaySuspended, Is.False);
        }

        [Test]
        public void Menu_WhileSuspended_ReadsWithoutThrowing_AndIsIdle()
        {
            // 창이 떠 있는 동안(조작 잠금) 메뉴 커서 · 결정을 읽는다. 상호작용 키는 Gameplay 맵이
            // 꺼진 채로 바인딩된 키를 직접 본다 — 꺼진 액션에서 키 목록을 못 얻으면 여기서 터진다.
            controller.GameplaySuspended = true;
            controller.BulletTimeMapEnabled = true;
            controller.ResyncMenu();

            Assert.That(controller.MenuStep, Is.EqualTo(Vector2Int.zero));
            Assert.That(controller.InteractKeyPressed, Is.False);
            Assert.That(controller.MenuConfirmPressed, Is.False);

            controller.BulletTimeMapEnabled = false;
            controller.GameplaySuspended = false;
        }


    }
}
