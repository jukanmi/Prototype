using System;
using UnityEngine;

namespace Prototype
{
    /// <summary>효과음의 이름. 어떤 파일이 나는지는 <see cref="SfxPlayer"/>의 표가 정한다. 씬에 번호로 저장되므로 <b>끝에만 더한다</b>.</summary>
    public enum SfxId
    {
        Swing, Dash, Hurt, Parry, GuardBreak, EnemyDie, SkillCast,
        TrapWarn, TrapSpike, PropBreak,
        Gold, Food, ChestOpen, Pickup,
        MenuMove, MenuPick, Victory, Defeat,
        ArrowShot, MagicShot, Throw, Explosion, MagicBlast,
        ScrollPick, SkillPick, PropHit,
    }

    /// <summary>
    /// 효과음을 <b>부르는</b> 자리. 부르는 쪽은 소리가 어떻게 나는지 모르고, 듣는 쪽이 없으면(테스트 · 씬 단독 실행) 조용히 넘어간다.
    /// </summary>
    public static class Sfx
    {
        public static event Action<SfxId> Requested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Requested = null;

        public static void Play(SfxId id) => Requested?.Invoke(id);
    }
}
