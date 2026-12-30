using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>
    /// 스킬 삭제 창(기획 UC16) — 보유 스킬 하나를 고르고 한 번 더 확인받는다. 상점과 이벤트가 연다.
    ///
    /// <b>고르기만 한다.</b> 값을 받고 실제로 지우는 일은 연 쪽이 한다 — 상점은 삭제가 정해진 뒤에 골드를 뺀다.
    /// ESC는 확인 → 목록 → 취소 순서로 한 단계씩 물러난다. 확인 창의 커서는 [취소]에서 시작한다.
    ///
    /// 줄 순서는 스킬 목록(<see cref="SkillListWindow.Order"/>)과 같다. 열 때마다 새로 짓고 닫으면 지운다.
    /// </summary>
    public class SkillRemoveWindow : MonoBehaviour
    {
        private static readonly Vector2 PanelSize = new Vector2(900f, 780f);
        private static readonly Vector2 ConfirmSize = new Vector2(720f, 340f);
        private static readonly Vector2 ButtonSize = new Vector2(220f, UiTheme.ButtonHeight.Medium);

        private const float RowHeight = 92f;
        private const float RowGap = UiTheme.Space.S12;

        /// <summary>목록 안쪽 여백. 커서 테두리가 잘리지 않을 만큼.</summary>
        private const float Pad = UiTheme.Space.S12;

        private static readonly float ViewHeight =
            PanelSize.y - UiKit.ModalButtonBand - UiKit.ModalTitleBand - UiTheme.Space.S24;

        private static readonly float RowWidth = PanelSize.x - 2f * UiKit.ModalPadding - 2f * Pad;

        private static SkillRemoveWindow instance;

        public static bool IsOpen => instance != null;

        /// <summary>지금 떠 있는 창. 테스트가 읽는다.</summary>
        public static SkillRemoveWindow Current => instance;

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterModal() => GameplayModal.Register(IsOpenNow);

        private static bool IsOpenNow() => IsOpen;

        private RunProgression run;
        private Action<string> onDone;
        private List<string> names;

        private GameObject root;
        private RectTransform content;
        private KeyMenuHost listKeys;
        private GameObject confirm;
        private string asked;
        private bool done;

        /// <summary>목록에 나온 스킬 이름(그려진 순서).</summary>
        public IReadOnlyList<string> Names => names;

        /// <summary>확인을 기다리는 스킬. 목록을 보는 중이면 null.</summary>
        public string Asked => asked;

        /// <summary>연다. 보유 스킬이 없거나 이미 떠 있으면 안 열고 거짓이다 — 없다고 알리는 것은 부르는 쪽이 한다.</summary>
        /// <param name="onDone">창이 닫힐 때 한 번. 고른 스킬 이름, 취소했으면 null. 씬이 내려가며 사라질 때는 안 부른다.</param>
        public static bool Open(Action<string> onDone)
        {
            RunProgression run = RunProgression.Current;
            if (IsOpen || !run.HasSkills) return false;

            var go = new GameObject(nameof(SkillRemoveWindow), typeof(RectTransform));
            instance = go.AddComponent<SkillRemoveWindow>();
            instance.run = run;
            instance.onDone = onDone;
            instance.names = SkillListWindow.Order(run);

            PlayerInputController.SetSuspended(true);
            instance.Build();
            return true;
        }

        private void Update()
        {
            if (done) return;

            PlayerInputController input = PlayerInputController.Instance;
            if (input == null || !input.CancelPressed || GameplayModal.CancelConsumedThisFrame) return;

            GameplayModal.ConsumeCancel();
            Back();
        }

        /// <summary>정한 프레임이 끝난 뒤에 사라진다 — 같은 프레임의 F · ESC가 아래 창이나 몸에 닿지 않게.</summary>
        private void LateUpdate()
        {
            if (done) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            instance = null;

            // 아래에 상점이 있거나 결과 대화가 이어 떴으면 조작 잠금은 그 창이 쥐고 있다.
            if (!done || !GameplayModal.IsOpen) PlayerInputController.SetSuspended(false);
        }

        // ── 고르기 ──────────────────────────────────────

        /// <summary>이 스킬을 지울지 묻는다.</summary>
        public void Ask(string skill)
        {
            if (done || asked != null || !names.Contains(skill)) return;

            asked = skill;
            listKeys.enabled = false;
            BuildConfirm(skill);
        }

        /// <summary>확인 창의 [삭제].</summary>
        public void Accept()
        {
            if (asked != null) Finish(asked);
        }

        /// <summary>한 단계 물러난다 — 확인 중이면 목록으로, 목록이면 취소하고 닫는다.</summary>
        public void Back()
        {
            if (done) return;

            if (asked == null)
            {
                Finish(null);
                return;
            }

            asked = null;
            confirm.SetActive(false);
            Destroy(confirm);
            listKeys.enabled = true;
        }

        private void Finish(string skill)
        {
            if (done) return;
            done = true;

            root.SetActive(false);
            if (confirm != null) confirm.SetActive(false);
            onDone?.Invoke(skill);
        }

        // ── 짓기 ────────────────────────────────────────

        private void Build()
        {
            UiKit.EnsureEventSystem();
            UiKit.BuildCanvas(gameObject, UiLayer.SkillRemove);

            UiKit.ModalParts m = UiKit.Modal(transform, "삭제할 스킬 고르기", PanelSize);
            root = m.Backdrop.gameObject;

            Image viewport = UiKit.Well(m.Body, "Viewport", raycast: true);
            UiKit.Stretch(viewport.rectTransform);
            viewport.gameObject.AddComponent<RectMask2D>();

            content = UiKit.NewRect(viewport.transform, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, names.Count * (RowHeight + RowGap) - RowGap + 2f * Pad);

            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            var menu = new KeyMenu(content);
            for (int i = 0; i < names.Count; i++)
            {
                string skill = names[i];
                RectTransform row = BuildRow(skill, i);
                menu.Add(row, i, null, () => Ask(skill));
            }

            // 가로 정렬 줄(m.Buttons)에 두면 커서 테두리까지 한 칸으로 세어 밀린다 — 판에 바로 놓는다.
            Button cancel = AddButton(m.Panel.transform, "취소", ButtonKind.Ghost, 0f, Back);
            menu.Add(cancel.GetComponent<RectTransform>(), names.Count, null, Back);

            menu.Moved += (_, now) => ScrollTo(now);
            listKeys = KeyMenuHost.Attach(root, menu);
        }

        private RectTransform BuildRow(string skill, int index)
        {
            SkillData data = run.Resolve(skill);
            string title = $"{skill}  ×{run.CountOf(skill)}";
            if (run.IsInAssaultSlot(skill))
                title += $"  <size={UiTheme.Size.Caption}>{UiText.Paint("총공격", UiTheme.Focus)}</size>";

            UiKit.OptionRowParts row = UiKit.OptionRow(content, "Row_" + skill, data != null ? data.icon : null, title,
                                                       data != null ? data.description : "", new Vector2(RowWidth, RowHeight));
            row.Body.verticalOverflow = VerticalWrapMode.Truncate;
            row.Body.resizeTextForBestFit = true;
            row.Body.resizeTextMinSize = UiTheme.Size.Micro;
            row.Body.resizeTextMaxSize = UiTheme.Size.Body;
            row.Button.onClick.AddListener(() => Ask(skill));

            return UiKit.Place(row.Button, new Vector2(0.5f, 1f), new Vector2(0f, -Pad - index * (RowHeight + RowGap)),
                               new Vector2(RowWidth, RowHeight));
        }

        /// <summary>커서가 옮겨 간 줄이 보이게 목록을 민다.</summary>
        private void ScrollTo(int index)
        {
            if (index < 0 || index >= names.Count) return;

            float top = index * (RowHeight + RowGap);
            float bottom = top + RowHeight + 2f * Pad;
            float y = Mathf.Clamp(content.anchoredPosition.y, bottom - ViewHeight, top);
            content.anchoredPosition = new Vector2(0f, Mathf.Max(0f, y));
        }

        private void BuildConfirm(string skill)
        {
            UiKit.ModalParts m = UiKit.Modal(transform, "스킬 삭제", ConfirmSize);
            confirm = m.Backdrop.gameObject;

            int count = run.CountOf(skill);
            string text = $"{UiText.Kw(skill)} 을(를) 삭제할까?\n\n";
            if (count > 1) text += $"가진 {count}개가 모두 사라진다.\n";
            if (run.IsInAssaultSlot(skill)) text += "총공격 편성에서도 빠진다.\n";
            text += UiText.Paint("되돌릴 수 없다.", UiTheme.Hp);

            Text body = UiKit.NewText(m.Body, "Body", UiTheme.Size.Body, UiTheme.TextMain, FontStyle.Normal);
            body.text = text;
            body.alignment = TextAnchor.MiddleCenter;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.Stretch(body.rectTransform);

            // [취소]를 먼저 넣어 커서가 거기서 시작한다 — 고른 키를 연달아 눌러도 안 지워진다.
            var menu = new KeyMenu(m.Panel.transform);
            Button no = AddButton(m.Panel.transform, "취소", ButtonKind.Ghost, -1f, Back);
            Button yes = AddButton(m.Panel.transform, "삭제", ButtonKind.Danger, 1f, Accept);
            menu.Add(no.GetComponent<RectTransform>(), 0, null, Back);
            menu.Add(yes.GetComponent<RectTransform>(), 0, null, Accept);
            KeyMenuHost.Attach(confirm, menu);
        }

        /// <param name="side">가운데에서 왼쪽(-1) · 오른쪽(1) · 한가운데(0).</param>
        private static Button AddButton(Transform panel, string label, ButtonKind kind, float side, Action onClick)
        {
            Button b = UiKit.NewButton(panel, "Btn_" + label, label, kind, ButtonSize);
            UiKit.Place(b, new Vector2(0.5f, 0f),
                        new Vector2(side * (ButtonSize.x + UiTheme.Space.S16) * 0.5f, UiTheme.Space.S24), ButtonSize);
            b.onClick.AddListener(() => onClick());
            return b;
        }
    }
}
