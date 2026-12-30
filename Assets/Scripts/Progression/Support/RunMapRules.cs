// 런 지도 규칙과 검사 — 레시피 · 굴린 지도의 불변식 전부.
// 지도 모양은 RunMap.cs, 생성은 RunMapGenerator.cs, 진행은 RunMapProgress.cs에 있다.

using System;
using System.Collections.Generic;

namespace Prototype
{
    // ══ RunMapIssue ═══════════════════════════════════════════

    /// <summary>레시피 · 지도에서 잡히는 문제. 앞의 여섯은 레시피, 뒤는 굴린 지도다.</summary>
    public enum RunMapProblem
    {
        /// <summary>층이 하나도 없다. 런을 시작할 수 없다.</summary>
        NoFloors,

        /// <summary>후보가 없는 층. 칸을 놓을 수 없다.</summary>
        EmptyFloor,

        /// <summary>칸 수 하한이 1보다 작거나 상한이 하한보다 작다.</summary>
        BadNodeRange,

        /// <summary>비중이 0 이하인 후보. 영영 안 뽑힌다.</summary>
        ZeroWeight,

        /// <summary>씬이 비었는데 휴식 칸이 아니다. 지도에서 처리할 방법이 없어 들어가면 멈춘다.</summary>
        MissingScene,

        /// <summary>마지막 층이 아닌 곳에 보스가 있다. 그걸 깨도 런이 안 끝나 보스가 둘인 런이 된다.</summary>
        BossBeforeLastFloor,

        /// <summary>마지막 층이 보스 한 칸이 아니다. 끝이 둘이면 "전체 클리어"를 판정할 칸이 없다.</summary>
        LastFloorNotSingleBoss,

        /// <summary>마지막 층이 아닌데 나가는 간선이 없다. 들어가면 런이 멈춘다.</summary>
        NoOutgoing,

        /// <summary>0층이 아닌데 들어오는 간선이 없다. 영영 못 가는 칸이 그려진다.</summary>
        NoIncoming,

        /// <summary>간선이 다음 층이 아닌 곳이나 없는 칸을 가리킨다.</summary>
        BrokenEdge,

        /// <summary>간선 둘이 교차한다. 선이 엉켜 어느 칸으로 가는지 안 읽힌다.</summary>
        CrossingEdges,

        /// <summary>같은 씬이 연달아 이어진다. 갈림길이 선택처럼 안 느껴진다.</summary>
        SameSceneInARow,

        /// <summary>휴식 · 상점 · 이벤트가 같은 종류로 연달아 이어진다. 휴식 두 번이 선택지를 대신한다.</summary>
        SameNodeKindInARow,

        /// <summary>정해진 횟수만큼 굴려도 제약을 맞추는 지도가 안 나왔다. 레시피 후보가 너무 좁다.</summary>
        GenerationFailed,

        /// <summary>
        /// 레시피 층의 방 크기 범위가 잘못됐다 — 규칙 범위 밖, 5 단위가 아님, 하한 &gt; 상한, 한쪽만 0.
        /// 조용히 물리면 저작자는 자기가 적은 범위로 도는 줄 안다.
        /// </summary>
        BadRoomRange,

        /// <summary>굴린 지도의 칸 방 크기가 규칙에 안 맞는다 — 보스 · 비전투 칸이 100이 아니거나 전투 칸이 범위 밖. 생성기 버그다.</summary>
        BadRoomPercent,
    }

    /// <summary>잡힌 문제 하나. 레시피면 (층, 후보 번호), 지도면 (층, 칸 Id).</summary>
    public struct RunMapIssue
    {
        public int floor;
        public int index;
        public RunMapProblem problem;

        public RunMapIssue(int floor, int index, RunMapProblem problem)
        {
            this.floor = floor;
            this.index = index;
            this.problem = problem;
        }

