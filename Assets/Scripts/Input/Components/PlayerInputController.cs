using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Prototype
{
    /// <summary>
    /// 입력을 읽는 <b>유일한</b> 곳. 다른 어떤 스크립트도 <c>Keyboard.current</c>·<c>Mouse.current</c>를
    /// 직접 만지지 않는다.
    ///
    /// 콜백이 아니라 <b>폴링</b>이다. <see cref="PlayerPilot.Tick"/>은 자기 Update가 부르고
    /// 지휘 입력은 <see cref="BattleCommander"/>가 따로 읽는데, 콜백으로 받으면 이 순서에 맞춰
    /// "이번 프레임에 눌렸다"를 직접 래치해야 한다. <c>WasPressedThisFrame</c>은 프레임 내내
    /// 같은 답을 주므로 누가 몇 번을 읽든 상관없다.
    ///
    /// <b>몸에 붙이지 않는다.</b> 몸이 꺼지면(<c>SetActive(false)</c>) 입력까지 함께 죽는다.
    /// 상시 살아 있는 오브젝트에 <see cref="BattleCommander"/>·<c>InputMapSwitcher</c>와 함께 둔다.
    ///
    /// <see cref="PlayerInput"/>은 자산 보유·디바이스·컨트롤 스킴 관리용으로만 쓴다.
    /// 액션은 반드시 <c>playerInput.actions</c>를 거쳐 잡는다 — 직렬화한 자산을 따로 들고 있으면
    /// 런타임 리바인드가 다른 인스턴스에 얹혀 화면과 실제 키가 어긋난다.
    /// </summary>
    [RequireComponent(typeof(PlayerInput))]
    public class PlayerInputController : MonoBehaviour
    {
        /// <summary>
        /// 플레이어 밖 스크립트(전투 UI 등)가 입력을 읽는 통로.
        /// </summary>
        public static PlayerInputController Instance { get; private set; }

        private PlayerInput playerInput;

        private InputActionMap gameplayMap;
        private InputActionMap bulletTimeMap;
        private InputActionMap uiMap;

        private InputAction moveAction;
        private InputAction attackAction;
        private InputAction jumpAction;
        private InputAction dashAction;
        private InputAction bulletTimeAction;
        private InputAction interactAction;
        private InputAction assaultAction;


        private NavigateLatch cardNavigate;


        private InputAction cancelAction;
        private InputAction submitAction;
        private InputAction pauseAction;

        private NavigateLatch uiNavigate;

        /// <summary>리바인드·프리셋이 만지는 자산. 항상 PlayerInput이 들고 있는 그 인스턴스다.</summary>
        public InputActionAsset Actions => playerInput != null ? playerInput.actions : null;

        // ── 디바이스 ────────────────────────────────────────

        /// <summary>앞 씬에서 게임패드를 쓰고 있었나. <see cref="Start"/>가 스킴을 이어 준다.</summary>
        private bool resumeGamepad;

        private bool schemeReady;

        /// <summary>
        /// 지금 게임패드로 조작 중인가. PlayerInput이 마지막으로 눌린 디바이스를 보고 스킴을 바꾼다.
        /// 다른 씬에서도 읽으려면 <see cref="ActiveInput.UsingGamepad"/>를 쓴다.
        /// </summary>
        public bool UsingGamepad
            => schemeReady ? playerInput.currentControlScheme == ActiveInput.GamepadScheme : resumeGamepad;

        // ── Gameplay ────────────────────────────────────────

        /// <summary>이동 입력. x는 좌우, y는 깊이(월드 Z)로 읽는다.</summary>
        public Vector2 Move => moveAction.ReadValue<Vector2>();

        public bool AttackPressed => Pressed(attackAction);
        public bool JumpPressed => Pressed(jumpAction);
        public bool DashPressed => Pressed(dashAction);

        /// <summary>
        /// 불릿타임키(기본 E) — 총공격 슬롯 편집창을 연다.
        /// </summary>
        public bool BulletTimePressed => Pressed(bulletTimeAction);

        /// <summary>상호작용 지점(Interactable) — 기본 F.</summary>
        public bool InteractPressed => Pressed(interactAction);

        /// <summary>
        /// 총공격키(기본 Space) — 게이지가 차 있으면 총공격을 낸다. 낼지 말지는 <c>BulletTimeController</c>가 정한다.
        /// </summary>
        public bool AssaultPressed => Pressed(assaultAction);

        /// <summary>
        /// 상호작용 키가 이번 프레임에 눌렸는가 — <b>조작이 잠겨 있어도</b> 본다.
        ///
        /// 창(대화 · 상점 · 선택지)이 떠 있으면 Gameplay 맵이 꺼져 <see cref="InteractPressed"/>는 늘 거짓이다.
        /// 창 안에서도 "F로 고른다"가 되어야 해서 액션 대신 그 액션에 물린 <b>키</b>를 직접 본다 —
        /// 바인딩을 따라가므로 리바인드한 키도 그대로 먹는다.
        /// </summary>
        public bool InteractKeyPressed
        {
            get
            {
                foreach (InputControl control in interactAction.controls)
                    if (control is ButtonControl button && button.wasPressedThisFrame) return true;

                return false;
            }
        }

        // ── 메뉴 (창 안의 칸 고르기) ─────────────────────────

        /// <summary>메뉴에서 지금 칸을 고른다 — Enter(게임패드 A) 또는 상호작용 키(F · 게임패드 Y).</summary>
        public bool MenuConfirmPressed => UiSubmitPressed || InteractKeyPressed;

        /// <summary>
        /// 메뉴 커서가 이번 프레임에 옮겨 갈 방향 — 화살표와 이동키(WASD) 둘 다.
        ///
        /// 이동키 쪽은 카드 조작 맵을 빌린다. 그 맵은 창이 떠 있는 동안만 열리므로(<c>InputMapSwitcher</c>)
        /// 걸어 다닐 때는 WASD가 메뉴를 건드리지 않는다. 두 쪽이 같은 프레임에 서면 화살표가 이긴다.
        /// </summary>
        public Vector2Int MenuStep
        {
            get
            {
                Vector2Int arrows = uiNavigate.Step;
                Vector2Int keys = BulletTimeMapEnabled ? cardNavigate.Step : Vector2Int.zero;
                return new Vector2Int(arrows.x != 0 ? arrows.x : keys.x, arrows.y != 0 ? arrows.y : keys.y);
            }
        }

        /// <summary>메뉴가 막 열렸다. 쥐고 있던 방향키 · 이동키를 첫 스텝으로 치지 않는다.</summary>
        public void ResyncMenu()
        {
            uiNavigate?.Resync();
            cardNavigate?.Resync();
        }



        // ── BulletTime — 총공격 편집창 조작 ──────────────────

        /// <summary>
        /// 이번 프레임에 <b>새로 </b>눌린 방향. 안 눌렸으면 (0, 0).
        ///
        /// 칸 선택은 한 번 누르면 한 칸이어야 한다. 값을 그대로 읽으면 누르고 있는 동안
        /// 매 프레임 넘어가 줄 끝까지 순식간에 지나간다. 그래서 0에서 ±1로 <b>넘어가는
        /// 순간</b>만 잡는다.
        /// </summary>
        public Vector2Int NavigateStep => cardNavigate.Step;

        /// <summary>
        /// 카드 조작 맵이 살아 있는가. 총공격 편집창이 열려 있을 때만 켠다.
        /// <c>InputMapSwitcher</c>가 여닫는다.
        /// </summary>
        public bool BulletTimeMapEnabled
        {
            get => bulletTimeMap != null && bulletTimeMap.enabled;
            set
            {
                if (bulletTimeMap == null || bulletTimeMap.enabled == value) return;

                if (value) bulletTimeMap.Enable();
                else bulletTimeMap.Disable();

                // 다시 켠 첫 프레임은 기준값을 새로 잡고 넘어간다. 자세한 건 NavigateLatch 참고.
                cardNavigate?.Resync();
            }
        }

        // ── UI ──────────────────────────────────────────────

        /// <summary>
        /// 모달 안에서 이번 프레임에 <b>새로</b> 들어온 방향. 안 눌렸으면 (0, 0).
        ///
        /// <see cref="NavigateStep"/>과 같은 이산 규칙이다 — 누르고 있는 동안 매 프레임 넘어가면
        /// 카드 석 장짜리 줄을 순식간에 지나친다.
        ///
        /// 카드 조작 맵의 WASD가 아니라 <b>화살표 · 게임패드</b>다. UI 맵은 전투 중에도 늘 켜져 있어서
        /// 여기에 WASD를 물리면 이동키가 UI 포커스까지 움직인다
        /// (<c>InputActionAssetTests.UINavigate_DoesNotUseWasd</c>).
        /// </summary>
        public Vector2Int UiNavigateStep => uiNavigate.Step;

        /// <summary>Enter · 게임패드 남쪽 — 모달에서 지금 칸을 고른다.</summary>
        public bool UiSubmitPressed => submitAction.WasPressedThisFrame();

        /// <summary>이 프레임에 왼쪽 버튼을 눌렀는가와 그 화면 자리. 버튼 소리(<see cref="SfxPlayer"/>)가 쓴다. 메뉴에는 입력 몸이 없을 수 있어 static이다.</summary>
        public static bool TryGetPointerPress(out Vector2 position)
        {
            Mouse mouse = Mouse.current;
            bool pressed = mouse != null && mouse.leftButton.wasPressedThisFrame;
            position = pressed ? mouse.position.ReadValue() : Vector2.zero;
            return pressed;
        }

        /// <summary>ESC · 게임패드 B — 창 닫기 · 뒤로.</summary>
        public bool CancelPressed => cancelAction.WasPressedThisFrame();

        /// <summary>ESC · 게임패드 Start — 일시정지 열기. 전투 중 B는 대시라 <see cref="CancelPressed"/>로 열지 않는다.</summary>
        public bool PausePressed => pauseAction.WasPressedThisFrame();

        /// <summary>
        /// 모달이 막 열렸다. 이미 눌려 있던 방향키는 첫 스텝으로 치지 않는다.
        ///
        /// UI 맵은 여닫지 않으므로 <see cref="BulletTimeMapEnabled"/>처럼 켜는 김에 맞출 자리가
        /// 없다. 여는 쪽이 직접 부른다 — 안 부르면 창을 띄운 그 키를 쥔 손이
        /// 커서를 한 칸 공짜로 밀고 들어간다.
        /// </summary>
        public void ResyncUiNavigate() => uiNavigate.Resync();

        /// <summary>
        /// 설정 화면 같은 모달이 떠 있는 동안 게임 조작을 잠근다.
        /// 안 잠그면 키 설정을 보는 내내 뒤에서 캐릭터가 움직인다.
        /// UI 맵은 잠그지 않는다 — 창을 닫을 길까지 막힌다.
        ///
        /// 잠근 창이 하나라도 남아 있으면 참이다. 여닫는 쪽은 <see cref="SetSuspended"/>를 쓴다.
        /// </summary>
        public bool GameplaySuspended
        {
            get => suspendOwners.Count > 0;
            set => Suspend(nameof(GameplaySuspended), value);
        }

        /// <summary>지금 조작을 잠그고 있는 쪽들. 창이 겹치면 여럿이다.</summary>
        private readonly HashSet<string> suspendOwners = new HashSet<string>();

        /// <summary>
        /// 인스턴스가 있으면 조작을 잠그거나 푼다. 모달 UI들이 여닫을 때 부른다.
        ///
        /// 잠금은 <b>부른 파일마다 따로</b> 센다. 상점 위에 뜬 설정 창이 닫혀도 상점의 잠금은 남는다.
        /// 횟수가 아니라 이름으로 세므로 같은 창이 여러 번 잠그거나 풀어도 된다.
        /// 대신 잠근 쪽이 닫힐 때 <b>반드시</b> 직접 풀어야 한다 — 다른 창이 대신 풀어 주지 않는다.
        /// </summary>
        /// <param name="owner">비워 둔다. 컴파일러가 부른 파일 경로를 채운다.</param>
        public static void SetSuspended(bool value, [CallerFilePath] string owner = "")
        {
            if (Instance != null) Instance.Suspend(owner, value);
        }

        private void Suspend(string owner, bool value)
        {
            bool before = GameplaySuspended;

            if (value) suspendOwners.Add(owner);
            else suspendOwners.Remove(owner);

            if (before == GameplaySuspended || !isActiveAndEnabled) return;

            if (GameplaySuspended) gameplayMap?.Disable();
            else gameplayMap?.Enable();

            // 카드 조작 맵은 InputMapSwitcher가 다음 프레임에 맞춘다.
        }

        // ── 수명 ────────────────────────────────────────────

        private void Awake()
        {
            playerInput = GetComponent<PlayerInput>();

            if (playerInput.actions == null)
            {
                Debug.LogError($"{nameof(PlayerInputController)}: PlayerInput에 액션 자산이 비어 있다.", this);
                enabled = false;
                return;
            }

            ResolveActions();
            resumeGamepad = ActiveInput.Remembered;

            // 저장해 둔 키를 얹는다. 맵을 켜기 전에 해야 첫 프레임부터 바뀐 키가 먹는다.
            RebindManager.Load(playerInput.actions);

            if (Instance != null && Instance != this)
                Debug.LogWarning($"{nameof(PlayerInputController)}가 둘 이상이다. 마지막 것이 Instance가 된다.", this);

            Instance = this;
        }

        /// <summary>
        /// 앞 씬에서 쓰던 게임패드를 이어 쥔다. PlayerInput은 씬마다 키보드로 시작하므로,
        /// 안 이으면 첫 입력 전까지 안내가 키보드 키로 나온다.
        /// </summary>
        private void Start()
        {
            if (resumeGamepad && Gamepad.current != null && playerInput.user.valid)
                playerInput.SwitchCurrentControlScheme(ActiveInput.GamepadScheme, Gamepad.current);

            schemeReady = true;
        }

        private void Update() => ActiveInput.Remembered = UsingGamepad;

        private void OnEnable()
        {
            // PlayerInput은 defaultActionMap 하나만 켜 준다. 나머지는 직접 켠다.
            // 카드 조작 맵은 InputMapSwitcher가 편집창을 보고 열어 준다 —
            // 여기서 켜 두면 실시간 전투 중 이동키가 편집창 이동으로도 먹는다.
            if (!GameplaySuspended) gameplayMap?.Enable();
            uiMap?.Enable();
        }

        private void OnDisable()
        {
            // UI 맵은 건드리지 않는다 — InputSystemUIInputModule이 같은 맵을 쓰고 있어서
            // 여기서 끄면 플레이어가 죽는 순간 화면의 버튼이 전부 먹통이 된다.
            gameplayMap?.Disable();
            bulletTimeMap?.Disable();

            cardNavigate?.Resync();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// 이름으로 액션을 잡아 캐싱한다. 자산에서 이름이 바뀌었으면 여기서 예외로 터진다 —
        /// 조용히 입력이 안 먹는 것보다 낫다.
        /// </summary>
        private void ResolveActions()
        {
            InputActionAsset actions = playerInput.actions;

            gameplayMap = actions.FindActionMap(InputActionNames.Gameplay.Map, throwIfNotFound: true);
            bulletTimeMap = actions.FindActionMap(InputActionNames.BulletTime.Map, throwIfNotFound: true);
            uiMap = actions.FindActionMap(InputActionNames.UI.Map, throwIfNotFound: true);

            moveAction = gameplayMap.FindAction(InputActionNames.Gameplay.Move, throwIfNotFound: true);
            attackAction = gameplayMap.FindAction(InputActionNames.Gameplay.Attack, throwIfNotFound: true);
            jumpAction = gameplayMap.FindAction(InputActionNames.Gameplay.Jump, throwIfNotFound: true);
            dashAction = gameplayMap.FindAction(InputActionNames.Gameplay.Dash, throwIfNotFound: true);
            bulletTimeAction = gameplayMap.FindAction(InputActionNames.Gameplay.BulletTime, throwIfNotFound: true);
            interactAction = gameplayMap.FindAction(InputActionNames.Gameplay.Interact, throwIfNotFound: true);
            assaultAction = gameplayMap.FindAction(InputActionNames.Gameplay.Assault, throwIfNotFound: true);

            cardNavigate = new NavigateLatch(
                bulletTimeMap.FindAction(InputActionNames.BulletTime.Navigate, throwIfNotFound: true));


            cancelAction = uiMap.FindAction(InputActionNames.UI.Cancel, throwIfNotFound: true);
            submitAction = uiMap.FindAction(InputActionNames.UI.Submit, throwIfNotFound: true);

            pauseAction = uiMap.FindAction(InputActionNames.UI.Pause, throwIfNotFound: true);

            uiNavigate = new NavigateLatch(
                uiMap.FindAction(InputActionNames.UI.Navigate, throwIfNotFound: true));
        }

        /// <summary>
        /// 이번 프레임에 눌렸는가. 단, <b>마우스로 UI를 클릭한 것</b>은 세지 않는다.
        ///
        /// UI를 누르려고 클릭했을 뿐인데 평타가 나가는 걸 막는다.
        /// 키보드로 눌렀을 때는 커서가 어디 있든 통과시킨다 — 마우스를 UI 위에 올려 둔 채
        /// 키보드로 싸우는 것까지 막히면 안 된다. 그래서 "UI 위인가"가 아니라
        /// "<b>포인터가</b> 발동시켰고 그 포인터가 UI 위인가"로 본다.
        /// </summary>
        private static bool Pressed(InputAction action)
        {
            if (!action.WasPressedThisFrame()) return false;

            if (!(action.activeControl?.device is Pointer)) return true;

            return EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
        }

        // ── 이산 방향 ───────────────────────────────────────

        /// <summary>
        /// 방향 액션 하나를 <b>한 번 누르면 한 칸</b>으로 접는다.
        ///
        /// 값을 그대로 읽으면 누르고 있는 동안 매 프레임 넘어가 줄 끝까지 순식간에 지나간다.
        /// 그래서 0에서 ±1로 <b>넘어가는 순간</b>만 잡는다.
        ///
        /// 프레임당 한 번만 계산하고 그 답을 물고 있는다 — 읽을 때마다 다시 계산하면
        /// 같은 프레임에 두 번째로 읽는 쪽이 빈손으로 돌아간다.
        ///
        /// 카드 조작 맵(WASD)과 모달(화살표)이 같은 규칙을 쓰는데 액션도 맵도 다르다.
        /// 그래서 필드로 흩어 놓지 않고 액션마다 하나씩 들고 있는다.
        /// </summary>
        private class NavigateLatch
        {
            private readonly InputAction action;

            private Vector2Int last;
            private Vector2Int step;
            private int frame = -1;
            private bool needsResync = true;

            public NavigateLatch(InputAction action) => this.action = action;

            public Vector2Int Step
            {
                get
                {
                    Refresh();
                    return step;
                }
            }

            /// <summary>
            /// 다음 읽기에서 기준값을 새로 잡는다. 이미 눌려 있던 키는 "새로 눌렸다"로 치지 않는다 —
            /// 맵을 다시 켠 순간 W를 쥐고 있으면 곧바로 한 칸 움직인다.
            /// </summary>
            public void Resync()
            {
                needsResync = true;
                frame = -1;
                step = Vector2Int.zero;
            }

            private void Refresh()
            {
                if (frame == Time.frameCount) return;
                frame = Time.frameCount;

                Vector2 raw = action.ReadValue<Vector2>();
                var now = new Vector2Int(Digital(raw.x), Digital(raw.y));

                if (needsResync)
                {
                    needsResync = false;
                    step = Vector2Int.zero;
                    last = now;
                    return;
                }

                // 대각선은 두 축이 함께 선다. 어느 쪽을 먼저 볼지는 읽는 쪽이 정한다.
                step = new Vector2Int(
                    now.x != 0 && now.x != last.x ? now.x : 0,
                    now.y != 0 && now.y != last.y ? now.y : 0);

                last = now;
            }

            /// <summary>
            /// 아날로그 값을 -1 · 0 · 1로 접는다. 문턱을 0.5로 두는 이유는
            /// 정규화된 대각선(≈0.707)이 두 축 모두 서야 하기 때문이다.
            /// </summary>
            private static int Digital(float value)
            {
                const float Threshold = 0.5f;
                if (value > Threshold) return 1;
                if (value < -Threshold) return -1;
                return 0;
            }
        }
    }
}
