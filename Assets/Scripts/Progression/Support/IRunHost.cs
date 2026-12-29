// 런의 주인(GameManager · App 층)이 넘겨주는 것. 런 데이터 · 전투 · 파티 조립은 이것만 알고
// GameManager를 모른다. 비어 있으면(스테이지 씬 단독 재생) 각자 단독 기본값으로 돈다.
namespace Prototype
{
    public interface IRunHost
    {
        /// <summary>지금 굴러가는 런.</summary>
        RunProgression Run { get; }

        /// <summary>전투 시작 시 보유 스킬을 어떻게 채우는가.</summary>
        SkillStartupMode SkillStartupMode { get; }

        /// <summary>파티 선택 화면에서 고른 조합. 안 골랐으면 null.</summary>
        PartyLoadout Loadout { get; }
    }

    /// <summary>구현이 꽂히는 자리. GameManager가 Awake에서 꽂고 OnDestroy에서 뺀다.</summary>
    public static class RunHost
    {
        public static IRunHost Current { get; set; }
    }

    // ══ SkillStartupMode ═══════════════════════════════════════════

    /// <summary>
    /// 전투를 <b>어떤 시작 스킬로 시작하는가</b>. 런의 첫 전투 씬에서 한 번만 정해진다
    /// (<see cref="RunProgression.SkillsSeeded"/>), 그 뒤로는 런 보유 스킬이 그대로 이어진다.
    ///
    /// <see cref="Empty"/>는 <b>디버그용</b>이다.
    /// </summary>
    public enum SkillStartupMode
    {
        /// <summary>파티 4명의 장착 스킬. 게임의 실제 시작이다.</summary>
        Party,

        /// <summary>
        /// <b>테스트 모드</b> — 0개로 시작한다. 스킬은 오직 보상 상자로만 들어온다.
        /// 성장 곡선과 보상만 떼어 볼 때 쓴다.
        /// </summary>
        Empty,
    }
}
