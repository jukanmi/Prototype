// 방 기믹(함정 · 장애물 · 파괴물)의 판단 전부. 순수 함수라 씬 없이 검증한다.
// 씬에 놓는 쪽은 Components/RoomProp.cs 와 그 자식 셋이다.

using UnityEngine;

namespace Prototype
{
    /// <summary>함정이 지금 어느 구간인가.</summary>
    public enum TrapPhase
    {
        /// <summary>꺼져 있다. 밟아도 된다.</summary>
        Idle,

        /// <summary>곧 켜진다. 아직 안 아프다 — 피할 시간이다.</summary>
        Telegraph,

        /// <summary>켜졌다. 닿으면 맞는다.</summary>
        Active,
    }

    /// <summary>함정의 박자. <b>꺼짐 → 예고 → 켜짐</b>을 되풀이한다.</summary>
    public static class TrapCycleRules
    {
        /// <summary>예고의 하한. 이보다 짧으면 보고 피할 수 없어 부당하게 읽힌다(적 공격 전조와 같은 기준).</summary>
        public const float MinTelegraph = 0.4f;

        /// <summary>켜짐의 하한. 0이면 한 프레임도 안 켜지는 함정이 된다.</summary>
        public const float MinActive = 0.1f;

        /// <summary>늘 켜진 함정이 같은 몸을 다시 때리는 간격의 하한. 없으면 매 프레임 맞는다.</summary>
        public const float MinRepeat = 0.5f;

        /// <summary>
        /// 꺼지는 시간이 없으면 <b>늘 켜진 함정</b>이다(독 웅덩이 · 가시밭).
        /// 계속 보이므로 예고도 필요 없다.
        /// </summary>
        public static bool IsAlwaysOn(float idle) => idle <= 0f;

        /// <summary>한 바퀴의 길이. 늘 켜진 함정은 바퀴가 없어 0이다.</summary>
        public static float Length(float idle, float telegraph, float active)
            => IsAlwaysOn(idle) ? 0f : idle + Mathf.Max(MinTelegraph, telegraph) + Mathf.Max(MinActive, active);

        public static TrapPhase PhaseAt(float clock, float idle, float telegraph, float active)
        {
            if (IsAlwaysOn(idle)) return TrapPhase.Active;

            float t = Mathf.Repeat(clock, Length(idle, telegraph, active));
            if (t < idle) return TrapPhase.Idle;

            return t < idle + Mathf.Max(MinTelegraph, telegraph) ? TrapPhase.Telegraph : TrapPhase.Active;
        }

        /// <summary>
        /// 한 번 맞은 몸이 다시 맞기까지의 시간. 0으로 저작하면 "켜질 때마다 한 번"이다 —
        /// 늘 켜진 함정은 다시 켜질 일이 없으므로 하한 간격으로 되풀이한다.
        /// </summary>
        public static float RepeatAfter(float hitInterval, bool alwaysOn)
        {
            if (alwaysOn) return Mathf.Max(MinRepeat, hitInterval);

            return hitInterval > 0f ? hitInterval : float.PositiveInfinity;
        }
    }

    /// <summary>
    /// 함정이 적에게 어떻게 듣는가. <b>적은 함정을 모른다</b> — 피하지 않고 밟는다(장애물 · 파괴물만 돌아간다).
    /// 확정 규칙은 docs/Room_Prop_Rules.md.
    /// </summary>
    public static class TrapVictimRules
    {
        /// <summary>
        /// 피해만 주고 행동은 안 끊는가.
        /// 늘 켜진 함정은 그 위에서 차례를 기다리는 적을 끝없이 굳히고, 보스는 패턴이 끊기면 안 된다.
        /// </summary>
        public static bool DamageOnly(bool isEnemy, bool isBoss, bool alwaysOn)
            => isEnemy && (isBoss || alwaysOn);

        /// <summary>피해 배율. 늘 켜진 함정이 적에게 줄 때만 줄인다 — 가만히 둬도 적이 혼자 죽는 것을 막는다.</summary>
        public static float DamageScale(bool isEnemy, bool alwaysOn, float alwaysOnEnemyScale)
            => isEnemy && alwaysOn ? Mathf.Clamp01(alwaysOnEnemyScale) : 1f;
    }

    /// <summary>기믹이 차지하는 바닥의 계산.</summary>
    public static class RoomPropRules
    {
        /// <summary>기믹 한 변의 하한. 0이면 있는데 안 닿는 기믹이 된다.</summary>
        public const float MinSize = 0.1f;

        /// <summary>중심과 크기(x 가로 · y 깊이)가 차지하는 바닥.</summary>
        public static RoomRect Footprint(Vector3 center, Vector2 size)
        {
            float hx = Mathf.Max(MinSize, size.x) * 0.5f;
            float hz = Mathf.Max(MinSize, size.y) * 0.5f;
            return new RoomRect(center.x - hx, center.x + hx, center.z - hz, center.z + hz);
        }

        public static bool Contains(in RoomRect area, Vector3 point)
            => point.x >= area.MinX && point.x <= area.MaxX && point.z >= area.MinZ && point.z <= area.MaxZ;

        /// <summary>기믹이 방 안에 다 들어가는가. 방이 좁아지는 칸에서 벽에 파묻히는 배치를 잡는다.</summary>
        public static bool FitsIn(in RoomRect room, in RoomRect prop)
            => prop.MinX >= room.MinX && prop.MaxX <= room.MaxX && prop.MinZ >= room.MinZ && prop.MaxZ <= room.MaxZ;

        /// <summary>
        /// 함정이 이 몸을 때리는가. 발이 함정 위에 있고, <b>뛰어넘는 중이 아니어야</b> 한다.
        /// </summary>
        public static bool TrapTouches(in RoomRect area, Vector3 ground, float height, float reach)
            => height <= reach && Contains(area, ground);
    }
}
