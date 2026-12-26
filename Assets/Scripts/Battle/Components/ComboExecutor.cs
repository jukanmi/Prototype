using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 총공격 큐를 <see cref="CastDirector"/>에 넘기고 시작 · 카드 소비 · 끝을 알린다.
    /// 동료를 세우고 스킬을 쓰게 하는 일은 감독이 한다.
    /// </summary>
    public class ComboExecutor : MonoBehaviour
    {
        private Coroutine running;
        private bool executing;
        public CastDirector Director { get; set; }

        public bool IsRunning => executing;

        public event Action OnExecuteStarted;
        public event Action OnExecuteFinished;
        /// <summary>실행이 끝난 카드. Discard로 옮기는 쪽이 구독한다.</summary>
        public event Action<ComboCard> OnSlotConsumed;

        public void Execute(Queue<ComboSlot> queue)
        {
            if (Director == null || queue == null || queue.Count == 0) return;
            if (IsRunning) return;

            executing = true;
            running = StartCoroutine(Run(queue));
        }

        public void Abort()
        {
            if (Director != null && Director.IsResolving) Director.Abort();
            if (running != null) StopCoroutine(running);
            running = null;
            executing = false;
        }

        private void OnDisable() => Abort();

        private IEnumerator Run(Queue<ComboSlot> queue)
        {
            OnExecuteStarted?.Invoke();
            var cards = new List<ComboCard>();
            var requests = new List<CastRequest>();
            while (queue.Count > 0)
            {
                ComboSlot slot = queue.Dequeue();
                cards.Add(slot.card);
                requests.Add(new CastRequest(slot.caster, slot.Data, slot.target,
                    slot.damageScale > 0f ? slot.damageScale : 1f, true, slot.targetEntity));
            }
            yield return Director.Resolve(requests, i => OnSlotConsumed?.Invoke(cards[i]));
            running = null;
            executing = false;
            OnExecuteFinished?.Invoke();
        }
    }
}
