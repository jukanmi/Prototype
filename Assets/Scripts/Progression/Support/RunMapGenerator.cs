// 런 지도 생성 — 레시피와 시드로 지도를 굴린다.
// 지도 모양은 RunMap.cs, 규칙과 검사는 RunMapRules.cs, 진행은 RunMapProgress.cs에 있다.

using System;
using System.Collections.Generic;

namespace Prototype
{
    // ══ RunMapGenerator ═══════════════════════════════════════════

    /// <summary>
    /// 레시피와 시드로 지도를 굴린다. <b><see cref="System.Random"/>만 쓰는 순수 함수</b>라
    /// 같은 입력이면 같은 지도가 나온다 — <c>UnityEngine.Random</c>은 전역 상태라 테스트 순서에 따라 결과가 바뀐다.
    ///
    /// 순서는 <b>칸 수 → 간선 → 내용</b>이다. 내용(씬 · 종류)은 부모 칸을 보고 걸러야 해서 간선보다 나중이다.
    /// </summary>
    public static class RunMapGenerator
    {
        /// <summary>
        /// 제약을 못 맞췄을 때 다시 굴리는 횟수. 넘으면 조용히 물리지 않고 실패를 돌려준다.
        /// </summary>
        public const int MaxAttempts = 32;

        /// <summary>
        /// 지도를 굴린다. 레시피가 잘못됐거나 <see cref="MaxAttempts"/>번 안에 제약을 못 맞추면 거짓이고
        /// <paramref name="map"/>은 null, <paramref name="issues"/>에 이유가 든다.
        /// </summary>
        /// <param name="extraEdgeChance">단조 연결 뒤, 노드마다 이웃 노드로 간선을 하나 더 얹을 확률.</param>
        public static bool TryGenerate(IReadOnlyList<FloorRule> floors, float extraEdgeChance, int seed,
                                       out RunMap map, out List<RunMapIssue> issues)
        {
            map = null;

            issues = RunMapRules.RecipeIssues(floors);
            if (issues.Count > 0) return false;

            var rng = new System.Random(seed);

            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                RunMap rolled = Roll(floors, extraEdgeChance, seed, rng);
                if (rolled == null) continue;

                // 거르면서 만들었으니 여기서 걸리면 생성기 버그다. 그래도 내보내지 않는다.
                issues = RunMapRules.Issues(rolled);
                if (issues.Count > 0) return false;

                map = rolled;
                return true;
            }

            issues = new List<RunMapIssue> { new RunMapIssue(-1, -1, RunMapProblem.GenerationFailed) };
            return false;
        }

        /// <summary>한 번 굴린다. 어떤 칸에도 놓을 후보가 없으면 null.</summary>
        private static RunMap Roll(IReadOnlyList<FloorRule> floors, float extraEdgeChance, int seed, System.Random rng)
        {
            int floorCount = floors.Count;

            var counts = new int[floorCount];
            for (int f = 0; f < floorCount; f++)
                counts[f] = rng.Next(floors[f].minNodes, floors[f].maxNodes + 1);

            // edges[f][i] = f층 i열에서 f+1층으로 가는 열 번호들
            var edges = new List<int>[floorCount][];
            for (int f = 0; f < floorCount - 1; f++)
                edges[f] = Connect(counts[f], counts[f + 1], extraEdgeChance, rng);

            var picked = new NodeCandidate[floorCount][];

            for (int f = 0; f < floorCount; f++)
            {
                picked[f] = new NodeCandidate[counts[f]];
                var usedOnFloor = new HashSet<string>();

                for (int c = 0; c < counts[f]; c++)
                {
                    if (!TryPick(floors[f].candidates, ParentsOf(f, c, edges, picked), usedOnFloor, rng,
                                 out NodeCandidate pick))
                        return null;

                    picked[f][c] = pick;
                    usedOnFloor.Add(KeyOf(in pick));
                }
            }

            return Build(floors, seed, counts, edges, picked);
        }

