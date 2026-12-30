using System.Collections.Generic;

namespace Prototype
{
    /// <summary>
    /// 전투 시작 시 파티 동료가 장착한 스킬을 수집해 <see cref="RunProgression"/>에 첫 씨앗을 뿌린다.
    /// 옛 덱 · 손패 · 버린 더미(<c>CardSupply</c>) 없이 <see cref="SkillData"/>만 다룬다.
    /// </summary>
    public static class PartySkillSeeder
    {
        /// <summary>파티 동료들이 장착한 유효 스킬 전부. <see cref="SkillData"/>가 비어 있는 칸은 세어서 제외한다.</summary>
        public static List<SkillData> CollectPartySkills(Player player, out int emptyCount)
        {
            emptyCount = 0;
            var skills = new List<SkillData>(PartyLoadout.MaxMembers * Ally.EquipSlots);
            if (player == null) return skills;

            foreach (Ally a in player.Party)
            {
                if (a == null) continue;

                foreach (ComboCard c in a.Equipped)
                {
                    if (c == null) continue;
                    if (c.Data == null)
                    {
                        emptyCount++;
                        continue;
                    }

                    skills.Add(c.Data);
                }
            }

            return skills;
        }

        /// <summary>
        /// 런 보유 스킬이 아직 초기화되지 않았을 때 한 번만 시작 스킬을 채운다.
        /// <see cref="SkillStartupMode.Empty"/>면 빈 상태로 시드해 보상 상자로만 스킬이 들어오게 둔다.
        /// </summary>
        public static void SeedIfNeeded(Player player, SkillStartupMode mode, RunProgression run,
                                        UnityEngine.Object logContext = null)
        {
            if (player == null || run == null) return;

            List<SkillData> partySkills = CollectPartySkills(player, out int empty);
            bool seeded = run.SeedSkills(mode == SkillStartupMode.Empty ? null : partySkills);

            if (seeded)
                BattleLog.Log(LogCategory.Combo,
                    $"시작 스킬 구성 완료 — {run.OwnedSkills.Count}종 (모드 {mode})", logContext);

            if (empty > 0)
                BattleLog.Warn(LogCategory.Combo,
                    $"<b>SkillData가 비어 있는 장착 스킬 {empty}개를 제외했다.</b> " +
                    "Ally 인스펙터의 Equipped 항목에 스킬 에셋을 지정할 것.", logContext);
        }
    }
}
