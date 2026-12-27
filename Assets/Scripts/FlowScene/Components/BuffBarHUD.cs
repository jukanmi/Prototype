using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>
    /// 버프칸 — 얻은 스크롤이 떠 있는 줄. 런 바(<see cref="RunBarHUD"/>)의 층 표시 오른쪽에 붙는다.
    ///
    /// <list type="bullet">
    /// <item><b>기다리는 것</b>은 흐리게, <b>효과가 도는 것</b>은 밝게 초록 테두리로. 도는 것이 앞에 선다.</item>
    /// <item>오른쪽 아래 숫자는 기다리는 개수(2개부터), 가운데 큰 숫자는 남은 초.</item>
    /// <item>마우스를 올리면 발동 조건과 효과가 뜬다.</item>
    /// </list>
    ///
    /// 스크롤이 쓰이면 주인공 머리 위에 "발동!"을 띄운다.
    /// </summary>
    public class BuffBarHUD : MonoBehaviour
    {
        public const int MaxCells = 8;

        /// <summary>런 바 가운데(층 표시)에서 첫 칸까지.</summary>
        private const float FromCenter = 120f;

        private sealed class Cell
        {
            public GameObject root;
            public Outline rim;
            public Image icon;
            public Text letter, count;
            public UiTooltip tip;
        }

        private readonly List<Cell> cells = new List<Cell>();
        private RunProgression run;

        // ── 테스트가 읽는 것 ─────────────────────────────

        public int VisibleCount => cells.Count(c => c.root.activeSelf);
        public string LetterAt(int i) => cells[i].letter.text;
        public string CountAt(int i) => cells[i].count.text;

        public static BuffBarHUD Create(Transform parent)
        {
            RectTransform root = UiKit.NewRect(parent, "BuffBar");
            float width = MaxCells * (RunBarHUD.SlotSize + UiTheme.Space.S8);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0f, 0.5f);
            root.anchoredPosition = new Vector2(FromCenter, 0f);
            root.sizeDelta = new Vector2(width, RunBarHUD.SlotSize);

            BuffBarHUD bar = root.gameObject.AddComponent<BuffBarHUD>();
            for (int i = 0; i < MaxCells; i++) bar.cells.Add(bar.BuildCell(i));
            return bar;
        }

        private Cell BuildCell(int index)
        {
            Image well = UiKit.Well(transform, $"Buff_{index}", raycast: true);
            RectTransform r = well.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(index * (RunBarHUD.SlotSize + UiTheme.Space.S8), 0f);
            r.sizeDelta = new Vector2(RunBarHUD.SlotSize, RunBarHUD.SlotSize);

            var cell = new Cell { root = well.gameObject, rim = UiKit.AddRim(well, UiTheme.Rim) };

            cell.icon = UiKit.NewImage(r, "Icon", Color.white);
            UiKit.Stretch(cell.icon.rectTransform, 3f);
            cell.icon.preserveAspect = true;

            cell.letter = UiKit.NewText(r, "Letter", UiTheme.Size.Body, UiTheme.TextMain, FontStyle.Bold);
            cell.letter.alignment = TextAnchor.MiddleCenter;
            UiKit.Stretch(cell.letter.rectTransform);

            cell.count = UiKit.NewText(r, "Count", UiTheme.Size.Micro, UiTheme.Gold, FontStyle.Bold);
            cell.count.alignment = TextAnchor.LowerRight;
            UiKit.Stretch(cell.count.rectTransform, 2f);

            cell.tip = UiTooltip.Attach(cell.root, "", "");
            cell.root.SetActive(false);
            return cell;
        }

        // ── 값 ───────────────────────────────────────────

        /// <summary>지금 값으로 다시 쓴다. 런 바가 짧은 주기로 부른다.</summary>
        public void Refresh()
        {
            RunProgression now = RunProgression.Current;

            // 한 종류가 한 칸이다. 도는 것이 먼저, 그다음 얻은 순서.
            List<ScrollData> kinds = now.ActiveScrolls.Select(a => a.Data).Concat(now.Scrolls).Distinct().ToList();

            for (int i = 0; i < cells.Count; i++)
            {
                Cell cell = cells[i];
                cell.root.SetActive(i < kinds.Count);
                if (i >= kinds.Count) continue;

                // 칸이 모자라면 마지막 칸에 몇 종류가 더 있는지 적는다.
                if (i == cells.Count - 1 && kinds.Count > cells.Count) ShowMore(cell, kinds.Skip(i).ToList());
                else Show(cell, kinds[i], now);
            }
        }

        private static void Show(Cell cell, ScrollData scroll, RunProgression run)
        {
            ActiveScroll active = run.ActiveScrolls.FirstOrDefault(a => a.Data == scroll);
            bool on = active != null;
            bool timed = on && active.IsTimed;
            int held = run.Scrolls.Count(s => s == scroll);

            cell.icon.enabled = scroll.icon != null;
            cell.icon.sprite = scroll.icon;
            cell.icon.color = Color.white.WithAlpha(!on ? 0.45f : timed ? 0.6f : 1f);

            // 남은 초가 있으면 그게 먼저다. 아이콘이 없는 스크롤은 첫 글자로 알아본다.
            cell.letter.text = timed ? Mathf.CeilToInt(active.Left).ToString()
                             : scroll.icon == null ? scroll.Label.Substring(0, 1) : "";
            cell.letter.color = on ? UiTheme.Buff : UiTheme.TextSub;

            cell.count.text = held > 1 || (on && held > 0) ? held.ToString() : "";
            cell.rim.effectColor = on ? UiTheme.Buff : UiTheme.Rim.WithAlpha(0.35f);

            cell.tip.Title = scroll.Label;
            cell.tip.Body = ScrollText.Tooltip(scroll);
        }

        private static void ShowMore(Cell cell, List<ScrollData> rest)
        {
            cell.icon.enabled = false;
            cell.letter.text = $"+{rest.Count}";
            cell.letter.color = UiTheme.TextSub;
            cell.count.text = "";
            cell.rim.effectColor = UiTheme.Rim.WithAlpha(0.35f);
            cell.tip.Title = "그 밖의 스크롤";
            cell.tip.Body = string.Join("\n", rest.Select(s => s.Label));
        }

        // ── "발동!" ──────────────────────────────────────

        private void OnEnable()
        {
            run = RunProgression.Current;
            run.OnScrollsFired += Announce;
            run.OnReviveUsed += AnnounceRevive;
        }

        private void OnDisable()
        {
            if (run != null)
            {
                run.OnScrollsFired -= Announce;
                run.OnReviveUsed -= AnnounceRevive;
            }
            run = null;
        }

        private static void Announce(IReadOnlyList<ScrollData> fired)
            => Popup(string.Join(" · ", fired.Select(s => s.Label)) + " 발동!");

        private void AnnounceRevive() => Popup($"부활! 남은 횟수 {run.Revives}");

        /// <summary>몸이 없는 화면(지도)에서는 안 띄운다.</summary>
        private static void Popup(string text)
        {
            PartyAssembler party = FindAnyObjectByType<PartyAssembler>();
            if (party == null || party.Hero == null) return;

            LootPickup.Popup(party.Hero.Physics.GroundPosition, text, UiTheme.Buff);
        }
    }
}