        /// <summary>
        /// 위층 n1칸을 아래층 n2칸에 <b>단조로</b> 잇는다.
        ///
        /// ① i열 → round(i·(n2−1)/(n1−1))열. 위층 순서대로 아래층 번호가 줄지 않으므로 교차가 없다.
        /// ② 아무도 안 들어오는 아래층 칸은 "그 칸보다 왼쪽을 가리키는 마지막 위층 칸"에 잇는다.
        ///    그 위층 칸의 오른쪽 이웃은 이 칸보다 오른쪽을 가리키므로 역시 교차가 없다.
        /// ③ 칸마다 확률로 이웃 열에 하나 더. 이것만 교차를 직접 검사한다.
        /// </summary>
        private static List<int>[] Connect(int n1, int n2, float extraEdgeChance, System.Random rng)
        {
            var targets = new List<int>[n1];
            var baseTarget = new int[n1];
            var reached = new bool[n2];

            for (int i = 0; i < n1; i++)
            {
                baseTarget[i] = n1 == 1
                    ? (n2 - 1) / 2
                    : (int)Math.Round(i * (n2 - 1) / (double)(n1 - 1), MidpointRounding.AwayFromZero);

                targets[i] = new List<int> { baseTarget[i] };
                reached[baseTarget[i]] = true;
            }

            for (int j = 0; j < n2; j++)
            {
                if (reached[j]) continue;

                int from = 0;
                for (int i = 0; i < n1; i++)
                    if (baseTarget[i] < j) from = i;

                targets[from].Add(j);
            }

            for (int i = 0; i < n1; i++)
            {
                // 난수 소비 횟수를 칸마다 같게 둔다 — 조건에 따라 건너뛰면 뒤 칸의 결과가 밀린다.
                bool extra = rng.NextDouble() < extraEdgeChance;
                bool right = rng.Next(2) == 1;
                if (!extra) continue;

                int t = right ? Max(targets[i]) + 1 : Min(targets[i]) - 1;
                if (t < 0 || t >= n2) continue;

                if (!CrossesAny(targets, i, t)) targets[i].Add(t);
            }

            foreach (List<int> list in targets) list.Sort();
            return targets;
        }

        private static bool CrossesAny(List<int>[] targets, int from, int to)
        {
            for (int k = 0; k < targets.Length; k++)
            {
                if (k == from) continue;

                foreach (int d in targets[k])
                    if (RunMapRules.Crosses(from, to, k, d)) return true;
            }

            return false;
        }

        /// <summary>f층 c열로 들어오는 위층 칸들의 (종류, 씬). 0층이면 빈 목록.</summary>
        private static List<NodeCandidate> ParentsOf(int f, int c, List<int>[][] edges, NodeCandidate[][] picked)
        {
            var parents = new List<NodeCandidate>();
            if (f == 0) return parents;

            for (int i = 0; i < edges[f - 1].Length; i++)
                if (edges[f - 1][i].Contains(c)) parents.Add(picked[f - 1][i]);

            return parents;
        }

        /// <summary>
        /// 부모 전부를 따라올 수 있는 후보 중 비중대로 하나.
        /// 같은 층에 이미 나온 씬은 <b>될 수 있으면</b> 피한다 — 피할 후보가 없으면 겹쳐도 된다.
        /// 이건 취향이지 불변식이 아니라서, 막히면 물러서도 지도가 틀리지 않는다.
        /// </summary>
        private static bool TryPick(NodeCandidate[] candidates, List<NodeCandidate> parents,
                                    HashSet<string> usedOnFloor, System.Random rng, out NodeCandidate pick)
        {
            pick = default;

            var allowed = new List<NodeCandidate>();
            foreach (NodeCandidate c in candidates)
            {
                if (c.weight <= 0) continue;

                bool ok = true;
                foreach (NodeCandidate p in parents)
                    if (!RunMapRules.CanFollow(p.kind, p.Scene, c.kind, c.Scene)) { ok = false; break; }

                if (ok) allowed.Add(c);
            }

            if (allowed.Count == 0) return false;

            var fresh = allowed.FindAll(c => !usedOnFloor.Contains(KeyOf(in c)));
            List<NodeCandidate> bag = fresh.Count > 0 ? fresh : allowed;

            int total = 0;
            foreach (NodeCandidate c in bag) total += c.weight;

            int roll = rng.Next(total);
            foreach (NodeCandidate c in bag)
            {
                roll -= c.weight;
                if (roll < 0) { pick = c; return true; }
            }

            pick = bag[bag.Count - 1];
            return true;
        }

