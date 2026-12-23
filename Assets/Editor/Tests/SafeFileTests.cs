using System;
using System.IO;
using NUnit.Framework;

namespace Prototype.Tests
{
    /// <summary>저장 파일 바꿔 끼우기. 사용자의 진짜 저장 파일은 안 건드린다 — 임시 폴더에서만 쓴다.</summary>
    public class SafeFileTests
    {
        private string folder;
        private string FilePath => Path.Combine(folder, "save.json");

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "PrototypeSafeFile_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(folder, recursive: true);

        [Test]
        public void Writes_NewFile_ThenReplacesIt_LeavingNoTemp()
        {
            SafeFile.WriteAllText(FilePath, "기억 조각 100");
            Assert.That(File.ReadAllText(FilePath), Is.EqualTo("기억 조각 100"));

            SafeFile.WriteAllText(FilePath, "50");
            Assert.That(File.ReadAllText(FilePath), Is.EqualTo("50"), "짧아져도 옛 내용이 안 남는다");
            Assert.That(File.Exists(FilePath + SafeFile.TempSuffix), Is.False);
        }

        /// <summary>지난번에 쓰다 꺼지면 반쯤 쓴 임시 파일이 남는다.</summary>
        [Test]
        public void LeftoverTemp_DoesNotBreakTheNextWrite()
        {
            SafeFile.WriteAllText(FilePath, "옛 저장");
            File.WriteAllText(FilePath + SafeFile.TempSuffix, "{ 반쯤 쓰다 만 아주 긴 내용");

            Assert.That(File.ReadAllText(FilePath), Is.EqualTo("옛 저장"));

            SafeFile.WriteAllText(FilePath, "새 저장");
            Assert.That(File.ReadAllText(FilePath), Is.EqualTo("새 저장"));
        }

        [Test]
        public void FailedWrite_KeepsTheOldFile()
        {
            SafeFile.WriteAllText(FilePath, "옛 저장");

            // 임시 파일 자리에 폴더가 있어 쓰기가 실패한다.
            Directory.CreateDirectory(FilePath + SafeFile.TempSuffix);

            Assert.That(() => SafeFile.WriteAllText(FilePath, "새 저장"), Throws.Exception);
            Assert.That(File.ReadAllText(FilePath), Is.EqualTo("옛 저장"));
        }

        [Test]
        public void ShortText_NamesWhatIsMissing()
        {
            Assert.That(MetaRules.ShortText(30, 50), Is.EqualTo("기억 조각이 부족하다 (30 / 50)"));
        }
    }
}