        public string Describe()
        {
            switch (problem)
            {
                case RunMapProblem.NoFloors:               return "층이 하나도 없다.";
                case RunMapProblem.EmptyFloor:             return $"{floor}층: 후보가 없다.";
                case RunMapProblem.BadNodeRange:           return $"{floor}층: 노드 수 범위가 잘못됐다(하한 ≥ 1, 상한 ≥ 하한).";
                case RunMapProblem.ZeroWeight:             return $"{floor}층 {index}번 후보: 비중이 0 이하라 안 뽑힌다.";
                case RunMapProblem.MissingScene:           return $"{floor}층 {index}번: 씬이 비었는데 휴식 노드가 아니다.";
                case RunMapProblem.BossBeforeLastFloor:    return $"{floor}층 {index}번: 마지막 층이 아닌데 보스다.";
                case RunMapProblem.LastFloorNotSingleBoss: return $"{floor}층(마지막): 보스 노드 하나여야 한다.";
                case RunMapProblem.NoOutgoing:             return $"노드 #{index}({floor}층): 나가는 길이 없다.";
                case RunMapProblem.NoIncoming:             return $"노드 #{index}({floor}층): 들어오는 길이 없다.";
                case RunMapProblem.BrokenEdge:             return $"노드 #{index}({floor}층): 다음 층이 아닌 노드로 이어진다.";
                case RunMapProblem.CrossingEdges:          return $"노드 #{index}({floor}층): 간선이 다른 간선과 교차한다.";
                case RunMapProblem.SameSceneInARow:        return $"노드 #{index}({floor}층): 다음 노드와 씬이 같다.";
                case RunMapProblem.SameNodeKindInARow:     return $"노드 #{index}({floor}층): 다음 노드와 같은 비전투 노드다.";
                case RunMapProblem.GenerationFailed:       return "지도를 굴리지 못했다 — 레시피 후보가 제약에 비해 너무 좁다.";
                case RunMapProblem.BadRoomRange:           return $"{floor}층: 방 크기 범위가 잘못됐다({RoomRules.MinPercent}~{RoomRules.MaxPercent}, " +
                                                                  $"{RoomRules.Step} 단위, 하한 ≤ 상한. 둘 다 0이면 100% 고정).";
                case RunMapProblem.BadRoomPercent:         return $"노드 #{index}({floor}층): 방 크기가 규칙에 안 맞는다.";
                default:                                   return problem.ToString();
            }
        }
    }

    // ══ RunMapRules ═══════════════════════════════════════════

    /// <summary>
    /// 레시피와 지도의 <b>불변식 전부</b>. 생성기는 이 규칙으로 후보를 거르고,
    /// 다 만든 지도를 이 검사로 한 번 더 본다 — 거르는 쪽과 보는 쪽이 같은 함수라 어긋날 수 없다.
    /// </summary>
    public static class RunMapRules
    {
        /// <summary>
        /// 칸이 거는 보정. 보정을 받는 칸(<see cref="GetsRoomModifier"/>)이면 그 칸의 방 크기와 웨이브 상한.
        /// 칸이 없으면(씬 단독 실행 · 런 밖) <see cref="EncounterModifier.None"/>.
        ///
        /// <b>칸 종류만 받는 서명은 지웠다.</b> 남겨 두면 그걸 부르는 자리가 방 크기를 빠뜨린 채 조용히 100%로 돈다.
        /// 보스 칸에 방 크기가 박혀 있어도(손으로 만든 지도) 여기서 한 번 더 막는다 — 보스 패턴은 방 크기를 전제로 저작한다.
        /// (Stage 층의 EncounterModifierRules에 있다가, MapNode를 읽으므로 Run 층으로 옮겼다.)
        /// </summary>
        public static EncounterModifier EncounterOf(MapNode node)
        {
            if (node == null) return EncounterModifier.None;

            // 정예 칸도 강화 보정을 걸지 않는다. 정예 칸은 전용 씬(S01_N05E 등)이 강화 개체를 직접 저작한다 —
            // 보정까지 걸면 저작한 정예 위에 자동 강화가 겹친다.
            if (!GetsRoomModifier(node.Kind)) return EncounterModifier.None;

            return new EncounterModifier(0, node.RoomPercent, node.MaxWaves);
        }

        /// <summary>싸우는 칸인가. 보정값 · 연속 금지가 이 갈래로 나뉜다.</summary>
        public static bool IsBattle(MapNodeKind kind)
            => kind == MapNodeKind.Battle || kind == MapNodeKind.Elite || kind == MapNodeKind.Boss;

        /// <summary>씬 없이 지도에서 처리할 수 있는 종류인가. 지금은 휴식뿐이다.</summary>
        public static bool CanSkipScene(MapNodeKind kind) => kind == MapNodeKind.Rest;

