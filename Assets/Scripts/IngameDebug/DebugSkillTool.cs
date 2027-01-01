#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

namespace Prototype
{
    /// <summary>전투 디버그의 스킬 탭이 하는 일. 런의 보유 스킬을 실제로 바꾸고, 평타 발동과 같은 길로 바로 시전한다.</summary>
    internal static class DebugSkillTool
    {
        internal const int MaxLevel = 10;

        internal static int LevelOf(RunProgression run, SkillData skill)
            => SkillFusion.FromCount(run.CountOf(RunSkills.KeyOf(skill))).level;

        /// <summary>합성 레벨을 한 단계 올리거나 내린다. 0레벨이면 안 가진 것이라 총공격 칸에서도 빠진다.</summary>
        internal static void Step(RunProgression run, SkillData skill, bool up)
        {
            int level = LevelOf(run, skill) + (up ? 1 : -1);
            if (level < 0 || level > MaxLevel) return;

            int count = level == 0 ? 0 : 1 << (level - 1);   // 그 레벨이 되는 가장 적은 개수
            run.AddSkill(skill, count - run.CountOf(RunSkills.KeyOf(skill)));
        }

        /// <summary>확률과 쿨타임을 건너뛰고 지금 시전한다. 안 가진 스킬은 1레벨로 친다.</summary>
        /// <returns>화면에 띄울 결과. 못 냈으면 그 이유다.</returns>
        internal static string Cast(RunProgression run, SkillData skill)
            => Cast(Object.FindAnyObjectByType<CombatCoordinator>(), run, skill);

        internal static string Cast(CombatCoordinator coordinator, RunProgression run, SkillData skill)
        {
            if (coordinator == null) return "전투 씬에서만 시전할 수 있다";

            Ally caster = coordinator.ResolveCaster(skill.role);
            if (caster == null) return $"{RoleNames.Of(skill.role)} 동료가 파티에 없다";
            if (coordinator.Director == null || coordinator.Phase != TacticPhase.RealTime || TimeControl.IsFrozen || Time.timeScale <= 0f)
                return "총공격 중이거나 시간이 멈춰 있다";
            if (coordinator.Director.IsCasterBusy(caster)) return $"{RoleNames.Of(skill.role)} 동료가 아직 시전 중이다";
            if (BattleRegistry.AliveEnemyCount() == 0) return "맞을 적이 없다";

            int level = Mathf.Max(1, LevelOf(run, skill));
            CastTicket ticket = coordinator.Director.Cast(
                new CastRequest(caster, skill, caster.AutoTarget(skill), SkillFusion.DamageMul(level)));
            return ticket != null ? $"{skill.skillName} Lv{level} 시전" : "시전이 접수되지 않았다";
        }
    }
}
#endif
