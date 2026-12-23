using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 씬에 서 있는 파티의 몸과 런 기록(<see cref="PartyState"/>) 사이. 전투 칸 · 비전투 칸 · 회복(<see cref="PartyHeal"/>)이 같이 쓴다 —
    /// 각자 들고 있으면 한쪽만 고쳐진다.
    /// </summary>
    public static class PartyBodies
    {
        /// <summary>몸 → 기록. 몸이 아직 씬에 있을 때 부른다.</summary>
        public static void Capture()
        {
            // <b>비활성까지 본다.</b> 인자 없는 FindAnyObjectByType 은 비활성 GameObject 를 거르므로,
            // 주인공이 꺼져 있는 순간이면 null 이 온다. 주인공 하나를 못 찾은 대가로
            // <b>파티 다섯 명분 기록이 통째로 날아간다</b> — PartyState.Capture 가 주인공을 통해
            // 동료를 훑기 때문이다.
            Player[] found = Object.FindObjectsByType<Player>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            if (found.Length == 0)
            {
                Debug.LogError("[Party] Player 를 못 찾아 파티 상태를 못 찍었다 — " +
                               "이 방에서 바뀐 체력이 다음 방으로 이어지지 않는다.");
                return;
            }

            RunProgression.Current.Party.Capture(found[0]);
        }

        /// <summary>기록 → 몸. 기록을 바꾼 뒤(모닥불 · 이벤트 · 음식) 화면의 체력바도 따라오게.</summary>
        public static void Restore()
        {
            PartyAssembler assembler = Object.FindAnyObjectByType<PartyAssembler>();
            if (assembler != null) assembler.RestoreFromRecord();
        }

        /// <summary>
        /// 파티가 전멸했는가. <b>명부에 묻고</b>, 명부가 없는 씬에서만 등록 목록으로 떨어진다.
        /// 어느 쪽을 믿을지는 <see cref="StageOutcomeRules.PartyWiped"/>가 정한다.
        /// </summary>
        public static bool Wiped(PartyRoster party)
            => StageOutcomeRules.PartyWiped(
                party != null ? party.Roster.Count : 0,
                party != null ? party.AliveCount : 0,
                BattleRegistry.AliveAllyCount());
    }
}