        /// <summary>
        /// 방 크기 보정을 받는 종류인가. 전투 · 정예뿐이다.
        /// <b>보스는 안 받는다</b> — 보스 패턴은 방 크기를 전제로 저작한다. 정예 강화를 보스에 안 거는 것(<see cref="EncounterModifierRules.IsElite"/>)과 같은 이유다.
        /// </summary>
        public static bool GetsRoomModifier(MapNodeKind kind) => kind == MapNodeKind.Battle || kind == MapNodeKind.Elite;

        /// <summary>레시피 층의 방 크기 범위가 저작 가능한가. 둘 다 0(고정 100%)이거나, 둘 다 쓸 수 있는 비율이고 하한 ≤ 상한.</summary>
        public static bool IsValidRoomRange(int min, int max)
        {
            if (min == 0 && max == 0) return true;
            if (min == 0 || max == 0) return false;

            return RoomRules.IsValidPercent(min) && RoomRules.IsValidPercent(max) && min <= max;
        }

        /// <summary>굴린 칸의 방 크기가 규칙에 맞는가. 보정 안 받는 칸은 100, 받는 칸은 쓸 수 있는 비율.</summary>
        public static bool IsValidRoomPercent(MapNodeKind kind, int percent)
            => GetsRoomModifier(kind)
                ? percent != 0 && RoomRules.IsValidPercent(percent)
                : percent == RoomRules.FullPercent;

        /// <summary>
        /// (a→b)와 (c→d)가 교차하는가. 넷 다 열 번호다. 같은 칸에서 나가거나 같은 칸으로 모이는 것은 교차가 아니다.
        /// </summary>
        public static bool Crosses(int a, int b, int c, int d) => (a < c && b > d) || (a > c && b < d);

        /// <summary>
        /// 이 칸 뒤에 저 칸이 올 수 있는가.
        /// 같은 씬이 연달아 오면 안 되고(빈 씬끼리는 같은 씬이 아니다), 비전투 칸은 같은 종류가 연달아 오면 안 된다.
        /// </summary>
        public static bool CanFollow(MapNodeKind fromKind, string fromScene, MapNodeKind toKind, string toScene)
        {
            string a = fromScene != null ? fromScene.Trim() : "";
            string b = toScene != null ? toScene.Trim() : "";

            if (a.Length > 0 && string.Equals(a, b, StringComparison.Ordinal)) return false;
            if (!IsBattle(fromKind) && fromKind == toKind) return false;

            return true;
        }

        // ── 레시피 ──────────────────────────────────────

        public static List<RunMapIssue> RecipeIssues(IReadOnlyList<FloorRule> floors)
        {
            var issues = new List<RunMapIssue>();

            if (floors == null || floors.Count == 0)
            {
                issues.Add(new RunMapIssue(-1, -1, RunMapProblem.NoFloors));
                return issues;
            }

            int last = floors.Count - 1;

            for (int f = 0; f < floors.Count; f++)
            {
                FloorRule floor = floors[f];

                if (floor.CandidateCount == 0)
                    issues.Add(new RunMapIssue(f, -1, RunMapProblem.EmptyFloor));

                if (floor.minNodes < 1 || floor.maxNodes < floor.minNodes)
                    issues.Add(new RunMapIssue(f, -1, RunMapProblem.BadNodeRange));

                if (!IsValidRoomRange(floor.roomPercentMin, floor.roomPercentMax))
                    issues.Add(new RunMapIssue(f, -1, RunMapProblem.BadRoomRange));

                bool lastIsBossOnly = f != last || (floor.minNodes == 1 && floor.maxNodes == 1 && floor.CandidateCount > 0);

                for (int i = 0; i < floor.CandidateCount; i++)
                {
                    NodeCandidate c = floor.candidates[i];

                    if (c.weight <= 0)
                        issues.Add(new RunMapIssue(f, i, RunMapProblem.ZeroWeight));

                    if (!c.HasScene && !CanSkipScene(c.kind))
                        issues.Add(new RunMapIssue(f, i, RunMapProblem.MissingScene));

                    if (f != last && c.kind == MapNodeKind.Boss)
                        issues.Add(new RunMapIssue(f, i, RunMapProblem.BossBeforeLastFloor));

                    if (f == last && c.kind != MapNodeKind.Boss)
                        lastIsBossOnly = false;
                }

                if (f == last && !lastIsBossOnly)
                    issues.Add(new RunMapIssue(f, -1, RunMapProblem.LastFloorNotSingleBoss));
            }

            return issues;
        }

        // ── 지도 ────────────────────────────────────────

