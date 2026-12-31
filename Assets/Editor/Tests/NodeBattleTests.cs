using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Prototype.Tests
{
    /// <summary>
    /// 1스테이지 기획서의 전투 칸(N02 · N03)이 기획대로 저작됐는가. 기획이 바뀌면 이 표도 같이 고친다.
    /// 기획서의 고블린 아처는 폭탄광(<see cref="EnemyRole.Ranged"/>)이 대신한다.
    /// </summary>
    public class NodeBattleTests
    {
        private string reopen;

        [SetUp]
        public void SetUp() => reopen = SceneManager.GetActiveScene().path;

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(reopen) && reopen != SceneManager.GetActiveScene().path)
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
        }

        private static string ScenePath(string node) => $"Assets/Scenes/Level/S01_{node}.unity";

        private static WaveAsset Wave(string node, int number)
        {
            string path = $"Assets/Data/Nodes/S01_{node}_{number}.asset";
            var wave = AssetDatabase.LoadAssetAtPath<WaveAsset>(path);
            Assert.That(wave, Is.Not.Null, $"{path} 가 없다");
            return wave;
        }

        /// <summary>시작 시 마릿수 · 추가 마릿수 · 추가 문턱(남은 적) · 강화 · 폭탄광 · 동시 공격 수.</summary>
        [TestCase("N02A", 1, 3, 0, 0, 0, 0, 2)]
        [TestCase("N02A", 2, 3, 1, 1, 0, 0, 2)]
        [TestCase("N02B", 1, 2, 1, 1, 0, 0, 2)]
        [TestCase("N02B", 2, 3, 0, 0, 1, 0, 2)]
        [TestCase("N03A", 1, 2, 1, 1, 0, 1, 3)]
        [TestCase("N03A", 2, 4, 0, 0, 0, 1, 3)]
        [TestCase("N03B", 1, 2, 1, 0, 0, 1, 3)]
        [TestCase("N03B", 2, 3, 1, 1, 0, 1, 3)]
        public void Waves_MatchTheDesign(string node, int number, int atStart, int gated, int threshold,
                                         int elites, int ranged, int tokens)
        {
            WaveAsset wave = Wave(node, number);

            Assert.That(wave.CountOf(EnemyRole.Ranged), Is.EqualTo(ranged), "폭탄광");
            Assert.That(wave.CountOf(EnemyRole.Melee), Is.EqualTo(wave.TotalSpawnCount - ranged), "나머지는 고블린");
            Assert.That(wave.spawns.Count(s => !s.IsGated), Is.EqualTo(atStart), "시작 시");
            Assert.That(wave.spawns.Count(s => s.IsGated), Is.EqualTo(gated), "추가 등장");
            Assert.That(wave.spawns.Where(s => s.IsGated).All(s => s.aliveAtMost == threshold), Is.True, "추가 문턱");
            Assert.That(wave.spawns.Where(s => s.IsGated).All(s => s.AppearAt >= ArenaSpawnPlanner.TelegraphLead), Is.True, "예고 시간");
            Assert.That(wave.spawns.Count(s => s.elite), Is.EqualTo(elites), "강화");
            Assert.That(wave.spawns.All(s => s.motion == SpawnMotion.FromWall), Is.True, "벽에서 나온다");
            Assert.That(wave.AttackTokens, Is.EqualTo(tokens), "동시 공격 수");
        }

        /// <summary>통로로 이어진 아레나 둘. N02B만 통로 없이 아레나 하나다.</summary>
        [TestCase("N02A", 2)]
        [TestCase("N02B", 1)]
        [TestCase("N03A", 2)]
        [TestCase("N03B", 2)]
        public void Scene_HasTheDesignedRooms(string node, int rooms)
        {
            EditorSceneManager.OpenScene(ScenePath(node), OpenSceneMode.Single);
            var board = Object.FindAnyObjectByType<StageWaveBoard>();
            Assert.That(board, Is.Not.Null);

            foreach (BoardIssue issue in board.Issues()) Assert.Fail(issue.Describe());

            Assert.That(board.WaveCount, Is.EqualTo(2));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(board.WaveAt(i), Is.SameAs(Wave(node, i + 1)), $"{i + 1}웨이브");
                Assert.That(board.EncounterAt(i).site, Is.Not.Null, $"{i + 1}웨이브에 자리가 없다");
            }

            Assert.That(EncounterRoomRules.RoomCount(board.Encounters), Is.EqualTo(rooms), "방 수");
            Assert.That(Object.FindObjectsByType<EncounterSite>().Length, Is.EqualTo(rooms), "남은 자리");
            Assert.That(Object.FindObjectsByType<ArenaGate>().Length, Is.EqualTo((rooms - 1) * 2), "문 수");
        }

        [TestCase("N02A")]
        [TestCase("N02B")]
        [TestCase("N03A")]
        [TestCase("N03B")]
        public void Scene_IsInTheBuild(string node)
            => Assert.That(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == ScenePath(node)), Is.True);
    }
}
