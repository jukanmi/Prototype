// 런 지도 모양과 레시피 재료 — 노드 종류 · 후보 · 층 규칙 · 노드 · 지도.
// 규칙과 검사는 RunMapRules.cs, 생성은 RunMapGenerator.cs, 진행은 RunMapProgress.cs,
// 레시피 애셋은 RunMapRecipe.cs(ScriptableObject)에 있다.
//
// 지도는 [시작]을 누를 때 한 번 굴리고 그 뒤로는 안 바뀐다.

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Prototype
{
    // ══ MapNodeKind ═══════════════════════════════════════════

    /// <summary>
    /// 칸의 <b>의미</b>. 아이콘과 보정값을 정한다.
    /// 씬을 여는지는 이 값이 아니라 <see cref="MapNode.Scene"/>이 비었는지로 갈린다.
    /// </summary>
    public enum MapNodeKind
    {
        Battle = 0,
        Elite = 1,
        Rest = 2,
        Shop = 3,
        Event = 4,

        /// <summary>마지막 층의 한 칸. 이걸 깨면 런이 끝난다.</summary>
        Boss = 5,
    }

    // ══ NodeCandidate · FloorRule ═══════════════════════════════════════════

    /// <summary>레시피 한 층에서 뽑힐 수 있는 칸 하나.</summary>
    [Serializable]
    public struct NodeCandidate
    {
        [Tooltip("열 씬 이름(파일명). 휴식 노드만 비워 둘 수 있다 — 비우면 씬 전환 없이 지도에서 바로 회복한다.")]
        public string scene;

        public MapNodeKind kind;

        [Tooltip("같은 층 후보끼리의 뽑힐 비중. 0이면 안 뽑힌다 — 검사가 경고한다.")]
        [Min(0)] public int weight;

        /// <summary>앞뒤 공백을 뺀 씬 이름. 비었으면 빈 문자열.</summary>
        public string Scene => scene != null ? scene.Trim() : "";

        public bool HasScene => Scene.Length > 0;

        public static NodeCandidate Of(string scene, MapNodeKind kind, int weight = 1)
            => new NodeCandidate { scene = scene, kind = kind, weight = weight };
    }

    /// <summary>
    /// 레시피의 층 하나. <b>층 수는 이 줄의 개수다</b> — 정수 칸을 따로 두지 않는다.
    /// 개수를 두 군데에 적으면 둘이 어긋난다.
    /// </summary>
    [Serializable]
    public struct FloorRule
    {
        [Tooltip("이 층에 놓을 노드 수의 하한.")]
        [Min(1)] public int minNodes;

        [Tooltip("이 층에 놓을 노드 수의 상한. 굴릴 때 하한~상한에서 고른다.")]
        [Min(1)] public int maxNodes;

        public NodeCandidate[] candidates;

        [Tooltip("이 층 전투 · 정예 노드의 방 크기 하한(%). 80~125, 5 단위.\n\n" +
                 "하한 · 상한 둘 다 0이면 100% 고정이다. 보스 · 비전투 노드는 이 값과 무관하게 항상 100%다.\n\n" +
                 "방 크기 보정을 받는 씬(StageRoom 이 있는 웨이브 방)만 후보에 있어야 한다 — 아레나 씬이 섞인 층은 0으로 둔다.")]
        [Range(0, RoomRules.MaxPercent)] public int roomPercentMin;

        [Tooltip("방 크기 상한(%). 굴릴 때 하한~상한에서 5 단위로 고른다.")]
        [Range(0, RoomRules.MaxPercent)] public int roomPercentMax;

        [Tooltip("이 층 전투 · 정예 노드가 도는 웨이브 수의 상한. 씬에 저작한 목록의 앞에서부터 이만큼만 돈다. 0이면 전부.\n\n" +
                 "같은 씬이 여러 층에 나오므로 층마다 다르게 줄일 때 쓴다.")]
        [Min(0)] public int maxWaves;

        public int CandidateCount => candidates != null ? candidates.Length : 0;

        /// <summary>방 크기 범위를 저작했는가. 둘 다 0이면 100% 고정이다(기존 레시피 애셋은 필드가 없어 0으로 읽힌다).</summary>
        public bool HasRoomRange => roomPercentMin != 0 || roomPercentMax != 0;

        public static FloorRule Of(int minNodes, int maxNodes, params NodeCandidate[] candidates)
            => new FloorRule { minNodes = minNodes, maxNodes = maxNodes, candidates = candidates };
    }

    // ══ MapNode ═══════════════════════════════════════════

    /// <summary>
    /// 지도의 칸 하나. 만들어진 뒤로 안 바뀐다.
    ///
    /// <b>씬 이름을 키로 쓰지 않는다</b> — 같은 씬이 여러 칸에 나온다(Stage_03 일반 · Stage_03 정예).
    /// </summary>
    public sealed class MapNode
    {
        /// <summary>지도 안에서 유일. 0층 왼쪽부터 층 순 · 열 순으로 매긴다.</summary>
        public int Id { get; }

        /// <summary>0부터 센다.</summary>
        public int Floor { get; }

        /// <summary>층 안에서 왼→오 순서. 간선 교차 판정이 이 값을 본다.</summary>
        public int Column { get; }

        public MapNodeKind Kind { get; }

        /// <summary>열 씬 이름. 비었으면 지도에서 바로 처리하는 칸이다.</summary>
        public string Scene { get; }

        /// <summary>다음 층에서 갈 수 있는 칸 Id. 열 순으로 정렬돼 있다.</summary>
        public IReadOnlyList<int> Next { get; }

        /// <summary>
        /// 이 칸의 방 크기 비율(%). 지도를 굴릴 때 정해져 <b>재시작해도 같다</b>.
        /// 보스 · 비전투 칸은 100이다. 0 이하로 넘기면 100으로 읽는다.
        /// </summary>
        public int RoomPercent { get; }

        /// <summary>이 칸이 도는 웨이브 수의 상한. 층 규칙(<see cref="FloorRule.maxWaves"/>)에서 온다. 0이면 전부.</summary>
        public int MaxWaves { get; }

        public bool HasScene => Scene.Length > 0;

        /// <param name="roomPercent">
        /// 기본값이 100인 이유 — 이 생성자를 부르는 실제 경로는 <see cref="RunMapGenerator"/> 하나이고 거기서는 항상 넘긴다.
        /// 나머지는 손으로 모양을 짜는 테스트라, 방 크기와 무관한 검사마다 100을 적게 하면 읽기만 나빠진다.
        /// 넘겼는지는 생성기 테스트가 본다.
        /// </param>
        public MapNode(int id, int floor, int column, MapNodeKind kind, string scene, IReadOnlyList<int> next,
                       int roomPercent = RoomRules.FullPercent, int maxWaves = 0)
        {
            Id = id;
            Floor = floor;
            Column = column;
            Kind = kind;
            Scene = scene != null ? scene.Trim() : "";
            Next = next != null ? new List<int>(next).ToArray() : new int[0];
            RoomPercent = RoomRules.Normalize(roomPercent);
            MaxWaves = Mathf.Max(0, maxWaves);
        }

        public override string ToString() => HasScene ? $"#{Id} {Kind} {Scene}" : $"#{Id} {Kind}";
    }

    // ══ RunMap ═══════════════════════════════════════════

    /// <summary>
    /// 한 런의 지도. 순수 C# 객체라 <c>GameManager</c>가 씬을 넘어 들고 간다.
    /// 검사는 <see cref="RunMapRules.Issues(RunMap)"/>, 생성은 <see cref="RunMapGenerator"/>.
    /// </summary>
    public sealed class RunMap
    {
        private readonly MapNode[][] floors;
        private readonly Dictionary<int, MapNode> byId = new Dictionary<int, MapNode>();

        /// <summary>이 지도를 굴린 시드. 로그에 찍어 두면 같은 지도를 다시 만든다.</summary>
        public int Seed { get; }

        public RunMap(int seed, IReadOnlyList<MapNode[]> floors)
        {
            Seed = seed;

            int count = floors != null ? floors.Count : 0;
            this.floors = new MapNode[count][];

            for (int f = 0; f < count; f++)
            {
                this.floors[f] = floors[f] != null ? (MapNode[])floors[f].Clone() : new MapNode[0];

                foreach (MapNode n in this.floors[f])
                    if (n != null) byId[n.Id] = n;
            }
        }

        public int FloorCount => floors.Length;

        /// <summary>보스 층. 층이 없으면 -1.</summary>
        public int LastFloor => floors.Length - 1;

        /// <summary>그 층의 칸들, 열 순. 범위 밖이면 빈 목록.</summary>
        public IReadOnlyList<MapNode> NodesOn(int floor)
            => floor >= 0 && floor < floors.Length ? floors[floor] : (IReadOnlyList<MapNode>)new MapNode[0];

        public IEnumerable<MapNode> Nodes
        {
            get
            {
                foreach (MapNode[] floor in floors)
                    foreach (MapNode n in floor)
                        if (n != null) yield return n;
            }
        }

        /// <summary>Id로 칸을 찾는다. 없으면 null.</summary>
        public MapNode Get(int id) => byId.TryGetValue(id, out MapNode n) ? n : null;

        /// <summary>
        /// 지도 모양을 한 줄로. 로그 · 테스트가 "같은 지도인가"를 비교할 때 쓴다.
        /// <c>0[Battle:Stage_01>1,2] / 1[...]</c> 꼴이다.
        /// </summary>
        public string Describe()
        {
            var sb = new StringBuilder();

            for (int f = 0; f < floors.Length; f++)
            {
                if (f > 0) sb.Append(" / ");
                sb.Append(f).Append('[');

                for (int c = 0; c < floors[f].Length; c++)
                {
                    MapNode n = floors[f][c];
                    if (c > 0) sb.Append(' ');
                    if (n == null) { sb.Append("null"); continue; }

                    sb.Append(n.Kind).Append(':').Append(n.HasScene ? n.Scene : "-");
                    if (n.Next.Count > 0) sb.Append('>').Append(string.Join(",", n.Next));
                }

                sb.Append(']');
            }

            return sb.ToString();
        }

        /// <summary>
        /// 방 크기가 100이 아닌 칸만 한 줄로. <c>방: #3 90% · #4 105%</c> 꼴이고, 전부 100이면 빈 문자열.
        ///
        /// <see cref="Describe"/>에 섞지 않는다 — 그쪽은 "모양이 같은가"를 비교하는 문자열이라,
        /// 방 범위만 바꾼 레시피가 다른 지도로 보이면 안 된다.
        /// </summary>
        public string DescribeRooms()
        {
            var parts = new List<string>();

            foreach (MapNode n in Nodes)
                if (n.RoomPercent != RoomRules.FullPercent)
                    parts.Add($"#{n.Id} {n.RoomPercent}%");

            return parts.Count > 0 ? "방: " + string.Join(" · ", parts) : "";
        }
    }
}
