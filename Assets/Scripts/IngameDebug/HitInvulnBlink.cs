using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 피격 무적 중인 몸을 깜빡인다. 디버그 창이 켜져 있는 동안만 돈다.
    ///
    /// 색이 아니라 <see cref="Renderer.forceRenderingOff"/>로 끈다 — 색은 사망 페이드와 애니메이션이 쓴다.
    /// <see cref="LayeredCharacterVisual"/>도 원본을 이 값으로 숨겨 두므로, <b>여기서 끈 것만</b> 되돌린다.
    /// </summary>
    internal sealed class HitInvulnBlink
    {
        /// <summary>꺼져 있는 시간이자 켜져 있는 시간(초).</summary>
        internal const float Interval = 0.06f;

        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<Renderer> found = new List<Renderer>();

        /// <summary>남은 시간으로 정한다. 마지막 구간은 켜진 쪽이라 보이는 채로 끝난다.</summary>
        internal static bool ShouldHide(float remaining)
            => remaining > 0f && Mathf.FloorToInt(remaining / Interval) % 2 == 1;

        /// <summary>매 프레임 지난번에 끈 것을 되돌리고 다시 정한다. 그리기 전이라 화면에는 결과만 보인다.</summary>
        internal void Tick(HashSet<Combat> bodies, bool enabled)
        {
            RestoreAll();
            if (!enabled) return;

            foreach (Combat body in bodies)
                if (body != null && !body.IsDead && body.gameObject.activeInHierarchy && ShouldHide(body.HitInvulnRemaining))
                    Hide(body);
        }

        internal void RestoreAll()
        {
            foreach (Renderer renderer in hidden)
                if (renderer != null) renderer.forceRenderingOff = false;
            hidden.Clear();
        }

        private void Hide(Combat body)
        {
            // 그림자는 몸 노드 밖에 있어 남는다.
            BeltScrollView view = body.GetComponentInChildren<BeltScrollView>();
            if (view == null || view.SpriteRoot == null) return;

            view.SpriteRoot.GetComponentsInChildren(found);
            foreach (Renderer renderer in found)
            {
                if (renderer.forceRenderingOff) continue;
                renderer.forceRenderingOff = true;
                hidden.Add(renderer);
            }
        }
    }
}