        /// <summary>같은 층 겹침을 볼 때의 이름. 씬 없는 칸은 종류로 센다.</summary>
        private static string KeyOf(in NodeCandidate c) => c.HasScene ? c.Scene : "kind:" + c.kind;

        /// <summary>
        /// 이 칸의 방 크기 비율. 보정 안 받는 칸이거나 층에 범위가 없으면 100.
        ///
        /// <b>지도 모양을 굴린 <c>rng</c>를 쓰지 않는다</b>. 거기서 뽑으면 뒤의 난수가 전부 밀려
        /// ① 이 기능을 넣는 순간 로그에 남긴 시드가 다른 지도가 되고, ② 레시피에서 방 범위만 고쳐도 갈림길 모양이 흔들린다.
        /// 칸마다 (시드, 칸 Id)로 만든 전용 난수에서 한 번 뽑는다 — 시도(<see cref="MaxAttempts"/>)가 몇 번 돌았는지와도 무관하다.
        /// </summary>
        public static int RollRoomPercent(in FloorRule floor, MapNodeKind kind, int seed, int nodeId)
        {
            if (!RunMapRules.GetsRoomModifier(kind) || !floor.HasRoomRange) return RoomRules.FullPercent;

            int lo = floor.roomPercentMin / RoomRules.Step;
            int hi = floor.roomPercentMax / RoomRules.Step;

            var rng = new System.Random(RoomSeed(seed, nodeId));
            return rng.Next(lo, hi + 1) * RoomRules.Step;
        }

        /// <summary>
        /// 칸 전용 난수의 시드. 섞기 함수(murmur 끝단)를 한 번 거친다 —
        /// <see cref="System.Random"/>은 이웃한 시드의 첫 값이 서로 닮아서, 시드와 Id를 그냥 더하면 칸마다 비율이 줄지어 나온다.
        /// </summary>
        public static int RoomSeed(int seed, int nodeId)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u ^ (uint)nodeId * 0x85EBCA77u;
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (int)(h & 0x7FFFFFFF);
            }
        }

        private static RunMap Build(IReadOnlyList<FloorRule> rules, int seed, int[] counts, List<int>[][] edges, NodeCandidate[][] picked)
        {
            var offset = new int[counts.Length];
            for (int f = 1; f < counts.Length; f++) offset[f] = offset[f - 1] + counts[f - 1];

            var floors = new MapNode[counts.Length][];

            for (int f = 0; f < counts.Length; f++)
            {
                floors[f] = new MapNode[counts[f]];

                for (int c = 0; c < counts[f]; c++)
                {
                    var next = new List<int>();
                    if (f < counts.Length - 1)
                        foreach (int t in edges[f][c]) next.Add(offset[f + 1] + t);

                    NodeCandidate p = picked[f][c];
                    int id = offset[f] + c;
                    int room = RollRoomPercent(rules[f], p.kind, seed, id);

                    floors[f][c] = new MapNode(id, f, c, p.kind, p.Scene, next, room, rules[f].maxWaves);
                }
            }

            return new RunMap(seed, floors);
        }

        private static int Max(List<int> list)
        {
            int m = list[0];
            foreach (int v in list) if (v > m) m = v;
            return m;
        }

        private static int Min(List<int> list)
        {
            int m = list[0];
            foreach (int v in list) if (v < m) m = v;
            return m;
        }
    }
}
