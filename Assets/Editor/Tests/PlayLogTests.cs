using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>플레이 기록의 칸 · 런 결과, 저장, 표. 세는 쪽(PlayLogRecorder)은 씬이 있어야 돌아 여기서 못 본다.</summary>
    public class PlayLogTests
    {
        private string folder;
        private string file;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "PlayLogTests_" + System.Guid.NewGuid().ToString("N"));
            file = Path.Combine(folder, "playlog_test.json");
            PlayLog.StartSession(file);
        }

        [TearDown]
        public void TearDown()
        {
            PlayLog.Stop();
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static MapNode Node(int floor, MapNodeKind kind) => new MapNode(floor, floor, 0, kind, "Scene", null);

        [Test]
        public void WithoutSession_NothingIsRecorded()
        {
            PlayLog.Stop();

            PlayLog.BeginRun(1, 5, "");
            PlayLog.EnterNode(Node(0, MapNodeKind.Battle));
            PlayLog.Bought("음식", 10);
            PlayLog.EndRun();

            Assert.That(PlayLog.Run, Is.Null);
            Assert.That(File.Exists(file), Is.False);
        }

        [Test]
        public void Session_WithoutRun_LeavesNoFile()
        {
            PlayLog.Save();
            Assert.That(File.Exists(file), Is.False);
        }

        [Test]
        public void Retry_IsANewAttempt_AndKeepsTheDefeat()
        {
            PlayLog.BeginRun(1, 5, "");
            PlayRun run = PlayLog.Run;

            PlayLog.EnterNode(Node(0, MapNodeKind.Battle));
            PlayLog.NodeResult(PlayNode.Defeated);
            PlayLog.EnterNode(Node(0, MapNodeKind.Battle));
            PlayLog.NodeResult(PlayNode.Cleared);
            PlayLog.LeaveNode(PlayNode.Cleared);

            Assert.That(run.nodes.Select(n => n.result), Is.EqualTo(new[] { PlayNode.Defeated, PlayNode.Cleared }));
            Assert.That(run.nodes.Select(n => n.attempt), Is.EqualTo(new[] { 1, 2 }));
        }

        [TestCase(MapNodeKind.Boss, PlayNode.Cleared, PlayNode.Cleared)]
        [TestCase(MapNodeKind.Battle, PlayNode.Cleared, PlayRun.Quit)]
        [TestCase(MapNodeKind.Battle, PlayNode.Defeated, PlayNode.Defeated)]
        public void RunResult_ComesFromTheLastNode(MapNodeKind kind, string node, string expected)
        {
            PlayLog.BeginRun(1, 5, "");
            PlayRun run = PlayLog.Run;
            PlayLog.EnterNode(Node(0, kind));
            PlayLog.NodeResult(node);

            PlayLog.EndRun();

            Assert.That(run.result, Is.EqualTo(expected));
        }

        [Test]
        public void SavedLog_ReadsBack_AndExportsBothTables()
        {
            PlayLog.BeginRun(7, 5, "전사 · 궁수");
            PlayLog.EnterNode(Node(1, MapNodeKind.Shop));
            PlayLog.ShopOpened();
            PlayLog.Bought("음식, 큰 것", 30);
            PlayLog.Bought("음식, 큰 것", 30);
            PlayLog.EndRun();
            string code = PlayLog.Session.code;

            PlaySession read = PlayLog.LoadAll(folder).Single();
            Assert.That(read.code, Is.EqualTo(code));
            Assert.That(read.Total().shopGold, Is.EqualTo(60));
            Assert.That(read.Total().shopItems.Single().count, Is.EqualTo(2));

            Assert.That(PlayLogReport.Export(folder), Is.EqualTo(1));
            string players = File.ReadAllText(Path.Combine(folder, PlayLogReport.PlayersFile));
            Assert.That(players, Does.Contain(code));
            Assert.That(players, Does.Contain("\"음식, 큰 것 2\""), "쉼표가 든 칸은 따옴표로 감싼다");
            Assert.That(File.ReadAllLines(Path.Combine(folder, PlayLogReport.NodesFile)), Has.Length.EqualTo(2));
        }

        [Test]
        public void BrokenFile_IsSkipped()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "playlog_broken.json"), "{ 깨진 파일");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("못 읽는 기록"));

            Assert.That(PlayLog.LoadAll(folder), Is.Empty);
        }

        [Test]
        public void EmptySession_StillDescribes()
            => Assert.That(PlayLogReport.Describe(PlayLog.Session), Does.Contain("난이도"));

        /// <summary>합치기에서 빠진 칸이 있으면 요약에서 조용히 0이 된다. 숫자 칸 전부를 1로 채워 더해 본다.</summary>
        [Test]
        public void Add_CoversEveryNumber()
        {
            var one = new PlayStats();
            var numbers = typeof(PlayStats).GetFields().Where(f => f.FieldType == typeof(int) || f.FieldType == typeof(float)).ToList();
            foreach (var f in numbers) f.SetValue(one, System.Convert.ChangeType(1, f.FieldType));

            var sum = new PlayStats();
            sum.Add(one);
            sum.Add(one);

            foreach (var f in numbers)
                Assert.That(System.Convert.ToSingle(f.GetValue(sum)), Is.EqualTo(2f), f.Name);
        }
    }
}
