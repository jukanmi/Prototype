using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>
    /// 조작키 설정 화면. 화면 조각은 CombatManager 프리팹이 쥔다.
    ///
    /// 열려 있는 동안 게임 조작을 잠근다. 안 잠그면 키 목록을 보는 내내 뒤에서
    /// 캐릭터가 움직인다.
    /// </summary>
    public class RebindWindow : MonoBehaviour
    {
        // ── 줄 치수 ───────────────────────────────────────
        // 창 · 뷰포트 · 버튼 치수는 프리팹이 쥔다. 여기 남은 건 줄 하나의 내부 배분뿐이다 —
        // 줄은 바인딩 개수만큼 코드로 찍으므로.

        /// <summary>줄 폭. 프리팹의 Content(600)보다 좁게 잡아 스크롤바 자리를 남긴다.</summary>
        private const float RowWidth = 580f;

        private const float RowHeight = 30f;
        private const float RowSpacing = 3f;
        private const float LabelWidth = 300f;
        private const float KeyWidth = 150f;
        private const float ChangeWidth = 90f;

        // ── 색 ───────────────────────────────────────────
        // 줄 · 프리셋 버튼 · 상태 문구에만 쓴다. 창 · 버튼 색은 프리팹으로 옮겼다.

        private static readonly Color HeaderColor = UiTheme.Ink;
        private static readonly Color RowColor = UiTheme.Raised;
        private static readonly Color ChangeColor = UiTheme.ButtonNormal;
        private static readonly Color PresetColor = UiTheme.ButtonPrimary;
        private static readonly Color HintColor = UiTheme.Gold;
        private static readonly Color WarnColor = UiTheme.Hp;
        private static readonly Color SubColor = UiTheme.TextSub;

        [Tooltip("설정 화면에 버튼으로 뜨는 키 세팅들. 비워 두면 프리셋 줄이 안 나온다.")]
        [SerializeField] private KeyBindingPreset[] presets;

        [Tooltip("초기화 버튼이 되돌릴 키 세팅. 비워 두면 액션 자산의 기본 키(WASD)로 간다.")]
        [SerializeField] private KeyBindingPreset resetPreset;

        [Tooltip("플레이어가 없는 씬(부트 · 메인메뉴)에서 쓸 액션 자산. " +
                 "플레이어가 있으면 그쪽 인스턴스를 우선한다.")]
        [SerializeField] private InputActionAsset fallbackActions;

        // ── 배선 ─────────────────────────────────────────
        // 화면은 프리팹이 쥔다. 자리 · 크기 · 색을 바꾸려면 CombatManager 프리팹을 연다.

        [Header("배선")]
        [Tooltip("화면 구석의 [조작키] 버튼.")]
        [SerializeField] private Button _openButton;

        [Tooltip("배경 막까지 포함한 설정 창 전체. 프리팹에서는 꺼 둔다.")]
        [SerializeField] private GameObject _panelRoot;

        [Tooltip("줄이 쌓이는 곳. Viewport 아래의 Content.")]
        [SerializeField] private RectTransform _content;

        [Tooltip("창 아래쪽 안내 문구.")]
        [SerializeField] private Text _statusText;

        [Tooltip("키를 받는 동안 목록을 덮는 판. 프리팹에서는 꺼 둔다.")]
        [SerializeField] private GameObject _listeningRoot;

        [Tooltip("프리셋 · 기본값 · 닫기가 나란히 서는 줄. HorizontalLayoutGroup 이 자리를 잡는다.")]
        [SerializeField] private RectTransform _footerRow;

        [SerializeField] private Button _resetButton;
        [SerializeField] private Button _closeButton;

        /// <summary>한 줄 = 바꿀 수 있는 바인딩 하나.</summary>
        private class Row
        {
            public InputAction action;
            public int bindingIndex;
            public Text keyLabel;
        }

        private readonly List<Row> _rows = new List<Row>();

        /// <summary>키보드 이동 순서 — 줄의 [변경]을 위에서부터, 그 아래 바닥 줄 버튼들.</summary>
        private readonly List<Button> _changeButtons = new List<Button>();

        /// <summary>Enter로 [변경]을 눌렀다 — 그 키를 뗀 뒤에 받기 시작한다. 안 그러면 누른 Enter가 새 키로 들어간다.</summary>
        private Row _pendingRow;

        /// <summary>받기가 끝났다 — 키를 다 뗀 뒤 이 버튼을 다시 잡는다. 새 키(Space 등)가 곧바로 [변경]을 또 누르지 않게.</summary>
        private Button _reselect;

        private Button _waitingButton;
        private GameObject _lastSelected;

        private RebindManager _manager;
        private InputActionAsset _actions;

        /// <summary>ESC로 창을 닫는 길. 플레이어가 없는 씬에서도 있어야 해서 직접 잡는다.</summary>
        private InputAction _cancelAction;

        /// <summary>배선이 빈 채로 돌 때 경고를 한 번만 낸다.</summary>
        private bool _warned;

        private bool Wired =>
            _panelRoot != null && _content != null && _statusText != null
            && _listeningRoot != null && _footerRow != null;

        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;

        private void Start()
        {
            UiKit.EnsureEventSystem();

            if (!Wired)
            {
                Warn();
                return;
            }

            // 버튼은 인스펙터가 아니라 여기서 묶는다 — 대상 메서드가 private이라
            // UnityEvent 배선이 안 된다. 프리팹에는 참조만 꽂는다.
            if (_openButton != null) _openButton.onClick.AddListener(Open);
            if (_resetButton != null) _resetButton.onClick.AddListener(ResetAll);
            if (_closeButton != null) _closeButton.onClick.AddListener(Close);

            BuildPresetButtons();

            // 프리팹 창을 공용 창(UiKit.Modal)과 같은 재질로 입힌다 — 바탕막 · 테두리 판 · 금색 제목 · 버튼 호버.
            UiKit.DressModal(_panelRoot);

            _panelRoot.SetActive(false);
            _listeningRoot.SetActive(false);
        }

        /// <summary>
        /// 프리셋 개수는 인스펙터가 정하므로 프리팹으로 못 걷어낸다.
        /// 자리는 <see cref="_footerRow"/>의 HorizontalLayoutGroup이 잡는다 —
        /// 옛 코드가 손으로 하던 slot 폭 계산이 여기서 사라졌다.
        /// </summary>
        private void BuildPresetButtons()
        {
            if (presets == null) return;

            int index = 0;

            foreach (KeyBindingPreset preset in presets)
            {
                if (preset == null) continue;

                KeyBindingPreset captured = preset;
                Button b = BuildButton(_footerRow, $"Preset_{preset.name}", preset.DisplayName,
                    0f, 38f, PresetColor);

                // [기본값] · [닫기]는 프리팹에 이미 서 있다. 프리셋은 그 앞에 끼운다.
                b.transform.SetSiblingIndex(index++);
                b.onClick.AddListener(() => ApplyPreset(captured));
            }
        }

        /// <summary>배선이 비면 조용히 아무것도 안 하는 대신 한 번 알린다.</summary>
        private void Warn()
        {
            if (_warned) return;

            _warned = true;
            Debug.LogWarning(
                "[RebindWindow] 배선이 비어 있다 — 조작키 설정 화면이 안 뜬다. " +
                "CombatManager 프리팹의 RebindCanvas 배선을 확인할 것.", this);
        }

        private void OnDestroy()
        {
            // 화면이 사라지는데 대기가 남아 있으면 조작이 잠긴 채로 굳는다.
            if (_manager != null && _manager.IsListening) _manager.Abort();
            PlayerInputController.SetSuspended(false);
        }

        private void Update()
        {
            if (!IsOpen) return;

            // 키를 받는 중에는 ESC가 대기 취소다. 그건 RebindManager가 디바이스에서 직접 듣는다.
            // 게임패드 B는 여기서 본다 — 대기 조작은 취소 키를 하나만 받는다.
            if (_manager != null && _manager.IsListening)
            {
                if (MenuKeys.GamepadCancelPressed) _manager.Abort();
                return;
            }

            if (_pendingRow != null)
            {
                if (AnyKeyHeld()) return;
                Row row = _pendingRow;
                _pendingRow = null;
                StartListening(row);
                return;
            }

            if (_reselect != null)
            {
                if (AnyKeyHeld()) return;
                NodeWindows.Focus(_reselect);
                _reselect = null;
            }

            KeepSelectedVisible();

            if (_cancelAction != null && _cancelAction.WasPressedThisFrame())
            {
                // 일시정지 창이 같은 ESC로 닫히지 않게 먹었다고 표시한다.
                GameplayModal.ConsumeCancel();
                Close();
            }
        }

        // ── 열고 닫기 ────────────────────────────────────

        public void Open()
        {
            if (!EnsureManager()) return;

            // 플레이어가 없는 씬에서는 UI 맵을 켜 줄 사람이 없다. ESC로 닫을 길을 여기서 연다.
            _cancelAction.actionMap.Enable();

            _panelRoot.SetActive(true);
            PlayerInputController.SetSuspended(true);

            RebuildRows();
            SetStatus("바꿀 키의 [변경]을 누른 뒤 새 키를 누른다. 게임패드 버튼은 고정이다.", SubColor);

            // 첫 [변경]을 잡아 둔다 — 아무것도 안 잡혀 있으면 방향키 · Enter가 먹지 않는다.
            _lastSelected = null;
            NodeWindows.Focus(_changeButtons.Count > 0 ? _changeButtons[0] : _closeButton);
        }

        public void Close()
        {
            _pendingRow = null;
            _reselect = null;
            if (_manager != null && _manager.IsListening) _manager.Abort();

            _panelRoot.SetActive(false);
            PlayerInputController.SetSuspended(false);
        }

        /// <summary>
        /// 플레이어가 있으면 <see cref="PlayerInputController"/>가 들고 있는 그 인스턴스를 쓴다 —
        /// 따로 잡으면 화면에 보이는 키와 실제로 먹는 키가 갈린다.
        ///
        /// 플레이어가 없는 씬(부트 · 메인메뉴)에서는 직렬화해 둔 자산에 직접 얹는다.
        /// 바뀐 키는 PlayerPrefs로 나가고, 전투 씬이 올라올 때
        /// <c>PlayerInputController.Awake</c>가 그걸 다시 얹으므로 결과는 같다.
        /// </summary>
        private bool EnsureManager()
        {
            PlayerInputController input = PlayerInputController.Instance;
            InputActionAsset resolved = input != null && input.Actions != null
                ? input.Actions
                : fallbackActions;

            if (resolved == null)
            {
                Debug.LogWarning(
                    "[RebindWindow] 쓸 액션 자산이 없다. 플레이어가 없는 씬이면 Fallback Actions를 채워라.", this);
                return false;
            }

            if (_manager == null || _actions != resolved)
            {
                _actions = resolved;
                _manager = new RebindManager(_actions);
                _cancelAction = _actions
                    .FindActionMap(InputActionNames.UI.Map, throwIfNotFound: true)
                    .FindAction(InputActionNames.UI.Cancel, throwIfNotFound: true);
            }

            return true;
        }

        // ── 키 받기 ──────────────────────────────────────

        /// <summary>
        /// [변경]을 눌렀다. 받기는 키를 다 뗀 뒤 <see cref="Update"/>에서 시작한다 — Enter로 눌렀으면
        /// 그 Enter가 새 키로 들어가 버린다. 받는 동안은 선택을 풀어 새 키가 UI 제출로 새지 않게 한다.
        /// </summary>
        private void BeginRebind(Row row, Button from)
        {
            if (_manager == null || _manager.IsListening || _pendingRow != null) return;

            _pendingRow = row;
            _waitingButton = from;
            _reselect = null;
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);

            _listeningRoot.SetActive(true);
            SetStatus($"{InputDisplayNames.Binding(row.action, row.bindingIndex)} — 새 키를 누른다. {InputHints.Cancel} 취소.", HintColor);
        }

        private void StartListening(Row row)
        {
            _manager.Begin(row.action, row.bindingIndex, result =>
            {
                _listeningRoot.SetActive(false);
                _reselect = _waitingButton;
                _waitingButton = null;
                RefreshKeys();

                switch (result)
                {
                    case RebindManager.Result.Applied:
                        SetStatus($"{InputDisplayNames.Binding(row.action, row.bindingIndex)} → " +
                                  $"{InputDisplayNames.Key(row.action, row.bindingIndex)}", SubColor);
                        break;

                    case RebindManager.Result.Canceled:
                        SetStatus("취소했다.", SubColor);
                        break;

                    case RebindManager.Result.Conflict:
                        SetStatus($"이미 {_manager.LastConflictLabel} 이(가) 쓰는 키다. 되돌렸다.", WarnColor);
                        break;
                }
            });
        }

        private void ApplyPreset(KeyBindingPreset preset)
        {
            if (_manager == null || _manager.IsListening) return;

            int applied = _manager.ApplyPreset(preset);
            RefreshKeys();

            SetStatus($"{preset.DisplayName} 적용 — 항목 {applied}개", SubColor);
        }

        private void ResetAll()
        {
            if (_manager == null || _manager.IsListening) return;

            if (resetPreset != null) _manager.ApplyPreset(resetPreset);
            else _manager.ResetAll();
            RefreshKeys();

            SetStatus("기본 키로 되돌렸다.", SubColor);
        }

        private void SetStatus(string message, Color color)
        {
            if (_statusText == null) return;

            _statusText.text = message;
            _statusText.color = color;
        }

        // ── 목록 ─────────────────────────────────────────

        private void RebuildRows()
        {
            for (int i = _content.childCount - 1; i >= 0; i--)
                Destroy(_content.GetChild(i).gameObject);

            _rows.Clear();
            _changeButtons.Clear();

            string currentMap = null;
            float y = 0f;

            foreach ((InputAction action, int bindingIndex) in InputRebindRules.Enumerate(_actions))
            {
                // 카드 선택은 이동키를 그대로 따라간다 — 따로 바꾸는 줄을 두지 않는다.
                if (InputRebindRules.IsMirrored(action)) continue;

                if (action.actionMap.name != currentMap)
                {
                    currentMap = action.actionMap.name;
                    BuildHeader(InputDisplayNames.Map(currentMap), ref y);
                }

                BuildRow(action, bindingIndex, ref y);
            }

            // y는 줄을 쌓으며 아래로 내려간 값이라 음수다. 높이는 그 절댓값이다 —
            // 음수를 그대로 넣으면 ScrollRect가 내용이 없다고 보고 스크롤이 안 먹는다.
            _content.sizeDelta = new Vector2(_content.sizeDelta.x, -y);

            WireNavigation();
        }

        /// <summary>
        /// 방향키 길을 손으로 잇는다 — [변경]은 위아래 한 줄, 맨 아래에서 바닥 줄로, 바닥 줄은 좌우.
        /// 자동 내비게이션은 창 뒤(일시정지 창)의 버튼으로 새어 나간다.
        /// </summary>
        private void WireNavigation()
        {
            var footer = new List<Button>();
            foreach (Transform child in _footerRow)
                if (child.gameObject.activeSelf && child.TryGetComponent(out Button b)) footer.Add(b);

            Button lastChange = _changeButtons.Count > 0 ? _changeButtons[_changeButtons.Count - 1] : null;
            Button firstFooter = footer.Count > 0 ? footer[0] : null;

            for (int i = 0; i < _changeButtons.Count; i++)
            {
                _changeButtons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? _changeButtons[i - 1] : null,
                    selectOnDown = i + 1 < _changeButtons.Count ? _changeButtons[i + 1] : firstFooter,
                };
            }

            for (int i = 0; i < footer.Count; i++)
            {
                footer[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = i > 0 ? footer[i - 1] : null,
                    selectOnRight = i + 1 < footer.Count ? footer[i + 1] : null,
                    selectOnUp = lastChange,
                };
            }
        }

        /// <summary>선택한 [변경]이 스크롤 밖이면 목록을 당겨 보이게 한다. 방향키로 내려가다 화면 밖에서 길을 잃지 않게.</summary>
        private void KeepSelectedVisible()
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            if (selected == _lastSelected) return;
            _lastSelected = selected;

            if (selected == null || !selected.transform.IsChildOf(_content)) return;

            ScrollRect scroll = _content.GetComponentInParent<ScrollRect>();
            if (scroll == null) return;
            RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;

            // 줄([변경]의 부모) 전체가 보이게 — 월드 좌표로 비교해 프리팹의 피벗 · 앵커에 기대지 않는다.
            var row = (RectTransform)selected.transform.parent;
            var v = new Vector3[4];
            var r = new Vector3[4];
            viewport.GetWorldCorners(v);
            row.GetWorldCorners(r);

            float dy = 0f;
            if (r[1].y > v[1].y) dy = v[1].y - r[1].y;        // 위로 넘쳤다 → 내용을 내린다
            else if (r[0].y < v[0].y) dy = v[0].y - r[0].y;   // 아래로 넘쳤다 → 내용을 올린다
            if (dy == 0f) return;

            scroll.StopMovement();
            _content.position += new Vector3(0f, dy, 0f);
        }

        private static bool AnyKeyHeld() => MenuKeys.AnyKeyHeld;

        private void RefreshKeys()
        {
            foreach (Row row in _rows)
                row.keyLabel.text = InputDisplayNames.Key(row.action, row.bindingIndex);
        }

        private void BuildHeader(string label, ref float y)
        {
            var go = UiKit.CreateImage(_content, $"Header_{label}", HeaderColor);
            var rect = go.GetComponent<RectTransform>();
            Anchor(rect, RowWidth, RowHeight, y);

            Text text = BuildText(go.transform, "Label", RowWidth - 20f, RowHeight, 15, HintColor, FontStyle.Bold);
            text.alignment = TextAnchor.MiddleLeft;
            var textRect = text.GetComponent<RectTransform>();
            textRect.anchoredPosition = new Vector2(10f, 0f);

            y -= RowHeight + RowSpacing;
        }

        private void BuildRow(InputAction action, int bindingIndex, ref float y)
        {
            var go = UiKit.CreateImage(_content, $"Row_{action.name}_{bindingIndex}", RowColor);
            var rect = go.GetComponent<RectTransform>();
            Anchor(rect, RowWidth, RowHeight, y);

            Text label = BuildText(go.transform, "Label", LabelWidth, RowHeight, 14, SubColor, FontStyle.Normal);
            label.alignment = TextAnchor.MiddleLeft;
            label.text = InputDisplayNames.Binding(action, bindingIndex);
            label.GetComponent<RectTransform>().anchoredPosition =
                new Vector2(-RowWidth / 2f + LabelWidth / 2f + 12f, 0f);

            Text key = BuildText(go.transform, "Key", KeyWidth, RowHeight, 14, UiTheme.TextMain, FontStyle.Bold);
            key.text = InputDisplayNames.Key(action, bindingIndex);
            key.GetComponent<RectTransform>().anchoredPosition = new Vector2(40f, 0f);

            var row = new Row { action = action, bindingIndex = bindingIndex, keyLabel = key };
            _rows.Add(row);

            Button change = BuildButton(go.transform, "Change", "변경", ChangeWidth, RowHeight - 6f, ChangeColor);
            change.GetComponent<RectTransform>().anchoredPosition =
                new Vector2(RowWidth / 2f - ChangeWidth / 2f - 12f, 0f);
            change.onClick.AddListener(() => BeginRebind(row, change));
            _changeButtons.Add(change);

            y -= RowHeight + RowSpacing;
        }

        /// <summary>세로로 쌓는 목록. 위쪽 가운데를 기준으로 y만큼 내린다.</summary>
        private static void Anchor(RectTransform rect, float width, float height, float y)
        {
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(0f, y);
        }

        // ── 조각 ─────────────────────────────────────────

        private static Button BuildButton(Transform parent, string name, string label,
            float width, float height, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);
            go.GetComponent<Image>().color = color;

            Text text = BuildText(go.transform, "Label", width, height, 14, UiTheme.TextMain, FontStyle.Bold);
            var textRect = text.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            text.text = label;

            Button button = go.GetComponent<Button>();
            UiKit.DressButton(button);   // 줄의 [변경]도 다른 창 버튼과 같은 호버 · 눌림
            return button;
        }

        private static Text BuildText(Transform parent, string name, float width, float height,
            int fontSize, Color color, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);

            var t = go.GetComponent<Text>();
            t.font = UiKit.Font;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.raycastTarget = false;
            UiKit.AddOutline(t);
            return t;
        }
    }
}