        /// <summary>
        /// 굴린 지도가 불변식을 지키는가. 깨지면 무엇이 문제인지는 <see cref="RunMapProblem"/>에 있다.
        /// <b>순서가 곧 읽는 순서다</b> — 층 모양(보스 층) → 칸마다 길 · 이웃 → 교차.
        /// </summary>
        public static List<RunMapIssue> Issues(RunMap map)
        {
            var issues = new List<RunMapIssue>();

            if (map == null || map.FloorCount == 0)
            {
                issues.Add(new RunMapIssue(-1, -1, RunMapProblem.NoFloors));
                return issues;
            }

            int last = map.LastFloor;

            IReadOnlyList<MapNode> bossFloor = map.NodesOn(last);
            if (bossFloor.Count != 1 || bossFloor[0] == null || bossFloor[0].Kind != MapNodeKind.Boss)
                issues.Add(new RunMapIssue(last, -1, RunMapProblem.LastFloorNotSingleBoss));

            var incoming = new Dictionary<int, int>();

            for (int f = 0; f < map.FloorCount; f++)
            {
                foreach (MapNode n in map.NodesOn(f))
                {
                    if (n == null) continue;

                    if (!n.HasScene && !CanSkipScene(n.Kind))
                        issues.Add(new RunMapIssue(f, n.Id, RunMapProblem.MissingScene));

                    if (f != last && n.Kind == MapNodeKind.Boss)
                        issues.Add(new RunMapIssue(f, n.Id, RunMapProblem.BossBeforeLastFloor));

                    if (!IsValidRoomPercent(n.Kind, n.RoomPercent))
                        issues.Add(new RunMapIssue(f, n.Id, RunMapProblem.BadRoomPercent));

                    if (f == last) continue;

                    if (n.Next.Count == 0)
                        issues.Add(new RunMapIssue(f, n.Id, RunMapProblem.NoOutgoing));

                    bool broken = false, sameScene = false, sameKind = false;

                    foreach (int id in n.Next)
                    {
                        MapNode to = map.Get(id);
                        if (to == null || to.Floor != f + 1) { broken = true; continue; }

                        incoming[id] = incoming.TryGetValue(id, out int k) ? k + 1 : 1;

                        if (!CanFollow(n.Kind, n.Scene, to.Kind, to.Scene))
                        {
                            if (n.HasScene && n.Scene == to.Scene) sameScene = true;
                            else sameKind = true;
                        }
                    }

                    if (broken)    issues.Add(new RunMapIssue(f, n.Id, RunMapProblem.BrokenEdge));
                    if (sameScene) issues.Add(new RunMapIssue(f, n.Id, RunMapProblem.SameSceneInARow));
                    if (sameKind)  issues.Add(new RunMapIssue(f, n.Id, RunMapProblem.SameNodeKindInARow));
                }
            }

            for (int f = 1; f < map.FloorCount; f++)
                foreach (MapNode n in map.NodesOn(f))
                    if (n != null && !incoming.ContainsKey(n.Id))
                        issues.Add(new RunMapIssue(f, n.Id, RunMapProblem.NoIncoming));

            for (int f = 0; f < last; f++)
                CollectCrossings(map, f, issues);

            return issues;
        }

        /// <summary>한 층에서 나가는 간선끼리 교차를 본다. 교차 한 쌍마다 왼쪽 칸 하나로 적는다.</summary>
        private static void CollectCrossings(RunMap map, int floor, List<RunMapIssue> issues)
        {
            IReadOnlyList<MapNode> nodes = map.NodesOn(floor);

            for (int x = 0; x < nodes.Count; x++)
            {
                MapNode a = nodes[x];
                if (a == null) continue;

                bool crosses = false;

                for (int y = 0; y < nodes.Count && !crosses; y++)
                {
                    MapNode c = nodes[y];
                    if (c == null || c.Column <= a.Column) continue;

                    foreach (int ab in a.Next)
                    {
                        MapNode b = map.Get(ab);
                        if (b == null) continue;

                        foreach (int cd in c.Next)
                        {
                            MapNode d = map.Get(cd);
                            if (d != null && Crosses(a.Column, b.Column, c.Column, d.Column)) { crosses = true; break; }
                        }

                        if (crosses) break;
                    }
                }

                if (crosses) issues.Add(new RunMapIssue(floor, a.Id, RunMapProblem.CrossingEdges));
            }
        }
    }
}
