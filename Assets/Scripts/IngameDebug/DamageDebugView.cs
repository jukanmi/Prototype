#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>
    /// 전투 디버그 패널의 데미지 탭. 위에는 마지막 한 타의 계산 과정, 아래에는 최근 타격 목록.
    /// 글꼴이 고정폭이 아니라 열마다 <see cref="Text"/>를 따로 두고 줄만 맞춘다.
    /// </summary>
    internal sealed class DamageDebugView
    {
        private const int Rows = 7;
        private const float DetailTop = 4f, DetailHeight = 150f, ListTop = 162f, ListHeight = 174f;

        private readonly CombatDebug source;
        private readonly GameObject root;
        private readonly Text title, formula, note, value, outcome;
        private readonly Text[] columns;
        private readonly List<DamageTrace> shown = new List<DamageTrace>();

        private static readonly (string Head, float X, float Width, TextAnchor Align)[] Layout =
        {
            ("공격", 0f, 150f, TextAnchor.UpperLeft), ("대상", 156f, 180f, TextAnchor.UpperLeft),
            ("원본", 340f, 80f, TextAnchor.UpperRight), ("G", 424f, 56f, TextAnchor.UpperRight),
            ("C", 484f, 56f, TextAnchor.UpperRight), ("V", 544f, 56f, TextAnchor.UpperRight),
            ("최종", 604f, 76f, TextAnchor.UpperRight),
        };

        /// <summary>켜면 화면을 멈춘다. 기록은 계속 쌓인다.</summary>
        internal bool Pinned { get; set; }

        /// <summary>아군이 맞은 피해도 보인다.</summary>
        internal bool ShowEnemyAttacks { get; set; }

        internal DamageDebugView(RectTransform parent, CombatDebug source)
        {
            this.source = source;
            root = parent.gameObject;

            title = AddText("Title", UiTheme.Size.Body, 0f, DetailTop, 680f, 26f, TextAnchor.UpperLeft);
            formula = AddText("Formula", UiTheme.Size.Caption, 0f, DetailTop + 30f, 330f, 100f, TextAnchor.UpperLeft);
            note = AddText("Note", UiTheme.Size.Caption, 336f, DetailTop + 30f, 220f, 100f, TextAnchor.UpperLeft);
            note.color = UiTheme.TextSub;
            value = AddText("Value", UiTheme.Size.Caption, 560f, DetailTop + 30f, 120f, 100f, TextAnchor.UpperRight);
            outcome = AddText("Outcome", UiTheme.Size.Caption, 0f, DetailTop + DetailHeight - 22f, 680f, 22f, TextAnchor.UpperLeft);

            Image line = UiKit.NewImage(parent, "Line", UiTheme.Rim);
            UiKit.Place(line, Vector2.up, new Vector2(0f, -(ListTop - 4f)), new Vector2(680f, 1f));

            columns = new Text[Layout.Length];
            for (int i = 0; i < Layout.Length; i++)
                columns[i] = AddText("Column" + i, UiTheme.Size.Caption, Layout[i].X, ListTop, Layout[i].Width, ListHeight, Layout[i].Align);
        }

        internal void SetVisible(bool visible) => root.SetActive(visible);

        internal void Refresh()
        {
            if (Pinned) return;

            shown.Clear();
            for (int i = source.Damages.Count - 1; i >= 0 && shown.Count < Rows; i--)
                if (ShowEnemyAttacks || source.Damages[i].HitsEnemy) shown.Add(source.Damages[i]);

            DrawDetail();
            DrawList();
        }

        private void DrawDetail()
        {
            if (shown.Count == 0)
            {
                title.text = "아직 들어간 피해가 없다";
                formula.text = note.text = value.text = outcome.text = "";
                return;
            }

            DamageTrace t = shown[0];
            title.text = $"{Short(t.Label, 16)}   {Short(t.Attacker, 18)} → {Short(t.Victim, 18)}" +
                         (t.Critical ? "   " + UiText.Paint("치명타!", UiTheme.Gold) : "");
            formula.text = $"{t.Source}\n× G {Scale(t.GroggyScale)}\n× C {Scale(t.CriticalScale)}\n× V {Scale(t.TakenScale)}\n반올림";
            note.text = $"원본\n{t.ToughnessName}\n{t.CriticalName}\n받는 피해 배율\n최소 1";
            value.text = $"{t.Raw:0.##}\n{t.AfterGroggy:0.##}\n{t.AfterCritical:0.##}\n{t.AfterTaken:0.##}\n" +
                         UiText.Paint(t.Final.ToString(), UiTheme.Gold);
            outcome.text = t.Outcome;
        }

        private void DrawList()
        {
            Fill(0, t => Short(t.Label, 9));
            Fill(1, t => Short(t.Victim, 18));
            Fill(2, t => t.Raw.ToString("0.##"));
            Fill(3, t => Scale(t.GroggyScale));
            Fill(4, t => t.CriticalChance > 0f ? Scale(t.CriticalScale) : "-");
            Fill(5, t => Scale(t.TakenScale));
            Fill(6, t => t.Critical ? UiText.Paint(t.Final.ToString(), UiTheme.Gold) : t.Final.ToString());
        }

        private void Fill(int column, Func<DamageTrace, string> cell)
        {
            var text = new StringBuilder(UiText.Paint(Layout[column].Head, UiTheme.TextSub));
            foreach (DamageTrace trace in shown) text.Append('\n').Append(cell(trace));
            columns[column].text = text.ToString();
        }

        /// <summary>1이 아닌 배율만 색을 준다. 커지면 금색, 줄면 파랑.</summary>
        internal static string Scale(float scale)
        {
            string text = scale.ToString("0.##");
            if (Mathf.Abs(scale - 1f) < 0.005f) return text;
            return UiText.Paint(text, scale > 1f ? UiTheme.Gold : UiTheme.Guard);
        }

        /// <summary>줄바꿈되면 옆 열과 줄이 어긋나서 길면 자른다.</summary>
        private static string Short(string text, int max) => text.Length <= max ? text : text.Substring(0, max - 1) + "…";

        private Text AddText(string name, int fontSize, float x, float y, float width, float height, TextAnchor align)
        {
            Text text = UiKit.NewText(root.transform, name, fontSize, UiTheme.TextMain, FontStyle.Normal);
            text.alignment = align;
            UiKit.Place(text, Vector2.up, new Vector2(x, -y), new Vector2(width, height));
            return text;
        }
    }
}
#endif
