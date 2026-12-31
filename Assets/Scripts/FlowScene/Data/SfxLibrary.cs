using System;
using UnityEngine;

namespace Prototype
{
    /// <summary>효과음이 나는 상황. 직렬화된 정수가 밀리지 않게 항상 맨 뒤에 붙인다.</summary>
    public enum SfxId
    {
        Coin,
        ChestOpen,
        Eat,
        ScrollPick,
        SkillPick,
        RelicPick,
        PropHit,
        PropBreak,
    }

    /// <summary>상황 하나에 나는 소리.</summary>
    [Serializable]
    public class SfxEntry
    {
        public SfxId id;

        [Tooltip("여러 개면 재생할 때마다 하나를 무작위로 고른다. 비우면 무음이다.")]
        public AudioClip[] clips = Array.Empty<AudioClip>();

        [Range(0f, 1f)] public float volume = 1f;

        [Tooltip("재생마다 이 사이에서 음정을 고른다. (1, 1)이면 원음 그대로.")]
        public Vector2 pitch = Vector2.one;
    }

    /// <summary>
    /// 상호작용 효과음 표. <see cref="AudioManager.Play(SfxId)"/>가 읽는다.
    ///
    /// 보상은 코드로 지어져 인스펙터에 클립을 물릴 자리가 없다 — <see cref="LootArt"/>처럼
    /// <c>Assets/Data/Resources/</c>에 하나 두고 이름으로 읽는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Prototype/Sfx Library", fileName = ResourcePath)]
    public class SfxLibrary : ScriptableObject
    {
        /// <summary><c>Assets/Data/Resources/</c> 아래 이 이름으로 둬야 잡힌다.</summary>
        public const string ResourcePath = "SfxLibrary";

        [SerializeField] private SfxEntry[] entries = Array.Empty<SfxEntry>();

        public SfxEntry[] Entries => entries;

        /// <summary>없으면 null.</summary>
        public SfxEntry Find(SfxId id) => Array.Find(entries, e => e.id == id);
    }
}
