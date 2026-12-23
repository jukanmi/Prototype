using System;
using UnityEngine;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>
    /// 플레이 기록 창(<see cref="DebugKeys.PlayLogLabel"/>). 지금 참가자의 수치를 설문 순서로 보여 주고, 모아 둔 기록을 표로 뽑는다.
    /// 떠 있는 동안 게임을 멈춘다. 다른 창이 떠 있으면 안 열린다 — 잠금을 두 창이 나눠 쥐면 풀리는 순서가 꼬인다.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class PlayLogWindow : MonoBehaviour
    {
        private static readonly Vector2 PanelSize = new Vector2(1240f, 900f);
        private static readonly Vector2 ButtonSize = new Vector2(230f, UiTheme.ButtonHeight.Medium);

        private static PlayLogWindow instance;

        private GameObject root;
        private Text title;
        private Text body;
        private Text notice;
        private Button newPlayer;
        private bool isOpen;
        private float scaleBefore;

        private static bool IsOpenNow() => instance != null && instance.isOpen;

        private void Awake()
        {
            instance = this;
            GameplayModal.Register(IsOpenNow);
        }

        private void Update()
        {
            PlayerInputController input = PlayerInputController.Instance;

            if (isOpen)
            {
                bool cancel = input != null && input.CancelPressed && !GameplayModal.CancelConsumedThisFrame;
                if (cancel) GameplayModal.ConsumeCancel();
                if (cancel || DebugKeys.PlayLogPressed) Close();
                return;
            }

            if (!DebugKeys.PlayLogPressed || PlayLog.Session == null) return;
            if (GameplayModal.IsOpen || (input != null && input.GameplaySuspended)) return;
            Open();
        }

        private void Open()
        {
            if (root == null) Build();

            isOpen = true;
            scaleBefore = Time.timeScale;
            Time.timeScale = 0f;
            PlayerInputController.SetSuspended(true);

            notice.text = "";
            root.SetActive(true);
            Refresh();
        }

        private void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            root.SetActive(false);
            Time.timeScale = scaleBefore;
            PlayerInputController.SetSuspended(false);
        }

        private void Refresh()
        {
            title.text = $"플레이 기록 — 코드 {PlayLog.Session.code}";
            body.text = PlayLogReport.Describe(PlayLog.Session);
            newPlayer.interactable = PlayLog.Run == null;
        }

        // ── 버튼 ────────────────────────────────────────

        private void ExportTables()
        {
            PlayLog.Save();
            try
            {
                int count = PlayLogReport.Export(PlayLog.Folder);
                notice.text = count > 0
                    ? $"{count}명의 기록을 표로 저장했다 — {PlayLogReport.PlayersFile} · {PlayLogReport.NodesFile}"
                    : "아직 저장된 기록이 없다. 런을 시작하면 쌓인다.";
            }
            catch (Exception e)
            {
                // 엑셀로 열어 둔 채 다시 뽑는 경우가 대부분이다.
                notice.text = "표를 못 썼다. 엑셀에서 열려 있으면 닫고 다시 누른다.";
                Debug.LogWarning($"[PlayLog] 표 저장 실패 — {e.Message}");
            }
        }

        private static void OpenFolder()
        {
            System.IO.Directory.CreateDirectory(PlayLog.Folder);
            Application.OpenURL(new Uri(PlayLog.Folder).AbsoluteUri);
        }

        /// <summary>같은 PC에서 다음 사람. 런 도중에는 잠겨 있다.</summary>
        private void NextPlayer()
        {
            if (PlayLog.Run != null) return;
            PlayLog.Save();
            PlayLog.StartSession();
            notice.text = "새 참가자로 바꿨다. 이 코드를 설문지에 적는다.";
            Refresh();
        }

        // ── 짓기 ────────────────────────────────────────

        private void Build()
        {
            root = new GameObject("Root", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            UiKit.BuildCanvas(root, UiLayer.PlaytestWindow);
            UiKit.EnsureEventSystem();

            UiKit.ModalParts m = UiKit.Modal(root.transform, "플레이 기록", PanelSize);
            title = m.Title;

            body = UiKit.NewText(m.Body, "Stats", UiTheme.Size.Body, UiTheme.TextMain, FontStyle.Normal);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Truncate;
            body.supportRichText = true;
            // 판이 많아져 넘칠 때는 글자를 줄여 담는다.
            body.resizeTextForBestFit = true;
            body.resizeTextMinSize = UiTheme.Size.Micro;
            body.resizeTextMaxSize = UiTheme.Size.Body;
            UiKit.Stretch(body.rectTransform);
            body.rectTransform.offsetMin = new Vector2(0f, 44f);

            notice = UiKit.NewText(m.Body, "Notice", UiTheme.Size.Caption, UiTheme.Gold, FontStyle.Normal);
            UiKit.Place(notice, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(1100f, 32f));

            AddButton(m.Buttons, "표로 저장", ButtonKind.Primary, ExportTables);
            AddButton(m.Buttons, "폴더 열기", ButtonKind.Normal, OpenFolder);
            newPlayer = AddButton(m.Buttons, "새 참가자", ButtonKind.Normal, NextPlayer);
            AddButton(m.Buttons, $"닫기 ({DebugKeys.PlayLogLabel})", ButtonKind.Normal, Close);
        }

        private static Button AddButton(RectTransform row, string label, ButtonKind kind, Action onClick)
        {
            Button b = UiKit.NewButton(row, "Btn_" + label, label, kind, ButtonSize);
            b.onClick.AddListener(() => onClick());
            return b;
        }
    }
}
