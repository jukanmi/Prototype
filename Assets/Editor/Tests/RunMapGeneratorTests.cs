using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Prototype.Tests
{
    /// <summary>
    /// 지도 생성기와 지도 검사. 지도가 지켜야 할 불변식이 여기 전부 있다.
    ///
    /// <b>검사기부터 본다.</b> "시드 1,000개가 검사를 통과한다"는 검사기가 틀린 지도를 잡는다는 전제에서만
    /// 의미가 있다 — 손으로 틀리게 만든 지도를 검사기가 정확히 잡는지를 먼저 확인한다.
    /// </summary>
    public class RunMapGeneratorTests
    {
        private const string MainRecipePath = "Assets/Data/Map/RunMap_Main.asset";
        private const string DebugRecipePath = "Assets/Data/Map/RunMap_Debug.asset";

        private const int SeedSweep = 1000;
        private const float ExtraEdges = 0.4f;

        private static NodeCandidate N(string scene, MapNodeKind kind, int weight = 1)
            => NodeCandidate.Of(scene, kind, weight);

        /// <summary>폭이 넓은 레시피. 간선 · 교차 규칙을 실제 레시피보다 세게 흔든다.</summary>
        private static FloorRule[] Wide() => new[]
        {
            FloorRule.Of(1, 4, N("A", MapNodeKind.Battle), N("B", MapNodeKind.Battle), N("C", MapNodeKind.Battle)),
            FloorRule.Of(2, 5, N("A", MapNodeKind.Battle), N("B", MapNodeKind.Elite), N("", MapNodeKind.Rest),
                               N("S", MapNodeKind.Shop), N("E", MapNodeKind.Event)),
            FloorRule.Of(1, 5, N("C", MapNodeKind.Battle), N("D", MapNodeKind.Battle), N("", MapNodeKind.Rest),
                               N("S", MapNodeKind.Shop)),
            FloorRule.Of(3, 5, N("A", MapNodeKind.Elite), N("E", MapNodeKind.Event), N("", MapNodeKind.Rest),
                               N("D", MapNodeKind.Battle, 3)),
            FloorRule.Of(1, 1, N("Boss", MapNodeKind.Boss)),
        };

        private static MapNode Node(int id, int floor, int column, MapNodeKind kind, string scene, params int[] next)
            => new MapNode(id, floor, column, kind, scene, next);

        private static bool Has(List<RunMapIssue> issues, RunMapProblem problem)
            => issues.Any(i => i.problem == problem);

        private static RunMap Generate(IReadOnlyList<FloorRule> floors, int seed)
        {
            bool ok = RunMapGenerator.TryGenerate(floors, ExtraEdges, seed, out RunMap map, out List<RunMapIssue> issues);
            Assert.That(ok, Is.True, $"시드 {seed}: " + string.Join(" / ", issues.Select(i => i.Describe())));
            return map;
        }

        // ── 검사기가 틀린 지도를 잡는가 ─────────────────

        /// <summary>
        /// 멀쩡한 모양: 0층 한 칸 → 1층 두 칸 → 보스.
        /// <code>
        ///      [0 A]
        ///     /     \
        ///  [1 B]   [2 Rest]
        ///     \     /
        ///      [3 Boss]
        /// </code>
        /// </summary>
        private static MapNode[][] Diamond() => new[]
        {
            new[] { Node(0, 0, 0, MapNodeKind.Battle, "A", 1, 2) },
            new[] { Node(1, 1, 0, MapNodeKind.Battle, "B", 3), Node(2, 1, 1, MapNodeKind.Rest, "", 3) },
            new[] { Node(3, 2, 0, MapNodeKind.Boss, "Z") },
        };

        [Test]
        public void Issues_ValidMap_IsClean()
        {
            Assert.That(RunMapRules.Issues(new RunMap(0, Diamond())), Is.Empty);
        }

        [Test]
        public void Issues_DeadEnd_IsNoOutgoing()
        {
            MapNode[][] f = Diamond();
            f[1][1] = Node(2, 1, 1, MapNodeKind.Rest, "");

            Assert.That(Has(RunMapRules.Issues(new RunMap(0, f)), RunMapProblem.NoOutgoing), Is.True);
        }

        [Test]
        public void Issues_Unreachable_IsNoIncoming()
        {
            MapNode[][] f = Diamond();
            f[0][0] = Node(0, 0, 0, MapNodeKind.Battle, "A", 1);

            Assert.That(Has(RunMapRules.Issues(new RunMap(0, f)), RunMapProblem.NoIncoming), Is.True);
        }

        [Test]
        public void Issues_Crossing_IsCaught()
        {
            var f = new[]
            {
                new[] { Node(0, 0, 0, MapNodeKind.Battle, "A", 3), Node(1, 0, 1, MapNodeKind.Battle, "B", 2) },
                new[] { Node(2, 1, 0, MapNodeKind.Battle, "C", 4), Node(3, 1, 1, MapNodeKind.Battle, "D", 4) },
                new[] { Node(4, 2, 0, MapNodeKind.Boss, "Z") },
            };

            Assert.That(Has(RunMapRules.Issues(new RunMap(0, f)), RunMapProblem.CrossingEdges), Is.True);
        }

        /// <summary>같은 칸에서 갈라지거나 같은 칸으로 모이는 것은 교차가 아니다.</summary>
        [Test]
        public void Crosses_SharedEndpoint_IsNotCrossing()
        {
            Assert.That(RunMapRules.Crosses(0, 1, 1, 1), Is.False);
            Assert.That(RunMapRules.Crosses(0, 0, 0, 1), Is.False);
            Assert.That(RunMapRules.Crosses(0, 1, 1, 0), Is.True);
        }

        [Test]
        public void Issues_SameSceneTwice_IsCaught()
        {
            MapNode[][] f = Diamond();
            f[1][0] = Node(1, 1, 0, MapNodeKind.Elite, "A", 3);

            Assert.That(Has(RunMapRules.Issues(new RunMap(0, f)), RunMapProblem.SameSceneInARow), Is.True);
        }

        [Test]
        public void Issues_RestAfterRest_IsCaught_BattleAfterBattleIsFine()
        {
            var f = new[]
            {
                new[] { Node(0, 0, 0, MapNodeKind.Rest, "", 1) },
                new[] { Node(1, 1, 0, MapNodeKind.Rest, "R", 2) },
                new[] { Node(2, 2, 0, MapNodeKind.Boss, "Z") },
            };

            Assert.That(Has(RunMapRules.Issues(new RunMap(0, f)), RunMapProblem.SameNodeKindInARow), Is.True);
            Assert.That(RunMapRules.CanFollow(MapNodeKind.Battle, "A", MapNodeKind.Battle, "B"), Is.True);
        }

        /// <summary>씬 없는 휴식 칸끼리는 "같은 씬"이 아니다 — 빈 이름을 같은 씬으로 세면 오보가 난다.</summary>
        [Test]
        public void CanFollow_EmptyScenes_AreNotTheSameScene()
        {
            Assert.That(RunMapRules.CanFollow(MapNodeKind.Battle, "", MapNodeKind.Shop, ""), Is.True);
        }

        [Test]
        public void Issues_TwoBossesOrNoBoss_AreCaught()
        {
            MapNode[][] noBoss = Diamond();
            noBoss[2][0] = Node(3, 2, 0, MapNodeKind.Battle, "Z");
            Assert.That(Has(RunMapRules.Issues(new RunMap(0, noBoss)), RunMapProblem.LastFloorNotSingleBoss), Is.True);

            MapNode[][] early = Diamond();
            early[1][0] = Node(1, 1, 0, MapNodeKind.Boss, "B", 3);
            Assert.That(Has(RunMapRules.Issues(new RunMap(0, early)), RunMapProblem.BossBeforeLastFloor), Is.True);
        }

        [Test]
        public void Issues_EdgeSkippingAFloor_IsBroken()
        {
            MapNode[][] f = Diamond();
            f[0][0] = Node(0, 0, 0, MapNodeKind.Battle, "A", 1, 2, 3);

            Assert.That(Has(RunMapRules.Issues(new RunMap(0, f)), RunMapProblem.BrokenEdge), Is.True);
        }

        [Test]
        public void Issues_BattleWithoutScene_IsMissingScene()
        {
            MapNode[][] f = Diamond();
            f[1][0] = Node(1, 1, 0, MapNodeKind.Battle, "  ", 3);

            Assert.That(Has(RunMapRules.Issues(new RunMap(0, f)), RunMapProblem.MissingScene), Is.True);
        }

        // ── 생성기 ──────────────────────────────────────

        [Test]
        public void SameSeed_SameMap()
        {
            Assert.That(Generate(Wide(), 1234).Describe(), Is.EqualTo(Generate(Wide(), 1234).Describe()));
        }

        [Test]
        public void DifferentSeeds_ProduceDifferentMaps()
        {
            var shapes = new HashSet<string>();
            for (int seed = 0; seed < 20; seed++) shapes.Add(Generate(Wide(), seed).Describe());

            Assert.That(shapes.Count, Is.GreaterThan(1));
        }

        [Test]
        public void GeneratedMap_RemembersSeed_AndIdsFollowFloorsAndColumns()
        {
            RunMap map = Generate(Wide(), 77);
            Assert.That(map.Seed, Is.EqualTo(77));

            int expected = 0;
            for (int f = 0; f < map.FloorCount; f++)
                for (int c = 0; c < map.NodesOn(f).Count; c++)
                {
                    MapNode n = map.NodesOn(f)[c];
                    Assert.That(n.Id, Is.EqualTo(expected++));
                    Assert.That(n.Floor, Is.EqualTo(f));
                    Assert.That(n.Column, Is.EqualTo(c));
                    Assert.That(map.Get(n.Id), Is.SameAs(n));
                }
        }

        [Test]
        public void WideRecipe_EverySeed_KeepsInvariantsAndNodeCounts()
        {
            FloorRule[] floors = Wide();

            for (int seed = 0; seed < SeedSweep; seed++)
            {
                RunMap map = Generate(floors, seed);

                for (int f = 0; f < floors.Length; f++)
                    Assert.That(map.NodesOn(f).Count, Is.InRange(floors[f].minNodes, floors[f].maxNodes),
                                $"시드 {seed} {f}층 칸 수");
            }
        }

        /// <summary>한 층 한 칸짜리 레시피는 일렬이 된다 — 디버그 경로가 기대는 성질이다.</summary>
        [Test]
        public void WidthOneRecipe_IsALine()
        {
            var floors = new[]
            {
                FloorRule.Of(1, 1, N("A", MapNodeKind.Battle)),
                FloorRule.Of(1, 1, N("B", MapNodeKind.Battle)),
                FloorRule.Of(1, 1, N("C", MapNodeKind.Boss)),
            };

            RunMap map = Generate(floors, 5);

            Assert.That(map.Describe(), Is.EqualTo("0[Battle:A>1] / 1[Battle:B>2] / 2[Boss:C]"));
        }

        /// <summary>제약을 못 맞추는 레시피는 조용히 물리지 않고 실패를 돌려준다.</summary>
        [Test]
        public void ImpossibleRecipe_FailsWithGenerationFailed()
        {
            var floors = new[]
            {
                FloorRule.Of(1, 1, N("A", MapNodeKind.Battle)),
                FloorRule.Of(1, 1, N("A", MapNodeKind.Elite)),
                FloorRule.Of(1, 1, N("Z", MapNodeKind.Boss)),
            };

            bool ok = RunMapGenerator.TryGenerate(floors, ExtraEdges, 0, out RunMap map, out List<RunMapIssue> issues);

            Assert.That(ok, Is.False);
            Assert.That(map, Is.Null);
            Assert.That(Has(issues, RunMapProblem.GenerationFailed), Is.True);
        }

        [Test]
        public void InvalidRecipe_RefusesWithRecipeIssues()
        {
            bool ok = RunMapGenerator.TryGenerate(new FloorRule[0], ExtraEdges, 0, out RunMap map, out List<RunMapIssue> issues);

            Assert.That(ok, Is.False);
            Assert.That(map, Is.Null);
            Assert.That(Has(issues, RunMapProblem.NoFloors), Is.True);
        }

        /// <summary>갈림길 확률은 레시피가 정한다. 두 칸씩인 층이라 0이면 갈림길이 없고 1이면 생긴다.</summary>
        [TestCase(0f, false)]
        [TestCase(1f, true)]
        public void Recipe_DecidesTheExtraEdges(float chance, bool forks)
        {
            var recipe = UnityEngine.ScriptableObject.CreateInstance<RunMapRecipe>();
            recipe.extraEdgeChance = chance;
            recipe.floors = new[]
            {
                FloorRule.Of(2, 2, N("A", MapNodeKind.Battle)),
                FloorRule.Of(2, 2, N("B", MapNodeKind.Battle)),
                FloorRule.Of(1, 1, N("Z", MapNodeKind.Boss)),
            };

            bool any = false;
            for (int seed = 0; seed < 20; seed++)
            {
                Assert.That(recipe.TryGenerate(seed, out RunMap map, out _), Is.True);
                any |= map.NodesOn(0).Any(n => n.Next.Count > 1);
            }
            UnityEngine.Object.DestroyImmediate(recipe);

            Assert.That(any, Is.EqualTo(forks));
        }

        // ── 방 크기 ─────────────────────────────────────

        /// <summary><see cref="Wide"/>에 층마다 방 크기 범위를 얹는다. 보스 층에도 얹어서 보스가 무시하는지 본다.</summary>
        private static FloorRule[] WideWithRooms()
        {
            FloorRule[] floors = Wide();
            int[,] ranges = { { 0, 0 }, { 90, 110 }, { 80, 100 }, { 100, 125 }, { 80, 125 } };

            for (int f = 0; f < floors.Length; f++)
            {
                floors[f].roomPercentMin = ranges[f, 0];
                floors[f].roomPercentMax = ranges[f, 1];
            }

            return floors;
        }

        /// <summary>
        /// <b>방 범위만 바꾼 레시피는 같은 시드에서 같은 모양이다.</b> 방 크기를 지도 모양 난수에서 뽑으면
        /// 뒤의 난수가 밀려 갈림길이 흔들리고, 이 기능을 넣는 순간 로그에 남긴 시드가 전부 다른 지도가 된다.
        /// </summary>
        [Test]
        public void RoomRangesOnly_DoNotChangeTheShape()
        {
            FloorRule[] plain = Wide();
            FloorRule[] withRooms = WideWithRooms();

            for (int seed = 0; seed < 200; seed++)
                Assert.That(Generate(withRooms, seed).Describe(), Is.EqualTo(Generate(plain, seed).Describe()), $"시드 {seed}");
        }

        [Test]
        public void SameSeed_SameRoomPercents()
        {
            FloorRule[] floors = WideWithRooms();

            RunMap a = Generate(floors, 4321);
            RunMap b = Generate(floors, 4321);

            Assert.That(a.Nodes.Select(n => n.RoomPercent), Is.EqualTo(b.Nodes.Select(n => n.RoomPercent)));
            Assert.That(a.DescribeRooms(), Is.EqualTo(b.DescribeRooms()));
        }

        /// <summary>
        /// 모든 시드에서: 전투 · 정예 칸은 층 범위 안의 5 단위, 보스 · 비전투 칸은 100, 범위가 없는 층은 100.
        /// 검사기(<see cref="RunMapRules.Issues(RunMap)"/>)도 같은 규칙으로 통과한다.
        /// </summary>
        [Test]
        public void EverySeed_RoomPercents_FollowTheFloorRule()
        {
            FloorRule[] floors = WideWithRooms();

            for (int seed = 0; seed < SeedSweep; seed++)
            {
                RunMap map = Generate(floors, seed);

                foreach (MapNode n in map.Nodes)
                {
                    FloorRule rule = floors[n.Floor];

                    if (!RunMapRules.GetsRoomModifier(n.Kind) || !rule.HasRoomRange)
                    {
                        Assert.That(n.RoomPercent, Is.EqualTo(100), $"시드 {seed} {n}: 보정 없는 칸");
                        continue;
                    }

                    Assert.That(n.RoomPercent, Is.InRange(rule.roomPercentMin, rule.roomPercentMax), $"시드 {seed} {n}");
                    Assert.That(n.RoomPercent % RoomRules.Step, Is.Zero, $"시드 {seed} {n}: 5 단위가 아니다");
                }
            }
        }

        /// <summary>범위의 <b>양끝을 포함해</b> 모든 단위가 실제로 나온다. <c>Next(lo, hi)</c>로 쓰면 상한이 영영 안 나온다.</summary>
        [Test]
        public void RoomRange_EveryStepIncludingEnds_Appears()
        {
            var floor = FloorRule.Of(1, 1, N("A", MapNodeKind.Battle));
            floor.roomPercentMin = 90;
            floor.roomPercentMax = 110;

            var seen = new HashSet<int>();
            for (int seed = 0; seed < SeedSweep; seed++)
                seen.Add(RunMapGenerator.RollRoomPercent(floor, MapNodeKind.Battle, seed, 0));

            Assert.That(seen, Is.EquivalentTo(new[] { 90, 95, 100, 105, 110 }));
        }

        /// <summary>
        /// 한 지도 안의 칸끼리도 고르게 갈린다. 시드를 그냥 섞지 않고 쓰면 이웃한 칸 Id가 닮은 값을 받아
        /// "2층은 전부 90%" 같은 줄무늬가 나온다.
        /// </summary>
        [Test]
        public void RoomRoll_VariesAcrossNodesOfOneMap()
        {
            var floor = FloorRule.Of(1, 1, N("A", MapNodeKind.Battle));
            floor.roomPercentMin = 80;
            floor.roomPercentMax = 125;

            var seen = new HashSet<int>();
            for (int id = 0; id < 40; id++)
                seen.Add(RunMapGenerator.RollRoomPercent(floor, MapNodeKind.Battle, 12345, id));

            Assert.That(seen.Count, Is.GreaterThanOrEqualTo(6), "40칸에 10가지 값 중 6가지도 안 나왔다");
        }

        [TestCase(MapNodeKind.Boss)]
        [TestCase(MapNodeKind.Rest)]
        [TestCase(MapNodeKind.Shop)]
        [TestCase(MapNodeKind.Event)]
        public void RoomRoll_NonBattleKinds_AreAlwaysFull(MapNodeKind kind)
        {
            var floor = FloorRule.Of(1, 1, N("A", kind));
            floor.roomPercentMin = 80;
            floor.roomPercentMax = 80;

            for (int seed = 0; seed < 50; seed++)
                Assert.That(RunMapGenerator.RollRoomPercent(floor, kind, seed, 3), Is.EqualTo(100));
        }

        /// <summary>범위가 없는 레시피(지금 들어가 있는 두 애셋)는 전부 100이고, 방 로그 줄도 비어 있다.</summary>
        [Test]
        public void NoRoomRanges_EverythingFull()
        {
            RunMap map = Generate(Wide(), 99);

            Assert.That(map.Nodes.All(n => n.RoomPercent == 100), Is.True);
            Assert.That(map.DescribeRooms(), Is.Empty);
        }

        [Test]
        public void DescribeRooms_ListsOnlyResizedNodes()
        {
            var f = new[]
            {
                new[] { new MapNode(0, 0, 0, MapNodeKind.Battle, "A", new[] { 1, 2 }, 90) },
                new[] { new MapNode(1, 1, 0, MapNodeKind.Elite, "B", new[] { 3 }, 105), Node(2, 1, 1, MapNodeKind.Rest, "", 3) },
                new[] { Node(3, 2, 0, MapNodeKind.Boss, "Z") },
            };

            Assert.That(new RunMap(0, f).DescribeRooms(), Is.EqualTo("방: #0 90% · #1 105%"));
        }

        /// <summary>검사기가 규칙에 안 맞는 칸 방 크기를 잡는다 — 생성기가 잘못 넣으면 여기서 막힌다.</summary>
        [Test]
        public void Issues_BadRoomPercent_IsCaught()
        {
            MapNode[][] bossResized = Diamond();
            bossResized[2][0] = new MapNode(3, 2, 0, MapNodeKind.Boss, "Z", null, 90);
            Assert.That(Has(RunMapRules.Issues(new RunMap(0, bossResized)), RunMapProblem.BadRoomPercent), Is.True, "보스가 90%");

            MapNode[][] offStep = Diamond();
            offStep[1][0] = new MapNode(1, 1, 0, MapNodeKind.Battle, "B", new[] { 3 }, 93);
            Assert.That(Has(RunMapRules.Issues(new RunMap(0, offStep)), RunMapProblem.BadRoomPercent), Is.True, "5 단위가 아님");

            MapNode[][] tooSmall = Diamond();
            tooSmall[1][0] = new MapNode(1, 1, 0, MapNodeKind.Battle, "B", new[] { 3 }, 70);
            Assert.That(Has(RunMapRules.Issues(new RunMap(0, tooSmall)), RunMapProblem.BadRoomPercent), Is.True, "범위 밖");
        }

        // ── 실제 레시피 ─────────────────────────────────

        /// <summary>
        /// 들어가 있는 레시피가 어떤 시드에서도 굴러가는가. 후보를 좁히는 수정이 제약에 걸리면 여기서 드러난다 —
        /// 안 그러면 "가끔 [시작]이 안 눌린다"로만 보인다.
        /// </summary>
        [TestCase(MainRecipePath)]
        [TestCase(DebugRecipePath)]
        public void ShippedRecipe_EverySeed_Generates(string path)
        {
            var recipe = AssetDatabase.LoadAssetAtPath<RunMapRecipe>(path);
            Assert.That(recipe, Is.Not.Null, $"{path} 가 없다.");
            Assert.That(recipe.Issues(), Is.Empty, string.Join(" / ", recipe.Issues().Select(i => i.Describe())));

            for (int seed = 0; seed < SeedSweep; seed++)
            {
                bool ok = recipe.TryGenerate(seed, out RunMap map, out List<RunMapIssue> issues);
                Assert.That(ok, Is.True, $"{path} 시드 {seed}: " + string.Join(" / ", issues.Select(i => i.Describe())));

                for (int f = 0; f < recipe.FloorCount; f++)
                    Assert.That(map.NodesOn(f).Count, Is.InRange(recipe.floors[f].minNodes, recipe.floors[f].maxNodes));
            }
        }

        /// <summary>
        /// 방 크기 — 노드 전용 씬(아레나)을 쓰는 1 ~ 5층과 보스는 고정이고, 옛 방을 쓰는 6층만 흔들린다.
        /// 레시피 값이 바뀌면 이 테스트도 같이 바꾼다. 조용히 바뀌는 것만 막는다.
        /// </summary>
        [Test]
        public void MainRecipe_RoomRanges_AreTheAgreedCurve()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<RunMapRecipe>(MainRecipePath);
            Assert.That(recipe, Is.Not.Null);
            Assert.That(recipe.FloorCount, Is.EqualTo(7), "층 수가 바뀌었다 — 아래 표도 같이 볼 것");

            int[,] expected = { { 0, 0 }, { 0, 0 }, { 0, 0 }, { 0, 0 }, { 0, 0 }, { 80, 100 }, { 0, 0 } };

            for (int f = 0; f < recipe.FloorCount; f++)
            {
                Assert.That(recipe.floors[f].roomPercentMin, Is.EqualTo(expected[f, 0]), $"{f}층 하한");
                Assert.That(recipe.floors[f].roomPercentMax, Is.EqualTo(expected[f, 1]), $"{f}층 상한");
            }
        }

        /// <summary>
        /// 웨이브를 줄이는 층이 없다. 1 ~ 5층은 전용 씬이 저작한 대로 돈다 — 상한이 남으면 뒤 웨이브가 잘린다.
        /// </summary>
        [Test]
        public void MainRecipe_NoFloor_LimitsWaves()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<RunMapRecipe>(MainRecipePath);
            Assert.That(recipe, Is.Not.Null);
            Assert.That(recipe.floors.Select(f => f.maxWaves), Is.EqualTo(new[] { 0, 0, 0, 0, 0, 0, 0 }));

            Assert.That(recipe.TryGenerate(1, out RunMap map, out _), Is.True);
            foreach (MapNode n in map.Nodes)
                Assert.That(n.MaxWaves, Is.EqualTo(recipe.floors[n.Floor].maxWaves), n.ToString());
        }

        /// <summary>
        /// 입문은 고정이다 — 학습 곡선의 첫 칸이 굴림에 따라 바뀌면 안 된다.
        /// 레시피 값이 바뀌면 이 테스트도 같이 바꾼다. 조용히 바뀌는 것만 막는다.
        /// </summary>
        [Test]
        public void MainRecipe_StartsAtN01_EndsAtBoss()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<RunMapRecipe>(MainRecipePath);
            Assert.That(recipe, Is.Not.Null);

            for (int seed = 0; seed < 50; seed++)
            {
                Assert.That(recipe.TryGenerate(seed, out RunMap map, out _), Is.True);

                Assert.That(map.NodesOn(0).Select(n => n.Scene), Is.EqualTo(new[] { SceneNames.NodeN01 }));
                Assert.That(map.NodesOn(1).Select(n => n.Scene),
                            Is.EquivalentTo(new[] { SceneNames.NodeN02A, SceneNames.NodeN02B }), $"시드 {seed}: 2층은 늘 두 갈래다");
                Assert.That(map.NodesOn(2).Select(n => n.Scene),
                            Is.EquivalentTo(new[] { SceneNames.NodeN03A, SceneNames.NodeN03B }), $"시드 {seed}: 3층은 늘 두 갈래다");

                // 전투 후보의 비중을 압도적으로 크게 둬서 한 칸을 차지하게 하고, 남은 한 칸이 이벤트가 된다.
                Assert.That(map.NodesOn(3).Count(n => n.Scene == SceneNames.NodeN04), Is.EqualTo(1), $"시드 {seed}: 4층 전투");
                Assert.That(map.NodesOn(3).Count(n => n.Kind == MapNodeKind.Event), Is.EqualTo(1), $"시드 {seed}: 4층 이벤트");

                Assert.That(map.NodesOn(4).Select(n => (n.Scene, n.Kind)),
                            Is.EquivalentTo(new[] { (SceneNames.NodeN05, MapNodeKind.Battle), (SceneNames.NodeN05Elite, MapNodeKind.Elite) }),
                            $"시드 {seed}: 5층은 일반과 정예 두 갈래다");

                MapNode boss = map.NodesOn(map.LastFloor).Single();
                Assert.That(boss.Kind, Is.EqualTo(MapNodeKind.Boss));
                Assert.That(boss.Scene, Is.EqualTo(SceneNames.StageBoss));
            }
        }
    }
}
