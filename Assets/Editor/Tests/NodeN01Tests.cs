using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Prototype.Tests
{
    /// <summary>
    /// 1스테이지 기획서 N01(1층 고정 칸)이 기획대로 저작됐는가. 기획이 바뀌면 이 표도 같이 고친다.
    ///
    /// 아레나 하나에 웨이브 둘을 잇달아 여는 첫 씬이라 <see cref="ArenaEncounterWiringTests"/>의
    /// "조우마다 자리가 다르다"는 전제와 안 맞아 따로 둔다.
    /// </summary>
    public class NodeN01Tests
    {
        private const string ScenePath = "Assets/Scenes/Level/S01_N01.unity";

        private string reopen;

        [SetUp]
        public void SetUp() => reopen = SceneManager.GetActiveScene().path;

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(reopen) && reopen != SceneManager.GetActiveScene().path)
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
        }

        private static WaveAsset Wave(int number)
        {
            string path = $"Assets/Data/Nodes/S01_N01_{number}.asset";
            var wave = AssetDatabase.LoadAssetAtPath<WaveAsset>(path);
            Assert.That(wave, Is.Not.Null, $"{path} 가 없다");
            return wave;
        }

        /// <summary>웨이브별 시작 시 마릿수 · 추가 마릿수 · 추가 문턱 · 강화 마릿수.</summary>
        [TestCase(1, 2, 1, 1, 0)]
        [TestCase(2, 2, 2, 0, 0)]
        [TestCase(3, 3, 0, 0, 1)]
        public void Waves_MatchTheDesign(int number, int atStart, int gated, int threshold, int elites)
        {
            WaveAsset wave = Wave(number);

            Assert.That(wave.CountOf(EnemyRole.Melee), Is.EqualTo(wave.TotalSpawnCount), "N01은 고블린만 나온다");
            Assert.That(wave.spawns.Count(s => !s.IsGated), Is.EqualTo(atStart), "시작 시");
            Assert.That(wave.spawns.Count(s => s.IsGated), Is.EqualTo(gated), "추가 등장");
            Assert.That(wave.spawns.Where(s => s.IsGated).All(s => s.aliveAtMost == threshold), Is.True, "추가 문턱");
            Assert.That(wave.spawns.Count(s => s.elite), Is.EqualTo(elites), "강화");
            Assert.That(wave.AttackTokens, Is.EqualTo(2), "N01 ~ N02의 동시 공격 수");
        }

        /// <summary>추가 등장이 예고 없이 튀어나오면 안 된다. 예고 시간보다 짧으면 표식과 몸이 같이 뜬다.</summary>
        [Test]
        public void GatedSpawns_LeaveRoomForTheTelegraph()
        {
            for (int n = 1; n <= 3; n++)
                foreach (WaveSpawnEntry s in Wave(n).spawns.Where(s => s.IsGated))
                    Assert.That(s.AppearAt, Is.GreaterThanOrEqualTo(ArenaSpawnPlanner.TelegraphLead), $"{n}웨이브");
        }

        /// <summary>웨이브 1 · 2는 첫 아레나, 3은 둘째 아레나. 전부 벽에서 나온다.</summary>
        [Test]
        public void Scene_RunsTwoWavesThenTheSecondArena()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var board = Object.FindAnyObjectByType<StageWaveBoard>();
            Assert.That(board, Is.Not.Null);

            foreach (BoardIssue issue in board.Issues()) Assert.Fail(issue.Describe());

            Assert.That(board.WaveCount, Is.EqualTo(3));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(board.WaveAt(i), Is.SameAs(Wave(i + 1)), $"{i + 1}웨이브");
                Assert.That(board.EncounterAt(i).site, Is.Not.Null, $"{i + 1}웨이브에 자리가 없다");
                Assert.That(Wave(i + 1).spawns.All(s => s.motion == SpawnMotion.FromWall), Is.True);
            }

            Assert.That(EncounterRoomRules.RoomCount(board.Encounters), Is.EqualTo(2), "방 수");
            Assert.That(EncounterRoomRules.EndsRoom(board.Encounters, 0), Is.False, "1웨이브 뒤에 문이 열린다");
            Assert.That(EncounterRoomRules.EndsRoom(board.Encounters, 1), Is.True, "2웨이브 뒤에 문이 안 열린다");
            Assert.That(board.EncounterAt(2).site.MinX, Is.GreaterThan(board.EncounterAt(0).site.MaxX));
        }

        [Test]
        public void Scene_IsInTheBuild()
            => Assert.That(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == ScenePath), Is.True);
    }
}
