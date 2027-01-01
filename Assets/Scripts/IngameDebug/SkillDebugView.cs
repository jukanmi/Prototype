#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>전투 디버그 패널의 스킬 탭. 직업별로 스킬을 골라 얻고 · 강화하고 · 바로 시전한다.</summary>
    internal sealed class SkillDebugView
    {
        private const float Width = 680f, ListHeight = 304f, RowPitch = 38f;

        private sealed class Row
        {
            internal SkillData Skill;
            internal Text Level, UpLabel, DownLabel;
            internal Button Up, Down;
        }

        private readonly GameObject root, filterRoot;
        private readonly ScrollRect scroll;
        private readonly Text status;
        private readonly Dictionary<Role, RectTransform> lists = new Dictionary<Role, RectTransform>();
        private readonly Dictionary<Role, Text> filters = new Dictionary<Role, Text>();
        private readonly List<Row> rows = new List<Row>();

        private static RunProgression Run => RunProgression.Current;

        /// <param name="filterParent">직업 단추가 들어갈 자리. 폭 340.</param>
        internal SkillDebugView(RectTransform parent, RectTransform filterParent, IReadOnlyList<SkillData> skills)
        {
            root = parent.gameObject;
            filterRoot = filterParent.gameObject;

            Image viewport = UiKit.NewImage(parent, "Viewport", Color.clear, raycast: true);
            UiKit.Place(viewport, Vector2.up, Vector2.zero, new Vector2(Width, ListHeight));
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = (RectTransform)viewport.transform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = RowPitch;

            status = AddText(parent, "Status", UiTheme.Size.Caption, 0f, ListHeight + 8f, Width, 24f);
            status.color = UiTheme.TextSub;
            status.text = skills == null || skills.Count == 0
                ? "SkillCatalog 에셋에 스킬이 없다"
                : "시전은 확률 · 쿨타임을 건너뛴다. 안 가진 스킬은 Lv1로 나간다.";

            float x = 0f;
            foreach (Role role in Enum.GetValues(typeof(Role)))
            {
                Button filter = CombatDebugPanel.AddButton(filterParent, role.ToString(), RoleNames.Of(role), ButtonKind.Normal,
                                                           x, 0f, 82f, () => ShowRole(role));
                filters[role] = filter.GetComponentInChildren<Text>();
                x += 86f;
                lists[role] = BuildList(role, skills);
            }

            ShowRole(Role.Warrior);
        }

        internal void SetVisible(bool visible)
        {
            root.SetActive(visible);
            filterRoot.SetActive(visible);
        }

        internal void ShowRole(Role role)
        {
            foreach (KeyValuePair<Role, RectTransform> list in lists)
            {
                list.Value.gameObject.SetActive(list.Key == role);
                filters[list.Key].color = list.Key == role ? UiTheme.Gold : UiTheme.TextOff;
            }

            scroll.content = lists[role];
            lists[role].anchoredPosition = Vector2.zero;
        }

        /// <summary>보상이나 상점에서 바뀐 것도 보이게 매번 런에서 다시 읽는다.</summary>
        internal void Refresh()
        {
            foreach (Row row in rows)
            {
                int level = DebugSkillTool.LevelOf(Run, row.Skill);
                row.Level.text = level > 0 ? $"Lv{level}  ×{SkillFusion.DamageMul(level):0.##}" : "없음";
                row.Level.color = level > 0 ? UiTheme.TextMain : UiTheme.TextOff;
                row.UpLabel.text = level > 0 ? "강화" : "획득";
                row.DownLabel.text = level == 1 ? "버리기" : "낮추기";
                row.Up.interactable = level < DebugSkillTool.MaxLevel;
                row.Down.interactable = level > 0;
            }
        }

        private RectTransform BuildList(Role role, IReadOnlyList<SkillData> skills)
        {
            RectTransform list = UiKit.NewRect(scroll.transform, "List" + role);
            float y = 0f;
            if (skills != null)
                foreach (SkillData skill in skills)
                {
                    if (skill == null || skill.role != role || RunSkills.KeyOf(skill) == null) continue;
                    AddRow(list, skill, y);
                    y += RowPitch;
                }

            UiKit.Place(list, Vector2.up, Vector2.zero, new Vector2(Width, y));
            return list;
        }

        private void AddRow(RectTransform list, SkillData skill, float y)
        {
            RectTransform line = UiKit.NewRect(list, skill.skillName);
            UiKit.Place(line, Vector2.up, new Vector2(0f, -y), new Vector2(Width, RowPitch));

            AddText(line, "Name", UiTheme.Size.Body, 0f, 0f, 210f, 36f).text = skill.skillName;
            Text phase = AddText(line, "Phase", UiTheme.Size.Caption, 214f, 0f, 60f, 36f);
            phase.text = PhaseName(skill.phase);
            phase.color = UiTheme.TextSub;

            var row = new Row { Skill = skill, Level = AddText(line, "Level", UiTheme.Size.Body, 280f, 0f, 120f, 36f) };
            row.Down = CombatDebugPanel.AddButton(line, "Down", "", ButtonKind.Normal, 408f, 0f, 84f, () => Step(skill, false));
            row.Up = CombatDebugPanel.AddButton(line, "Up", "", ButtonKind.Normal, 500f, 0f, 84f, () => Step(skill, true));
            CombatDebugPanel.AddButton(line, "Cast", "시전", ButtonKind.Primary, 592f, 0f, 84f,
                                       () => status.text = DebugSkillTool.Cast(Run, skill));
            row.DownLabel = row.Down.GetComponentInChildren<Text>();
            row.UpLabel = row.Up.GetComponentInChildren<Text>();
            rows.Add(row);
        }

        private void Step(SkillData skill, bool up)
        {
            DebugSkillTool.Step(Run, skill, up);
            int level = DebugSkillTool.LevelOf(Run, skill);
            status.text = level > 0 ? $"{skill.skillName} Lv{level} 보유 — 평타에서도 확률로 나간다" : $"{skill.skillName}을(를) 버렸다";
            Refresh();
        }

        private static string PhaseName(SkillPhase phase)
        {
            switch (phase)
            {
                case SkillPhase.Starter:   return "시동";
                case SkillPhase.Sustainer: return "유지";
                case SkillPhase.Finisher:  return "마무리";
                default:                   return "-";
            }
        }

        private static Text AddText(Transform parent, string name, int fontSize, float x, float y, float width, float height)
        {
            Text text = UiKit.NewText(parent, name, fontSize, UiTheme.TextMain, FontStyle.Normal);
            text.alignment = TextAnchor.MiddleLeft;
            UiKit.Place(text, Vector2.up, new Vector2(x, -y), new Vector2(width, height));
            return text;
        }
    }
}
#endif
