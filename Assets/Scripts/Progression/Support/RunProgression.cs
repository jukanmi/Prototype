// 런 진행 — 루트 창구(RunProgression)와 골드 · 노드 계산.
// 세부 상태 조각은 RunSkills.cs · RunWallet.cs · RunRelics.cs · RunScrolls.cs · PartyState.cs에 있다.

using System;
using System.Collections.Generic;

namespace Prototype
{
    // ══ RunProgression ═══════════════════════════════════════════

    /// <summary>
    /// 런 하나가 들고 가는 상태의 루트 창구 — 보유 스킬(<see cref="Skills"/>) · 골드(<see cref="Wallet"/>) ·
    /// 유물(<see cref="Relics"/>) · 스크롤(<see cref="Scrolls"/>) · 파티 상태(<see cref="Party"/>).
    ///
    /// <see cref="UnityEngine.MonoBehaviour"/>가 아니다. 씬 오브젝트를 절대 참조하지 않는
    /// <c>GameManager</c>가 소유하므로, 스테이지 씬이 언로드돼도 여기 든 상태는 살아남는다.
    /// 조각을 가로지르는 규칙(유물의 전투 시작 무료 스크롤, 스크롤의 골드 지급, 진입 스냅샷, 새 런 초기화)만
    /// 여기서 조율하고, 기존 공개 메서드는 각 조각에 위임한다.
    /// </summary>
    public class RunProgression
    {
        /// <summary>총공격 슬롯 수.</summary>
        public const int AssaultSlotCount = RunSkills.AssaultSlotCount;

        /// <summary>
        /// Boot 씬을 거치지 않고 스테이지 씬만 단독으로 켰을 때 쓰는 런.
        ///
        /// <c>GameManager</c>가 없다고 골드 · 보상이 통째로 죽으면 스테이지 하나만 띄워
        /// 감각을 보는 흐름에서 이 시스템을 아예 확인할 수 없다. 대신 씬을 넘어가지 못하므로
        /// 이 런은 그 판에서 끝난다.
        /// </summary>
        private static RunProgression standalone;

        /// <summary>
        /// 지금 굴러가는 런. <c>GameManager</c>가 있으면 그쪽이 주인이다.
        /// <b>절대 null이 아니다</b> — 호출부마다 null 검사를 흩뿌리지 않기 위해서다.
        /// </summary>
        public static RunProgression Current
        {
            get
            {
                IRunHost host = RunHost.Current;
                if (host != null) return host.Run;

                return standalone ?? (standalone = new RunProgression());
            }
        }

        /// <summary>Domain Reload가 꺼져 있으면 static이 플레이 세션을 넘어 살아남는다.</summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => standalone = null;

        private bool suppressEvents;

        /// <summary>보유 스킬과 총공격 4슬롯.</summary>
        public RunSkills Skills { get; }

        /// <summary>골드 지갑.</summary>
        public RunWallet Wallet { get; }

        /// <summary>보유 유물. 얻은 순서대로이고, 겹치는 유물은 개수만큼 들어 있다.</summary>
        public RunRelics Relics { get; }

        /// <summary>버프칸에서 기다리는 스크롤과 활성 스크롤 상태.</summary>
        public RunScrolls Scrolls { get; }

        /// <summary>
        /// 스테이지를 넘어가는 파티의 몸 상태 — 잔여 체력.
        /// 런 상태 조각과 같은 이유로 여기 산다(씬 오브젝트가 아니어야 스테이지를 넘어간다).
        /// </summary>
        public PartyState Party { get; } = new PartyState();

        public RunProgression()
        {
            Skills = new RunSkills();
            Wallet = new RunWallet();
            Relics = new RunRelics();
            Scrolls = new RunScrolls(Wallet.Add);

            Skills.OnChanged += ForwardChanged;
            Wallet.OnChanged += ForwardChanged;
            Relics.OnChanged += ForwardRelicsChanged;
            Scrolls.OnChanged += ForwardScrollsChanged;
            Scrolls.OnFired += fired => OnScrollsFired?.Invoke(fired);
        }

        private void ForwardChanged()
        {
            if (!suppressEvents) OnChanged?.Invoke();
        }

        private void ForwardRelicsChanged()
        {
            if (suppressEvents) return;
            OnRelicsChanged?.Invoke();
            OnChanged?.Invoke();
        }

        private void ForwardScrollsChanged()
        {
            if (suppressEvents) return;
            OnScrollsChanged?.Invoke();
            OnChanged?.Invoke();
        }

        /// <summary>골드 · 스킬 · 유물 · 스크롤 · 부활 중 무엇이든 바뀌면 발화. UI가 이걸 보고 다시 그린다.</summary>
        public event Action OnChanged;

        // ── 스킬 · 총공격 (Skills 위임) ──────────────────

