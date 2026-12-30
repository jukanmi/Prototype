using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    // ══ PartyState ═══════════════════════════════════════════

    /// <summary>
    /// 스테이지를 넘어가는 파티의 <b>몸 상태</b> — 잔여 체력.
    ///
    /// <b>왜 필요한가.</b> 스테이지가 바뀌면 씬이 통째로 새로 로드되고, <see cref="Combat"/>가
    /// 프리팹의 <c>maxHealth</c>로 <see cref="Energy"/>를 새로 만든다. 아무것도 안 하면
    /// <b>매 스테이지 전원이 풀피로 돌아온다</b> — 로그라이크식 소모전이 성립하지 않는다.
    ///
    /// <see cref="MonoBehaviour"/>가 아니다. <see cref="RunProgression"/>이 소유하고
    /// <c>GameManager</c>가 Boot 씬에서 들고 있으므로 씬을 넘어 살아남는다 —
    /// 런 덱이 살아남는 것과 정확히 같은 이유다.
    ///
    /// <b>슬롯 번호가 아니라 <see cref="PartyMemberData"/> 에셋을 키로 쓴다.</b>
    /// 편성 순서가 바뀌어도 따라온다.
    ///
    /// <b>동료는 죽지 않는다</b>(<see cref="Combat.AssistInvulnerable"/>). 그래서 생사는 기록하지 않는다.
    /// </summary>
    public class PartyState
    {
        /// <summary>동료별 잔여 체력 비율.</summary>
        private readonly Dictionary<PartyMemberData, float> members = new Dictionary<PartyMemberData, float>();

        /// <summary>주인공의 잔여 체력 비율.</summary>
        public float HeroHpRatio { get; private set; } = 1f;

        /// <summary>한 번이라도 기록했는가. 로그와 디버그용이다.</summary>
        public bool HasSnapshot { get; private set; }

        // ── 읽기 ────────────────────────────────────────

        /// <summary>이 동료가 물고 갈 체력 비율. 기록이 없으면 1(첫 스테이지).</summary>
        public float HpRatioOf(PartyMemberData member)
            => member != null && members.TryGetValue(member, out float ratio) ? ratio : 1f;

        // ── 기록 ────────────────────────────────────────

        /// <summary>
        /// 지금 파티의 상태를 찍는다. <b>스테이지를 넘어가기 직전에</b> 한 번 부른다.
        ///
        /// <b>패배 후 재시작이 저절로 맞는 것도 이 시점 선택 덕분이다.</b> 기록은 클리어할 때만
        /// 남으므로, 지고 나서 같은 스테이지를 다시 하면 <b>그 스테이지를 시작할 때의 기록</b>이
        /// 그대로 다시 읽힌다. 되돌리는 코드가 따로 필요 없다.
        /// </summary>
        public void Capture(Player player)
        {
            if (player == null) return;

            HasSnapshot = true;

            HeroHpRatio = Ratio(player);

            int recorded = 0;
            int skipped = 0;

            foreach (Ally a in player.Party)
            {
                if (a == null) continue;   // 빈 편성 칸

                // 표가 없으면 키가 없어서 기록할 수가 없다 — 그 동료만 조용히 만피로
                // 돌아온다. 로드아웃 배선이 빠졌다는 신호이므로 조용히 넘기지 않는다.
                if (a.Data == null)
                {
                    skipped++;
                    continue;
                }

                Record(a.Data, Ratio(a));
                recorded++;
            }

            if (skipped > 0)
                BattleLog.Warn(LogCategory.State,
                    $"동료 {skipped}명이 PartyMemberData 를 안 물고 있어 상태를 못 찍었다 — " +
                    "그 동료만 다음 스테이지에서 만피로 시작한다. PartyLoadout 배선을 확인할 것.", player);

            BattleLog.Log(LogCategory.State,
                $"파티 상태 기록 — 동료 {recorded}명 · " +
                $"주인공 체력 {HeroHpRatio:P0}", player);
        }

        /// <summary>
        /// 한 명의 체력 비율을 직접 적는다. <see cref="Capture"/>가 쓰는 통로이자
        /// <b>테스트가 들어오는 이음매</b>다. 0은 최소값으로 물린다(<see cref="Ratio"/>와 같은 이유).
        /// </summary>
        public void Record(PartyMemberData member, float hpRatio)
        {
            if (member == null) return;

            HasSnapshot = true;
            members[member] = Mathf.Clamp(hpRatio, 0.01f, 1f);
        }

        /// <summary>
        /// 몸이 없는 곳(휴식 · 이벤트 칸)에서 파티 체력을 한꺼번에 올리거나 내린다.
        ///
        /// <paramref name="roster"/>를 받는 이유 — 한 번도 기록되지 않은 동료(첫 스테이지 전)는
        /// 이 표에 없어서 누구인지 알 수가 없다. 편성을 같이 받아야 그 동료도 깎인다.
        /// 결과는 기록이 되므로 다음 전투의 <see cref="PartyAssembler"/>가 그대로 읽는다.
        ///
        /// 체력은 <b>0으로 떨어지지 않는다</b> — 이벤트가 파티를 죽이는 통로가 되면 안 된다.
        /// </summary>
        public void ChangeHp(float delta, IReadOnlyList<PartyMemberData> roster)
        {
            if (Mathf.Approximately(delta, 0f)) return;

            HeroHpRatio = Mathf.Clamp(HeroHpRatio + delta, 0.01f, 1f);
            HasSnapshot = true;

            if (roster == null) return;

            for (int i = 0; i < roster.Count; i++)
            {
                PartyMemberData m = roster[i];
                if (m == null) continue;

                Record(m, HpRatioOf(m) + delta);
            }
        }

        /// <summary>
        /// 살아 있는 몸의 체력 비율. <b>0을 돌려주지 않는다</b> — 산 캐릭터를 0으로 복원하면
        /// 체력은 비었는데 <see cref="CombatState"/>는 살아 있는, 아무도 못 죽이는 몸이 된다.
        /// </summary>
        private static float Ratio(Entity e)
        {
            if (e == null || e.Combat == null || e.Combat.Health == null) return 1f;
            return Mathf.Clamp(e.Combat.Health.Ratio, 0.01f, 1f);
        }

        /// <summary>새 런. <see cref="RunProgression.Reset"/>이 부른다.</summary>
        public void Clear()
        {
            members.Clear();
            HeroHpRatio = 1f;
            HasSnapshot = false;
        }
    }
}
