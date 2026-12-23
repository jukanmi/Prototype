using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>디버그 저장의 로그 모으기와 파일 쓰기. 화면 찍기는 플레이해야 돌아 여기서 못 본다.</summary>
    public class DebugCaptureTests
    {
        private string root;

        [SetUp]
        public void SetUp() => root = Path.Combine(Path.GetTempPath(), "DebugCaptureTests_" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        [Test]
        public void Log_FoldsRepeats_SoOneErrorDoesNotPushOutTheRest()
        {
            var logs = new DebugLogBuffer(3);
            logs.Add("앞의 기록", "", LogType.Log);
            for (int i = 0; i < 100; i++) logs.Add("터짐", "스택", LogType.Exception);

            string text = logs.Write();
            Assert.That(text, Does.Contain("앞의 기록"));
            Assert.That(text, Does.Contain("(x100)"));
            Assert.That(logs.ErrorCount, Is.EqualTo(100));
        }

        [Test]
        public void Log_KeepsTheNewest_AndSaysHowManyWereDropped()
        {
            var logs = new DebugLogBuffer(2);
            foreach (string s in new[] { "하나", "둘", "셋" }) logs.Add(s, "", LogType.Log);

            string text = logs.Write();
            Assert.That(text, Does.Not.Contain("하나"));
            Assert.That(text, Does.Contain("둘").And.Contain("셋").And.Contain("1줄"));
        }

        [Test]
        public void Log_StackOnlyOnErrors()
        {
            var logs = new DebugLogBuffer(5);
            logs.Add("보통", "보통스택", LogType.Log);
            logs.Add("오류", "오류스택", LogType.Error);

            string text = logs.Write();
            Assert.That(text, Does.Not.Contain("보통스택"));
            Assert.That(text, Does.Contain("오류스택"));
        }

        [Test]
        public void Report_BrokenSection_DoesNotStopTheRest()
        {
            var sb = new StringBuilder();
            DebugReport.Section(sb, "깨진 것", _ => throw new InvalidOperationException("이유"));
            DebugReport.Section(sb, "다음", s => s.AppendLine("멀쩡"));

            Assert.That(sb.ToString(), Does.Contain("이유").And.Contain("멀쩡"));
        }

        [Test]
        public void Save_SameSecond_MakesAnotherFolder()
        {
            var at = new DateTime(2026, 1, 2, 3, 4, 5);
            string a = DebugCaptureFiles.Save(root, at, new byte[] { 1 }, "로그", "상태", "{}");
            string b = DebugCaptureFiles.Save(root, at, null, "로그", "상태", null);

            Assert.That(b, Is.Not.EqualTo(a));
            Assert.That(Directory.GetFiles(a), Has.Length.EqualTo(4));
            Assert.That(Directory.GetFiles(b), Has.Length.EqualTo(2), "없는 것은 파일을 안 만든다");
            Assert.That(File.ReadAllText(Path.Combine(a, DebugCaptureFiles.LogFile)), Is.EqualTo("로그"));
        }
    }
}
