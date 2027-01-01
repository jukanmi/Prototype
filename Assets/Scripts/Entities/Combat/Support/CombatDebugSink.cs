using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 전투 디버그 창구. 아래층(Entities · Skill · AI)은 이 인터페이스로만 기록을 남기고,
    /// 위층(IngameDebug)의 CombatDebug가 구현을 꽂는다. 게임 동작은 여기에 기대지 않는다.
    /// </summary>
    internal interface ICombatDebug
    {
        // ── 행동(평타 · 스킬 · 적 패턴). source는 같은 행동을 잇는 열쇠다 ──
        void BeginAction(object source, Entity owner, string label, float windup, float recovery, int stage = -1);
        void ActivateAction(object source);
        void RecoverAction(object source);
        void EndAction(object source);

        // ── 판정 ──
        void OpenHitbox(Attack attack, Collider collider);
        void CloseHitbox(Collider collider);
        void TrackBody(Combat body);
        void UntrackBody(Combat body);

        // ── 피해 ──
        void RecordDamage(Combat attacker, Combat victim, in DamageData data, in DamageRequest request,
                          in DamageResult result, float absorbed, float healthLost);

        // ── 애니메이션 ──
        void SampleClips(EntityAnimator source, Animator animator);
        void StopSamplingClips(EntityAnimator source);
    }

    /// <summary>구현이 꽂히는 자리. 비어 있으면 기록 없이 지나간다.</summary>
    internal static class CombatDebugSink
    {
        internal static ICombatDebug Current { get; set; }
    }
}
