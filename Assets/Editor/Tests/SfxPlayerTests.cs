using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>Boot 씬의 효과음 표 배선. 빠져도 게임은 조용히 돌기 때문에 여기서 잡는다.</summary>
    public class SfxPlayerTests
    {
        private static SfxPlayer.Entry[] Entries()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Boot.unity", OpenSceneMode.Single);
            var player = UnityEngine.Object.FindAnyObjectByType<SfxPlayer>();
            Assert.That(player, Is.Not.Null, "Boot에 SfxPlayer가 없다.");
            return player.Entries.ToArray();
        }

        [Test]
        public void EveryId_IsListedOnce_WithClips()
        {
            SfxPlayer.Entry[] entries = Entries();

            foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
            {
                SfxPlayer.Entry[] rows = entries.Where(e => e.id == id).ToArray();
                Assert.That(rows.Length, Is.EqualTo(1), $"{id} 줄 수");
                Assert.That(rows[0].clips, Is.Not.Empty.And.None.Null, $"{id} 클립");
            }
        }

        [Test]
        public void VolumeAndPitch_AreAudible()
        {
            foreach (SfxPlayer.Entry e in Entries())
            {
                Assert.That(e.volume, Is.GreaterThan(0f), $"{e.id} 볼륨");

                // (0, 0)은 "원음 그대로"다. 적었으면 말이 되는 값이어야 한다.
                if (e.pitch == Vector2.zero) continue;
                Assert.That(e.pitch.x, Is.GreaterThan(0f), $"{e.id} 최저 음정");
                Assert.That(e.pitch.y, Is.GreaterThanOrEqualTo(e.pitch.x), $"{e.id} 최고 음정");
            }
        }
    }
}
