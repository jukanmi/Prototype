#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Prototype
{
    internal sealed class CombatDebugPanel
    {
        internal enum Tab { Action, Damage, Skill }

        private const float RefreshInterval = 0.1f;
        private readonly GameObject root;
        private readonly GameObject window;
        private readonly GameObject showButton;
        private readonly CombatDebug combatDebug;
        private readonly Text telemetry;
        private readonly DamageDebugView damage;
        private readonly SkillDebugView skills;
        private readonly Dictionary<Tab, Text> tabs = new Dictionary<Tab, Text>();
        private readonly GameObject damageOptions;
        private Tab shown;
        private readonly List<(Text Label, string Name, Func<bool> IsEnabled)> switches =
            new List<(Text Label, string Name, Func<bool> IsEnabled)>();
        private float refreshAt;

        internal CombatDebugPanel(Transform parent, CombatDebug combatDebug, UnityAction capture)
        {
            this.combatDebug = combatDebug;
            root = UiKit.NewRect(parent, "CombatDebugPanel").gameObject;
            UiKit.BuildCanvas(root, UiLayer.DebugPanel);

            Image plate = UiKit.FramedPlate(root.transform, "Panel", UiTheme.InkDeep, raycast: true);
            UiKit.Place(plate, Vector2.right, new Vector2(-24f, 24f), new Vector2(720f, 632f));
            Transform panel = plate.transform;
            window = plate.gameObject;

            Button show = AddButton(root.transform, "ShowWindow", "디버그 창 보이기", ButtonKind.Normal, 0f, 0f, 200f,
                                    () => SetWindowShown(true));
            UiKit.Place(show, Vector2.right, new Vector2(-24f, 24f), new Vector2(200f, 36f));
            showButton = show.gameObject;

            AddText(panel, "Title", $"Combat Debug [{DebugKeys.CombatPanelLabel}]", UiTheme.Size.Heading, 20f, 16f, 380f, 38f);
            AddButton(panel, "HideWindow", "창 숨기기", ButtonKind.Normal, 412f, 16f, 112f, () => SetWindowShown(false));
            AddButton(panel, "Capture", $"Capture ({DebugKeys.CaptureLabel})", ButtonKind.Primary, 532f, 16f, 168f, capture);
            AddSwitch(panel, "Hitboxes", 20f, 64f, 160f, () => combatDebug.ShowHitboxes,
                      () => combatDebug.ShowHitboxes = !combatDebug.ShowHitboxes);
            AddSwitch(panel, "Hurtboxes", 192f, 64f, 160f, () => combatDebug.ShowHurtboxes,
                      () => combatDebug.ShowHurtboxes = !combatDebug.ShowHurtboxes);
            AddSwitch(panel, "피격 무적", 364f, 64f, 160f, () => combatDebug.ShowHitInvuln,
                      () => combatDebug.ShowHitInvuln = !combatDebug.ShowHitInvuln);
            AddText(panel, "LogHeading", "BattleLog", UiTheme.Size.Body, 20f, 108f, 680f, 24f);

            int index = 0;
            foreach (LogCategory category in Enum.GetValues(typeof(LogCategory)))
            {
                if (category == LogCategory.None || category == LogCategory.All) continue;
                AddSwitch(panel, category.ToString(), 20f + index % 4 * 172f, 138f + index / 4 * 42f, 164f,
                          () => BattleLog.IsEnabled(category), () => BattleLog.Mask ^= category);
                index++;
            }

            telemetry = AddText(panel, "Telemetry", "", UiTheme.Size.Body, 20f, 276f, 680f, 340f);
            telemetry.alignment = TextAnchor.UpperLeft;
            telemetry.supportRichText = false;

            RectTransform damageRoot = UiKit.NewRect(panel, "Damage");
            UiKit.Place(damageRoot, Vector2.up, new Vector2(20f, -276f), new Vector2(680f, 340f));
            damage = new DamageDebugView(damageRoot, combatDebug);

            AddTab(panel, Tab.Action, "행동", 20f);
            AddTab(panel, Tab.Damage, "데미지", 128f);
            AddTab(panel, Tab.Skill, "스킬", 236f);

            RectTransform skillRoot = UiKit.NewRect(panel, "Skill");
            UiKit.Place(skillRoot, Vector2.up, new Vector2(20f, -276f), new Vector2(680f, 340f));
            RectTransform roles = UiKit.NewRect(panel, "SkillRoles");
            UiKit.Place(roles, Vector2.up, new Vector2(360f, -230f), new Vector2(340f, 36f));
            SkillCatalog catalog = SkillCatalog.Get();
            skills = new SkillDebugView(skillRoot, roles, catalog != null ? catalog.Skills : null);

            RectTransform options = UiKit.NewRect(panel, "DamageOptions");
            UiKit.Place(options, Vector2.up, new Vector2(360f, -230f), new Vector2(340f, 36f));
            damageOptions = options.gameObject;
            AddSwitch(options, "적 공격", 0f, 0f, 164f, () => damage.ShowEnemyAttacks, () =>
            {
                damage.ShowEnemyAttacks = !damage.ShowEnemyAttacks;
                damage.Refresh();
            });
            AddSwitch(options, "고정", 176f, 0f, 164f, () => damage.Pinned, () =>
            {
                damage.Pinned = !damage.Pinned;
                damage.Refresh();
            });
            ShowTab(Tab.Action);
        }

        internal void SetVisible(bool visible)
        {
            root.SetActive(visible);
            if (visible) SetWindowShown(true);
        }

        /// <summary>창만 접고 편다. 디버그는 켜진 채라 히트박스 · 강인도 게이지 · 깜빡임은 계속 보인다.</summary>
        private void SetWindowShown(bool shown)
        {
            window.SetActive(shown);
            showButton.SetActive(!shown);
            if (!shown) return;
            refreshAt = 0f;
            Refresh();
        }

        internal void Refresh()
        {
            if (!window.activeSelf || Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + RefreshInterval;
            switch (shown)
            {
                case Tab.Damage: damage.Refresh(); break;
                case Tab.Skill:  skills.Refresh(); break;
                default:         telemetry.text = combatDebug.PanelText(); break;
            }
            RefreshSwitches();
        }

        private void AddTab(Transform parent, Tab tab, string name, float x)
            => tabs[tab] = AddButton(parent, name, name, ButtonKind.Normal, x, 230f, 100f, () => ShowTab(tab))
                .GetComponentInChildren<Text>();

        internal void ShowTab(Tab tab)
        {
            shown = tab;
            telemetry.gameObject.SetActive(tab == Tab.Action);
            damage.SetVisible(tab == Tab.Damage);
            damageOptions.SetActive(tab == Tab.Damage);
            skills.SetVisible(tab == Tab.Skill);
            foreach (KeyValuePair<Tab, Text> entry in tabs)
                entry.Value.color = entry.Key == tab ? UiTheme.Gold : UiTheme.TextOff;
            refreshAt = 0f;
            Refresh();
        }

        private void AddSwitch(Transform parent, string name, float x, float y, float width,
                               Func<bool> isEnabled, UnityAction toggle)
        {
            Button button = AddButton(parent, name, name, ButtonKind.Normal, x, y, width, () =>
            {
                toggle();
                RefreshSwitches();
            });
            switches.Add((button.GetComponentInChildren<Text>(), name, isEnabled));
        }

        private void RefreshSwitches()
        {
            foreach (var entry in switches)
            {
                bool enabled = entry.IsEnabled();
                entry.Label.text = $"{entry.Name} {(enabled ? "ON" : "OFF")}";
                entry.Label.color = enabled ? UiTheme.TextMain : UiTheme.TextOff;
            }
        }

        internal static Button AddButton(Transform parent, string name, string label, ButtonKind kind,
                                        float x, float y, float width, UnityAction onClick)
        {
            Button button = UiKit.NewButton(parent, name, label, kind, new Vector2(width, 36f));
            UiKit.Place(button, Vector2.up, new Vector2(x, -y), new Vector2(width, 36f));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(onClick);
            // 눌린 단추가 선택된 채 남으면 다음 Enter가 그 단추를 또 누른다.
            button.onClick.AddListener(() => { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); });
            return button;
        }

        private static Text AddText(Transform parent, string name, string content, int fontSize,
                                    float x, float y, float width, float height)
        {
            Text text = UiKit.NewText(parent, name, fontSize, UiTheme.TextMain, FontStyle.Normal);
            text.text = content;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            UiKit.Place(text, Vector2.up, new Vector2(x, -y), new Vector2(width, height));
            return text;
        }
    }
}
#endif
