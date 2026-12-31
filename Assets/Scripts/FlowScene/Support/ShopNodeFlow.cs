using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 상점 노드 흐름 — 창을 처음 열 때 <see cref="ScrollTrigger.Shop"/>을 한 번만 발동하고
    /// <see cref="ShopWindow"/> 캔버스를 캐시해 닫았다 다시 열어도 같은 물건을 유지한다.
    /// </summary>
    internal sealed class ShopNodeFlow
    {
        private GameObject windowRoot;

        public bool IsOpen { get; private set; }

        public void Open(Transform host, IReadOnlyList<PartyMemberData> roster, ShopData shop)
        {
            if (IsOpen) return;

            List<ScrollData> used = null;
            if (windowRoot != null)
            {
                // 커서는 창에 매단 KeyMenuHost가 켜질 때 다시 잡는다.
                windowRoot.SetActive(true);
            }
            else
            {
                windowRoot = new GameObject("ShopWindow", typeof(RectTransform));
                windowRoot.transform.SetParent(host, false);
                UiKit.BuildCanvas(windowRoot, UiLayer.NodeWindow);

                // 창을 처음 지을 때 한 번만 쓴다 — 여닫을 때마다 쓰이면 안 된다. 창이 골드를 읽기 전이어야 한다.
                used = RunProgression.Current.FireScrolls(ScrollTrigger.Shop);
                new ShopWindow(windowRoot.transform, roster, shop, Close);
            }

            IsOpen = true;
            PlayerInputController.SetSuspended(true);
            PlayLog.ShopOpened();

            // 상점 창은 화면을 덮지 않고 대화창 위에 뜬다. 아래 대화창에는 조작 설명이 남는다.
            Interactable who = Interactable.Current;
            string text = ShopWindow.Controls();
            if (used != null)
                foreach (ScrollData s in used)
                    text = UiText.Kw($"상인에게 던졌다: {s.Label} · 골드 +{s.Sum(ScrollStat.Gold):0}") + $"\n{text}";
            DialogueWindow.Hold(who != null ? who.Label : "상점", text);
        }

        /// <summary>[닫기] · ESC. 창만 닫는다 — 노드는 오른쪽 벽으로 걸어가야 끝난다.</summary>
        public void Close()
        {
            if (!IsOpen) return;

            PlayLog.ShopClosed();
            DialogueWindow.Release();
            if (windowRoot != null) windowRoot.SetActive(false);
            IsOpen = false;
            PlayerInputController.SetSuspended(false);
        }

        public void TickCancel()
        {
            PlayerInputController input = PlayerInputController.Instance;
            if (input != null && input.CancelPressed && !GameplayModal.CancelConsumedThisFrame)
            {
                GameplayModal.ConsumeCancel();
                Close();
            }
        }

        /// <summary>창을 띄운 채 씬이 내려가면 조작이 잠긴 채로 다음 씬에 가지 않게 해제한다.</summary>
        public void ReleaseIfOpen()
        {
            if (IsOpen) PlayerInputController.SetSuspended(false);
        }
    }
}