        /// <summary>
        /// 보유 스킬의 종류별 카드 하나씩(읽기용 파생 뷰). 개수는 <see cref="CountOf"/>.
        /// 저장소가 아니다 — 부를 때마다 새로 만든다.
        /// </summary>
        public IReadOnlyList<ComboCard> Cards
        {
            get
            {
                IReadOnlyList<SkillData> owned = Skills.Owned;
                var list = new List<ComboCard>(owned.Count);
                for (int i = 0; i < owned.Count; i++) list.Add(new ComboCard(owned[i]));
                return list;
            }
        }

        /// <summary>보유 스킬이 하나라도 있는가.</summary>
        public bool HasDeck => Skills.HasAny;

        /// <summary>보유 스킬 이름 → 개수.</summary>
        public IReadOnlyDictionary<string, int> SkillCounts => Skills.Counts;

        /// <summary>총공격 슬롯. 길이 <see cref="AssaultSlotCount"/> 고정, 빈 칸은 null.</summary>
        public IReadOnlyList<string> AssaultSlots => Skills.AssaultSlots;

        /// <summary>시작 스킬이 이미 정해졌는가.</summary>
        public bool Seeded => Skills.IsSeeded;

        public int CountOf(string skillName) => Skills.CountOf(skillName);

        public SkillData Resolve(string skillName) => Skills.Resolve(skillName);

        public void AddSkill(SkillData data, int count = 1) => Skills.Add(data, count);

        public bool RemoveSkill(string skillName) => Skills.Remove(skillName);

        public bool SetAssaultSlot(int index, string skillName) => Skills.SetAssaultSlot(index, skillName);

        public int PushAssaultSlot(string skillName) => Skills.PushAssaultSlot(skillName);

        public void SwapAssaultSlots(int a, int b) => Skills.SwapAssaultSlots(a, b);

        public void FillEmptyAssaultSlots() => Skills.FillEmptyAssaultSlots();

        public bool IsInAssaultSlot(string skillName) => Skills.IsInAssaultSlot(skillName);

        public bool SeedDeck(IEnumerable<ComboCard> source) => Skills.Seed(Unwrap(source));

        public void ReseedDeck(IEnumerable<ComboCard> source) => Skills.Reseed(Unwrap(source));

        public ComboCard Grant(in SkillOffer pick)
        {
            SkillData acquired = Skills.Acquire(in pick);
            return acquired != null ? new ComboCard(acquired) : null;
        }

        private static IEnumerable<SkillData> Unwrap(IEnumerable<ComboCard> source)
        {
            if (source == null) return null;

            var list = new List<SkillData>();
            foreach (ComboCard c in source)
                if (c != null && c.Data != null) list.Add(c.Data);

            return list;
        }

        // ── 골드 (Wallet 위임) ───────────────────────────

        /// <summary>
        /// 런 골드. 전투 칸을 깨면 떨어지는 금화를 주워 들어오고(<see cref="NodeReward.gold"/>)
        /// 상점 · 이벤트 칸에서 나간다. 적을 잡을 때는 안 들어온다.
        /// </summary>
        public int Gold => Wallet.Gold;

        public void AddGold(int amount) => Wallet.Add(amount);

        public bool TrySpendGold(int amount) => Wallet.TrySpend(amount);

        // ── 유물 (Relics 위임) ───────────────────────────

        /// <summary>보유 유물이 바뀌면 발화. 서 있는 몸이 스탯을 다시 계산한다(<c>PartyAssembler</c>).</summary>
        public event Action OnRelicsChanged;

        public bool AddRelic(RelicData relic, int maxHeld = 0) => Relics.Add(relic, maxHeld);

        public RelicData RollRelic(MapNodeKind kind) => Relics.Roll(kind);

        public bool ReplaceRelic(int index, RelicData relic) => Relics.Replace(index, relic);

        // ── 스크롤 (Scrolls 위임 · 교차 조율) ────────────

        /// <summary>쓰여서 지금 효과가 도는 스크롤. 같은 종류는 한 번에 하나뿐이다.</summary>
        public IReadOnlyList<ActiveScroll> ActiveScrolls => Scrolls.Active;

        /// <summary>스크롤이 주인공에게 얹은 최대 체력(양).</summary>
        public float BonusMaxHealth => Scrolls.BonusMaxHealth;

        /// <summary>기다리는 스크롤이나 도는 효과가 바뀌면 발화. 서 있는 몸이 스탯을 다시 계산한다(<c>PartyAssembler</c>).</summary>
        public event Action OnScrollsChanged;

        /// <summary>방금 쓰인 스크롤. 화면의 "발동!" 글이 받는다.</summary>
        public event Action<IReadOnlyList<ScrollData>> OnScrollsFired;

        public void AddScroll(ScrollData scroll) => Scrolls.Add(scroll);

        public List<ScrollData> FireScrolls(ScrollTrigger trigger, int limit = int.MaxValue, Predicate<ScrollData> when = null)
            => Scrolls.Fire(trigger, limit, when);

