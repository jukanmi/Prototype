using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>교체 창에서 내린 결정.</summary>
    public enum RelicSwapResult
    {
        /// <summary>가진 것 하나를 버리고 새 유물을 받았다.</summary>
        Replaced,

        /// <summary>새 유물을 포기했다.</summary>
        Declined,

        /// <summary>결정하지 않고 닫았다(ESC). 새 유물은 그대로 남는다.</summary>
        Later,
    }

    /// <summary>
    /// 유물 교체 창(기획 UC17) — 보유 한도가 찬 채로 새 유물을 얻으려 할 때 뜬다.
    ///
    /// <code>
    /// ┌───────────────── 유물 교체 ─────────────────┐
    /// │ 버릴 유물 (5/5)          새 유물             │
    /// │ [가 · 커먼     ]        [바 · 에픽        ] │
    /// │ [나 · 레어     ]         바꾸면              │
    /// │ ...                      최대 체력 +10% → 0% │
    /// └────────── [ 교체 ]  [ 새 유물 포기 ] ────────┘
    /// </code>
    ///
    /// 왼쪽 줄에 커서를 두면 바꿨을 때의 수치가 오른쪽에 미리 나온다. 고르고 나서 <b>한 번 더</b> 눌러야 바뀐다 —
    /// 유물을 주운 키(F)를 연달아 눌러 버리는 사고를 막는다. 골격은 <see cref="UiKit.Modal"/>, 커서는 <see cref="KeyMenu"/>.
    /// 열 때마다 새로 짓고 닫으면 지운다.
    /// </summary>
    public class RelicSwapUI : MonoBehaviour
    {
        private static readonly Vector2 PanelSize = new Vector2(1160f, 780f);
        private static readonly Vector2 ButtonSize = new Vector2(240f, UiTheme.ButtonHeight.Medium);

        private const float ListWidth = 580f;
        private const float InfoX = ListWidth + UiTheme.Space.S32;
        private const float InfoWidth = 484f;
        private const float HeadHeight = 36f;
        private const float MaxRowHeight = 96f;
        private const float RowGap = UiTheme.Space.S12;

        private static RelicSwapUI instance;

        public static bool IsOpen => instance != null;

        /// <summary>지금 떠 있는 창. 테스트가 읽는다.</summary>
        public static RelicSwapUI Current => instance;

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterModal() => GameplayModal.Register(IsOpenNow);

        private static bool IsOpenNow() => IsOpen;

        private RunProgression run;
        private RelicData incoming;
        private Action<RelicSwapResult> onDone;

        private GameObject root;
        private readonly List<UiKit.OptionRowParts> rows = new List<UiKit.OptionRowParts>();
        private Text preview;
        private Button confirm;
        private KeyMenu menu;
        private int selected = -1;
        private bool done;

        public int RowCount => rows.Count;
        public int Selected => selected;
        public string PreviewText => preview.text;

        /// <summary>연다. 이미 떠 있으면 아무 일도 없다.</summary>
        /// <param name="onDone">창이 닫힐 때 한 번. 씬이 내려가며 사라질 때는 안 부른다.</param>
        public static void Open(RelicData incoming, Action<RelicSwapResult> onDone)
        {
            if (IsOpen || incoming == null) return;

            var go = new GameObject(nameof(RelicSwapUI), typeof(RectTransform));
            instance = go.AddComponent<RelicSwapUI>();
            instance.run = RunProgression.Current;
            instance.incoming = incoming;
            instance.onDone = onDone;

            PlayerInputController.SetSuspended(true);
            instance.Build();
            PlayLog.RelicSwapOpened();
        }

        private void Update()
        {
            if (done) return;

            PlayerInputController input = PlayerInputController.Instance;
            if (input == null || !input.CancelPressed || GameplayModal.CancelConsumedThisFrame) return;

            GameplayModal.ConsumeCancel();
            Finish(RelicSwapResult.Later);
        }

        /// <summary>
        /// 결정한 프레임이 끝난 뒤에 잠금을 푼다. 바로 풀면 [교체]를 누른 F가 같은 프레임에 옆의 보상까지 줍는다.
        /// </summary>
        private void LateUpdate()
        {
            if (done) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            PlayerInputController.SetSuspended(false);
        }

        // ── 고르기 ──────────────────────────────────────

        /// <summary>버릴 유물을 고른다. 이미 고른 것을 또 누르면 바꾼다.</summary>
        public void Pick(int index)
        {
            if (index == selected)
            {
                Confirm();
                return;
            }

            selected = index;
            for (int i = 0; i < rows.Count; i++) rows[i].Title.text = RowTitle(i);

            confirm.interactable = true;
            ShowPreview(index);
        }

        public void Confirm()
        {
            if (done || selected < 0) return;
            if (run.ReplaceRelic(selected, incoming)) Finish(RelicSwapResult.Replaced);
        }

        public void Decline() => Finish(RelicSwapResult.Declined);

        private void Finish(RelicSwapResult result)
        {
            if (done) return;
            done = true;

            root.SetActive(false);
            if (result == RelicSwapResult.Replaced) PlayLog.RelicSwapped();
            onDone?.Invoke(result);
        }

        private void ShowPreview(int index)
        {
            List<RelicData> after = RelicRules.Replaced(run.Relics, index, incoming);
            if (after == null) return;

            List<string> changes = RelicText.Changes(run.Relics, after);
            preview.text = $"{UiText.Paint(run.Relics[index].Label, UiTheme.TextSub)} 대신 받으면\n\n" +
                           (changes.Count > 0 ? string.Join("\n", changes) : "달라지는 수치 없음");
        }

        private string RowTitle(int index)
            => RelicText.Title(run.Relics[index]) + (index == selected ? "  " + UiText.Paint("버림", UiTheme.Hp) : "");

        // ── 짓기 ────────────────────────────────────────

        private void Build()
        {
            UiKit.EnsureEventSystem();
            UiKit.BuildCanvas(gameObject, UiLayer.RelicSwap);

            UiKit.ModalParts m = UiKit.Modal(transform, "유물 교체", PanelSize);
            root = m.Backdrop.gameObject;
            menu = new KeyMenu(m.Body);

            int count = run.Relics.Count;
            Label(m.Body, "ListHead", $"버릴 유물 ({count}개 보유 — 가득 참)", 0f, 0f, ListWidth, HeadHeight,
                  UiTheme.Size.Body, UiTheme.TextSub);

            // 한도가 커져도 줄이 넘치지 않게 높이를 나눈다.
            float room = PanelSize.y - UiKit.ModalButtonBand - UiKit.ModalTitleBand - UiTheme.Space.S24 - HeadHeight - RowGap;
            float height = Mathf.Min(MaxRowHeight, room / Mathf.Max(1, count) - RowGap);

            for (int i = 0; i < count; i++)
            {
                int index = i;
                RelicData relic = run.Relics[i];

                UiKit.OptionRowParts row = UiKit.OptionRow(m.Body, $"Row_{i}", relic.icon, RowTitle(i), relic.description,
                                                           new Vector2(ListWidth, height));
                TopLeft(row.Button.GetComponent<RectTransform>(), 0f, -HeadHeight - RowGap - i * (height + RowGap), ListWidth, height);
                Fit(row.Body);

                row.Button.onClick.AddListener(() => Pick(index));
                menu.Add(row.Button.GetComponent<RectTransform>(), i, null, () => Pick(index));
                rows.Add(row);
            }

            BuildInfo(m.Body);

            // 버튼은 판에 바로 놓는다 — 가로 정렬 줄(m.Buttons)에 두면 커서 테두리까지 한 칸으로 세어 밀린다.
            confirm = AddButton(m.Panel.transform, "교체", ButtonKind.Primary, -1f, Confirm);
            confirm.interactable = false;
            Button decline = AddButton(m.Panel.transform, "새 유물 포기", ButtonKind.Danger, 1f, Decline);

            menu.Add(confirm.GetComponent<RectTransform>(), count, () => confirm.interactable, Confirm);
            menu.Add(decline.GetComponent<RectTransform>(), count, null, Decline);

            menu.Moved += (_, now) =>
            {
                if (now >= 0 && now < rows.Count) ShowPreview(now);
                else if (selected >= 0) ShowPreview(selected);
            };
            KeyMenuHost.Attach(root, menu);
        }

        private void BuildInfo(RectTransform body)
        {
            Label(body, "NewHead", "새 유물", InfoX, 0f, InfoWidth, HeadHeight, UiTheme.Size.Body, UiTheme.TextSub);

            UiKit.OptionRowParts card = UiKit.OptionRow(body, "Incoming", incoming.icon, RelicText.Title(incoming),
                                                        incoming.description, new Vector2(InfoWidth, 150f));
            TopLeft(card.Button.GetComponent<RectTransform>(), InfoX, -HeadHeight - RowGap, InfoWidth, 150f);
            Fit(card.Body);
            // 보기만 하는 칸이다 — 눌리는 것처럼 보이지 않게 버튼을 끈다(interactable을 끄면 흐려진다).
            card.Button.enabled = false;

            preview = Label(body, "Preview", "", InfoX, -HeadHeight - RowGap - 150f - UiTheme.Space.S24, InfoWidth, 230f,
                            UiTheme.Size.Body, UiTheme.TextMain);
            Label(body, "Hint", $"고른 유물을 한 번 더 누르면 교체\n{InputHints.Cancel} — 나중에 결정 (유물은 바닥에 남는다)",
                  InfoX, -HeadHeight - RowGap - 150f - UiTheme.Space.S24 - 230f - RowGap, InfoWidth, 60f,
                  UiTheme.Size.Caption, UiTheme.TextSub);
        }

        private static Button AddButton(Transform parent, string label, ButtonKind kind, float side, Action onClick)
        {
            Button b = UiKit.NewButton(parent, "Btn_" + label, label, kind, ButtonSize);
            UiKit.Place(b, new Vector2(0.5f, 0f),
                        new Vector2(side * (ButtonSize.x + UiTheme.Space.S16) * 0.5f, UiTheme.Space.S24), ButtonSize);
            b.onClick.AddListener(() => onClick());
            return b;
        }

        private static Text Label(Transform parent, string name, string text, float x, float y, float width, float height,
                                  int size, Color color)
        {
            Text t = UiKit.NewText(parent, name, size, color, FontStyle.Normal);
            t.text = text;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            TopLeft(t.rectTransform, x, y, width, height);
            return t;
        }

        /// <summary>설명이 길면 글자를 줄여 칸에 담는다.</summary>
        private static void Fit(Text t)
        {
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = UiTheme.Size.Micro;
            t.resizeTextMaxSize = UiTheme.Size.Body;
        }

        private static void TopLeft(RectTransform r, float x, float y, float width, float height)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(width, height);
        }
    }
}
