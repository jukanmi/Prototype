// 런 지도 진행 — 지도 위 어디까지 왔는가.
// 지도 모양은 RunMap.cs, 규칙과 검사는 RunMapRules.cs, 생성은 RunMapGenerator.cs에 있다.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    // ══ RunMapProgress ═══════════════════════════════════════════

    /// <summary>
    /// 지도 위 어디까지 왔는가. <b>값 두 개뿐이다</b> — 마지막으로 끝낸 칸과 들어갔지만 아직 안 끝낸 칸.
    ///
    /// "지도 고르는 중 / 전투 중" 같은 상태 enum을 두지 않는다. 그건 지금 어느 씬이 떠 있는가와 같은 정보라,
    /// 따로 들면 씬 전환이 거절됐을 때 둘이 어긋난다.
    ///
    /// 패배 후 재시작은 <see cref="Pending"/>을 다시 열면 된다 — 끝내지 않았으니 되돌릴 것이 없다.
    /// </summary>
    public sealed class RunMapProgress
    {
        public const int None = -1;

        private readonly List<int> visited = new List<int>();

        public RunMap Map { get; }

        /// <summary>마지막으로 끝낸 칸. 시작 전이면 <see cref="None"/>.</summary>
        public int Current { get; private set; } = None;

        /// <summary>골라서 들어갔지만 아직 안 끝낸 칸. 없으면 <see cref="None"/>.</summary>
        public int Pending { get; private set; } = None;

        /// <summary>끝낸 칸들, 지나온 순서.</summary>
        public IReadOnlyList<int> Visited => visited;

        public RunMapProgress(RunMap map)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
        }

        public bool HasPending => Pending != None;

        public MapNode CurrentNode => Map.Get(Current);
        public MapNode PendingNode => Map.Get(Pending);

        /// <summary>보스 층을 끝냈는가.</summary>
        public bool IsFinished => CurrentNode != null && CurrentNode.Floor >= Map.LastFloor;

        /// <summary>
        /// 사람에게 보여 줄 층 번호, 1부터. 들어가 있으면 그 칸의 층, 아니면 다음에 고를 층이다.
        /// 다 끝났으면 마지막 층 번호에 머문다.
        /// </summary>
        public int FloorNumber
        {
            get
            {
                int floor = PendingNode != null ? PendingNode.Floor
                          : CurrentNode != null ? CurrentNode.Floor + 1
                          : 0;

                return Mathf.Clamp(floor, 0, Math.Max(0, Map.LastFloor)) + 1;
            }
        }

        /// <summary>
        /// 다음에 고를 수 있는 칸들. 들어가 있는 동안에도 같은 목록을 준다 — 지도 화면이 그리는 용도다.
        /// 고를 수 있는지는 <see cref="CanSelect"/>가 따로 본다.
        /// </summary>
        public List<MapNode> Choices()
        {
            var choices = new List<MapNode>();
            if (IsFinished) return choices;

            if (CurrentNode == null)
            {
                choices.AddRange(Map.NodesOn(0));
                return choices;
            }

            foreach (int id in CurrentNode.Next)
            {
                MapNode n = Map.Get(id);
                if (n != null) choices.Add(n);
            }

            return choices;
        }

        public bool HasVisited(int id) => visited.Contains(id);

        /// <summary>들어가 있는 칸이 없고, 그 칸이 지금 선택지에 있는가.</summary>
        public bool CanSelect(int id)
        {
            if (HasPending) return false;

            foreach (MapNode n in Choices())
                if (n.Id == id) return true;

            return false;
        }

        /// <summary>
        /// 칸에 들어간다. 선택지에 없거나 이미 들어가 있으면 거절하고 아무것도 안 바꾼다.
        /// <b>씬 전환이 접수된 뒤에 부른다</b> — 먼저 부르고 전환이 거절되면 들어가지도 못한 칸에 묶인다.
        /// </summary>
        public bool TrySelect(int id)
        {
            if (!CanSelect(id)) return false;

            Pending = id;
            return true;
        }

        /// <summary>들어가 있던 칸을 끝낸다. 들어가 있지 않으면 거짓.</summary>
        public bool CompletePending()
        {
            if (!HasPending) return false;

            Current = Pending;
            Pending = None;
            visited.Add(Current);
            return true;
        }
    }
}
