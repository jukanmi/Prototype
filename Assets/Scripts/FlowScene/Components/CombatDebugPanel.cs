#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Prototype
{
    internal sealed class CombatDebugPanel
    {
        private const float RefreshInterval = 0.1f;
        private readonly GameObject root;
        private readonly CombatDebug combatDebug;
        private readonly Text telemetry;
        private readonly List<(Text Label, string Name, Func<bool> IsEnabled)> switches =
            new List<(Text Label, string Name, Func<bool> IsEnabled)>();
        private float refreshAt;

        internal CombatDebugPanel(Transform parent, CombatDebug combatDebug, UnityAction capture)
        {
            this.combatDebug = combatDebug;
            root = UiKit.NewRect(parent, "CombatDebugPanel").gameObject;
            UiKit.BuildCanvas(root, UiLayer.DebugPanel);

            Image plate = UiKit.FramedPlate(root.transform, "Panel", UiTheme.InkDeep, raycast: true);
            UiKit.Place(plate, Vector2.right, new Vector2(-24f, 24f), new Vector2(720f, 560f));
            Transform panel = plate.transform;

            AddText(panel, "Title", $"Combat Debug [{DebugKeys.CombatPanelLabel}]", UiTheme.Size.Heading, 20f, 16f, 460f, 38f);
            AddButton(panel, "Capture", $"Capture ({DebugKeys.CaptureLabel})", ButtonKind.Primary, 532f, 16f, 168f, capture);
            AddSwitch(panel, "Hitboxes", 20f, 64f, 160f, () => combatDebug.ShowHitboxes,
                      () => combatDebug.ShowHitboxes = !combatDebug.ShowHitboxes);
            AddSwitch(panel, "Hurtboxes", 192f, 64f, 160f, () => combatDebug.ShowHurtboxes,
                      () => combatDebug.ShowHurtboxes = !combatDebug.ShowHurtboxes);
            AddText(panel, "LogHeading", "BattleLog", UiTheme.Size.Body, 20f, 108f, 680f, 24f);

            int index = 0;
            foreach (LogCategory category in Enum.GetValues(typeof(LogCategory)))
            {
                if (category == LogCategory.None || category == LogCategory.All) continue;
                AddSwitch(panel, category.ToString(), 20f + index % 4 * 172f, 138f + index / 4 * 42f, 164f,
                          () => BattleLog.IsEnabled(category), () => BattleLog.Mask ^= category);
                index++;
            }

            telemetry = AddText(panel, "Telemetry", "", UiTheme.Size.Body, 20f, 230f, 680f, 312f);
            telemetry.alignment = TextAnchor.UpperLeft;
            telemetry.supportRichText = false;
        }

        internal void SetVisible(bool visible)
        {
            root.SetActive(visible);
            if (!visible) return;
            refreshAt = 0f;
            Refresh();
        }

        internal void Refresh()
        {
            if (Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + RefreshInterval;
            telemetry.text = combatDebug.PanelText();
            RefreshSwitches();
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

        private static Button AddButton(Transform parent, string name, string label, ButtonKind kind,
                                        float x, float y, float width, UnityAction onClick)
        {
            Button button = UiKit.NewButton(parent, name, label, kind, new Vector2(width, 36f));
            UiKit.Place(button, Vector2.up, new Vector2(x, -y), new Vector2(width, 36f));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(onClick);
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