        /// <summary>
        /// 전투가 시작됐다. 기다리던 전투 시작 스크롤을 쓰고, 보유 유물이 정한 개수만큼 무작위로 더 쓴다(보유분은 안 줄어든다).
        /// 지난 전투의 효과는 먼저 지운다 — 같은 칸을 재시작할 때마다 쌓이지 않게.
        /// </summary>
        /// <param name="roll">[0, 1) 난수.</param>
        public List<ScrollData> BeginBattle(IReadOnlyList<ScrollData> pool, Func<float> roll)
        {
            int free = RelicRules.TotalBattleStartScrolls(Relics.Held);
            return Scrolls.BeginBattle(pool, free, roll);
        }

        public void EndBattle() => Scrolls.EndBattle();

        public void TickScrolls(float dt) => Scrolls.Tick(dt);

        public float ScrollTotal(ScrollStat stat) => Scrolls.Total(stat);

        /// <summary>칸에 들어간다. 스크롤과 남은 부활을 적어 둔다. 여기서 지고 재시작하면 <see cref="RestoreScrolls"/>가 이때로 되돌린다.</summary>
        public void MarkScrolls()
        {
            Scrolls.Mark();
            revivesAtEntry = Revives;
        }

        /// <summary>칸을 처음부터 다시 한다 — 체력처럼 스크롤과 남은 부활도 들어올 때로 돌아간다.</summary>
        public void RestoreScrolls()
        {
            Revives = revivesAtEntry;
            Scrolls.Restore();
        }

        // ── 제단 부활 · 본 컷신 ──────────────────────────

        private int revivesAtEntry;

        /// <summary>이번 런에 남은 제단 부활 횟수(<see cref="MetaUpgrade.Revive"/>). 부활 스크롤은 따로 센다.</summary>
        public int Revives { get; private set; }

        /// <summary>제단 부활을 하나 썼다. 화면의 "부활!" 글이 받는다.</summary>
        public event Action OnReviveUsed;

        /// <summary>런을 시작할 때 채운다. <see cref="Reset"/> 뒤에 부른다.</summary>
        public void SetRevives(int count)
        {
            Revives = Math.Max(0, count);
            OnChanged?.Invoke();
        }

        /// <summary>하나 쓴다. 남은 것이 없으면 거짓.</summary>
        public bool TryUseRevive()
        {
            if (Revives <= 0) return false;

            Revives--;
            OnReviveUsed?.Invoke();
            OnChanged?.Invoke();
            return true;
        }

        private readonly HashSet<string> seenCutscenes = new HashSet<string>();

        /// <summary>이번 런에서 본 컷신인가. 지고 같은 칸을 다시 해도 또 나오지 않게 한다.</summary>
        public bool SawCutscene(string id) => seenCutscenes.Contains(id);

        public void MarkCutscene(string id) => seenCutscenes.Add(id);

        /// <summary>새 런. <c>GameManager.StartNewRun</c>이 부른다.</summary>
        public void Reset()
        {
            suppressEvents = true;
            try
            {
                seenCutscenes.Clear();
                Wallet.Clear();
                Skills.Clear();

                // 빠뜨리기 쉬운 자리다 — 안 비우면 새 런이 지난 런의 깎인 체력을 물고 시작한다.
                Party.Clear();

                Relics.Clear();
                Revives = 0;
                revivesAtEntry = 0;
                Scrolls.Clear();
            }
            finally
            {
                suppressEvents = false;
            }

            OnRelicsChanged?.Invoke();
            OnScrollsChanged?.Invoke();
            OnChanged?.Invoke();
        }
    }

    // ══ GoldRules ═══════════════════════════════════════════

    /// <summary>
    /// 골드 계산. 얼마를 벌고 쓰는지는 스테이지 에셋에 있다(<see cref="RunStageData"/>).
    ///
    /// 값을 고칠 때는 일반 전투 한 번으로 스킬 하나를 못 사게 둔다 — 매 판 하나씩 사지면 상점이 보상 상자의 복사본이 된다.
    /// </summary>
    public static class GoldRules
    {
        /// <summary>
        /// 상점 물건 하나의 값. 유산 제단의 상점 할인이 걸린다(<see cref="MetaRules.ShopDiscountPercent"/>).
        /// </summary>
        public static int PriceNow(int basePrice)
            => MetaRules.Discounted(basePrice,
                                    MetaRules.ShopDiscountPercent(MetaProgression.Current.LevelOf(MetaUpgrade.ShopDiscount)));
    }

    // ══ NodeRules ═══════════════════════════════════════════

    /// <summary>
    /// 비전투 노드의 계산. 숫자는 스테이지 에셋에 있다(<see cref="RunStageData"/>).
    /// </summary>
    public static class NodeRules
    {
        /// <summary>휴식 회복 비율 — 스테이지의 값 + 유산 제단 강화(<see cref="MetaRules.RestHealBonus"/>).</summary>
        public static float RestHealRatio(RestData rest)
            => rest.healRatio + MetaRules.RestHealBonus(MetaProgression.Current.LevelOf(MetaUpgrade.RestHeal));
    }
}
