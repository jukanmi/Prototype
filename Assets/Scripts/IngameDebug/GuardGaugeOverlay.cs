using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 강인도 게이지. 디버그 창이 켜져 있는 동안 강인도를 가진 적의 발밑, 체력 바 아래에 그린다.
    /// 평소에는 남은 강인도(흰색), 그로기 중에는 회복까지의 진행(보라색)이다.
    /// </summary>
    internal sealed class GuardGaugeOverlay
    {
        // 적 체력 바(EnemyHealthHUD)의 캔버스와 같은 1080 기준 단위. 화면 높이에 맞춰 늘린다.
        private const float ReferenceHeight = 1080f;
        private const float HealthBarHeight = 12f;
        private const float Width = 120f;
        private const float Height = 6f;
        private const float Border = 1f;
        private const float LabelHeight = 20f;
        private const float LabelWidth = 200f;
        private const int LabelSize = 14;

        /// <summary>발밑에서 게이지 윗변까지. 체력 바와 그 밑 숫자 줄을 비켜 간다.</summary>
        private const float TopGap = EnemyHealthHUD.FootGap + HealthBarHeight + EnemyHealthHUD.NumbersHeight + 5f;

        private static readonly Color Back = new Color(0f, 0f, 0f, 0.8f);
        internal static readonly Color GuardColor = Color.white;
        internal static readonly Color GroggyColor = new Color(0.886f, 0.290f, 1f);

        private GUIStyle label;

        internal static bool ShouldDraw(Combat body)
            => body != null && body.gameObject.activeInHierarchy && !body.IsDead && body.HasGuard
               && body.Owner != null && body.Owner.Faction == Faction.Enemy;

        internal static float Ratio(Combat body)
            => Mathf.Clamp01(body.IsGuardBroken ? body.GuardBreakProgress : body.Guard.Ratio);

        internal static Color FillColor(Combat body) => body.IsGuardBroken ? GroggyColor : GuardColor;

        internal static string Label(Combat body)
            => body.IsGuardBroken
                ? $"그로기 {body.GuardBreakRemaining:0.0}초"
                : $"강인도 {body.Guard.CurValue:0.#}/{body.Guard.MaxValue:0.#}";

        internal void Draw(HashSet<Combat> bodies)
        {
            Camera camera = BeltScroll.Cam;
            if (camera == null) return;

            float unit = Screen.height / ReferenceHeight;
            label ??= new GUIStyle(GUI.skin.label)
            {
                font = UiTheme.Font,
                alignment = TextAnchor.UpperCenter,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(),
            };
            label.fontSize = Mathf.Max(1, Mathf.RoundToInt(LabelSize * unit));

            foreach (Combat body in bodies)
                if (ShouldDraw(body)) Draw(body, camera, unit);
        }

        private void Draw(Combat body, Camera camera, float unit)
        {
            Entity owner = body.Owner;
            Vector3 ground = owner.Physics != null ? owner.Physics.GroundPosition : body.transform.position;
            Vector3 screen = camera.WorldToScreenPoint(ground);
            if (screen.z < camera.nearClipPlane) return;

            var bar = new Rect(screen.x - Width * 0.5f * unit, Screen.height - screen.y + TopGap * unit,
                               Width * unit, Height * unit);
            float border = Border * unit;
            Color color = FillColor(body);

            Fill(new Rect(bar.x - border, bar.y - border, bar.width + border * 2f, bar.height + border * 2f), Back);
            Fill(new Rect(bar.x, bar.y, bar.width * Ratio(body), bar.height), color);

            label.normal.textColor = color;
            GUI.Label(new Rect(screen.x - LabelWidth * 0.5f * unit, bar.yMax + border,
                               LabelWidth * unit, LabelHeight * unit), Label(body), label);
        }

        private static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
