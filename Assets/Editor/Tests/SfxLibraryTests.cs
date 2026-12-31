using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>효과음 표의 배선. 빠져도 게임은 조용히 돌기 때문에 여기서 잡는다.</summary>
    public class SfxLibraryTests
    {
        private static SfxLibrary Load()
        {
            var library = Resources.Load<SfxLibrary>(SfxLibrary.ResourcePath);
            Assert.That(library, Is.Not.Null, $"Resources/{SfxLibrary.ResourcePath} 가 없다.");
            return library;
        }

        [Test]
        public void EveryId_IsListedOnce()
        {
            SfxLibrary library = Load();

            foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
                Assert.That(library.Entries.Count(e => e.id == id), Is.EqualTo(1), $"{id} 줄 수");
        }

        [Test]
        public void EveryId_HasClips_ExceptRelic()
        {
            SfxLibrary library = Load();

            foreach (SfxEntry e in library.Entries)
            {
                Assert.That(e.clips, Has.None.Null, $"{e.id} 에 빈 클립 칸이 있다.");

                // 유물은 음원이 아직 없어 일부러 비워 뒀다.
                if (e.id != SfxId.RelicPick) Assert.That(e.clips, Is.Not.Empty, $"{e.id} 클립");
            }
        }

        [Test]
        public void VolumeAndPitch_AreAudible()
        {
            foreach (SfxEntry e in Load().Entries)
            {
                Assert.That(e.volume, Is.GreaterThan(0f), $"{e.id} 볼륨");
                Assert.That(e.pitch.x, Is.GreaterThan(0f), $"{e.id} 최저 음정");
                Assert.That(e.pitch.y, Is.GreaterThanOrEqualTo(e.pitch.x), $"{e.id} 최고 음정");
            }
        }
    }
}
