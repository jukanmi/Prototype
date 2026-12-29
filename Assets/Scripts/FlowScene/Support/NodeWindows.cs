// 비전투 칸 · 마을의 창 공용 조각. 상점 창 본체는 ShopWindow.cs에 있다.
// 이벤트 · 모닥불은 창이 아니라 화면 아래 대화창(DialogueWindow)에서 이어진다.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Prototype
{
    public static class NodeWindows
    {
        public static readonly Color BackdropColor = UiTheme.Ink.WithAlpha(1f);
        public static readonly Color PanelColor = UiTheme.Ink.WithAlpha(0.97f);
        public static readonly Color TitleColor = UiTheme.Gold;
        public static readonly Color BodyColor = UiTheme.TextMain;
        public static readonly Color SubColor = UiTheme.TextSub;
        public static readonly Color ButtonColor = UiTheme.ButtonNormal;
        public static readonly Color ExitColor = UiKit.ButtonFill(ButtonKind.Ghost);
        public static readonly Color WarnColor = UiTheme.Hp;

        public static readonly Vector2 ExitSize = new Vector2(240f, 64f);

        /// <summary>아래 대화창 윗변과 그 위에 얹는 패널 사이.</summary>
        public const float DialogueGap = 20f;

        /// <summary>화면을 덮는 바탕과 가운데 패널. 패널을 돌려준다.</summary>
        public static RectTransform Panel(Transform root, string title, Vector2 size)
        {
            Image backdrop = UiKit.NewImage(root, "Backdrop", BackdropColor, raycast: true);
            UiKit.Stretch(backdrop.rectTransform);

            return TitledPanel(backdrop.transform, title, size, new Vector2(0.5f, 0.5f), Vector2.zero);
        }

        /// <summary>
        /// 화면을 덮지 않고 아래 대화창(<see cref="DialogueWindow"/>) 바로 위에 뜨는 패널 — 칸 화면이 그대로 보인다.
        /// 조작 설명은 대화창이 맡는다(<see cref="DialogueWindow.Hold"/>).
        /// </summary>
        public static RectTransform PanelAboveDialogue(Transform root, string title, Vector2 size)
            => TitledPanel(root, title, size, new Vector2(0.5f, 0f), new Vector2(0f, DialogueWindow.Top + DialogueGap));

        private static RectTransform TitledPanel(Transform parent, string title, Vector2 size, Vector2 anchor, Vector2 position)
        {
            Image panel = UiKit.NewImage(parent, "Panel", PanelColor);
            RectTransform rect = UiKit.Place(panel, anchor, position, size);

            Text t = UiKit.NewText(rect, "Title", 40, TitleColor, FontStyle.Bold);
            t.text = title;
            UiKit.Place(t, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(size.x, 60f));

            return rect;
        }

        /// <summary>패널 아래쪽 가운데 버튼 하나. [닫기] 등이 쓴다.</summary>
        public static Button BottomButton(RectTransform panel, string label, Color color, Action onClick)
        {
            Button b = UiKit.CreateButton(panel, "Btn_" + label, label, color, ExitSize, 26);
            UiKit.Place(b, new Vector2(0.5f, 0f), new Vector2(0f, 60f), ExitSize);
            b.onClick.AddListener(() => onClick?.Invoke());
            return b;
        }

        /// <summary>
        /// 이 파티가 쓸 수 있는 스킬 전부. 편성에 없는 직업은 빠진다.
        /// 단독 실행이면 편성을 몰라 거르지 않는다.
        /// </summary>
        public static List<SkillData> AvailableSkills(IReadOnlyList<PartyMemberData> roster)
        {
            RunProgression run = RunProgression.Current;
            List<Role> roles = roster != null ? PartyAssembleRules.RolesOf(roster) : null;
            return SkillCatalog.Pool(roles, run.OwnedSkills);
        }
    }
}
