using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 총공격 요청 목록을 <see cref="CastDirector"/>에 넘겨 끝날 때까지 실행한다.
    /// 동료를 세우고 스킬을 쓰게 하는 일은 감독이 한다.
    /// </summary>
    public class AssaultRunner : MonoBehaviour
    {
        private Coroutine running;
        private bool executing;
        public CastDirector Director { get; set; }

        public bool IsRunning => executing;

        public void Execute(IReadOnlyList<CastRequest> requests)
        {
            if (Director == null || requests == null || requests.Count == 0) return;
            if (IsRunning) return;

            executing = true;
            running = StartCoroutine(Run(requests));
        }

        public void Abort()
        {
            if (Director != null && Director.IsResolving) Director.Abort();
            if (running != null) StopCoroutine(running);
            running = null;
            executing = false;
        }

        private void OnDisable() => Abort();

        private IEnumerator Run(IReadOnlyList<CastRequest> requests)
        {
            yield return Director.Resolve(requests, null);
            running = null;
            executing = false;
        }
    }
}
