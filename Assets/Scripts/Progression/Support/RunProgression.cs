// 런 진행 — 루트 창구(RunProgression)와 골드 · 노드 계산.
// 세부 상태 조각은 RunWallet.cs · RunRelics.cs · RunScrolls.cs · PartyState.cs에 있다.

using System.Collections.Generic;
using System;
using UnityEngine;

namespace Prototype
{
    // ══ RunProgression ═══════════════════════════════════════════

    /// <summary>
    /// 런 하나가 들고 가는 상태의 루트 창구 — 골드(<see cref="Wallet"/>) · 유물(<see cref="Relics"/>) ·
    /// 스크롤(<see cref="Scrolls"/>) · 파티 상태(<see cref="Party"/>) · 보유 스킬.
    ///
    /// <see cref="UnityEngine.MonoBehaviour"/>가 아니다. 씬 오브젝트를 절대 참조하지 않는
    /// <c>GameManager</c>가 소유하므로, 스테이지 씬이 언로드돼도 여기 든 상태는 살아남는다.
    /// 조각을 가로지르는 규칙(유물의 전투 시작 무료 스크롤, 스크롤의 골드 지급, 진입 스냅샷, 새 런 초기화)만
    /// 여기서 조율하고, 기존 공개 메서드는 각 조각에 위임한다.
    /// </summary>
    public class RunProgression
    {
        /// <summary>보유 스킬. <b>스킬이름:개수</b>로만 저장한다(합성 레벨은 <see cref="SkillFusion"/>이 개수에서 뽑는다).</summary>
        private readonly Dictionary<string, int> skillCounts = new Dictionary<string, int>();

        /// <summary>이름 → 에셋. 저장 대상이 아니라 이번 세션에 본 에셋을 이름으로 되찾는 조회용이다.</summary>
        private readonly Dictionary<string, SkillData> skillLookup = new Dictionary<string, SkillData>();

        /// <summary>총공격 슬롯(스킬 이름). 빈 칸은 null. 뒤 칸이 앞으로 당겨지지 않는다.</summary>
        private readonly string[] assaultSlots = new string[AssaultSlotCount];

        /// <summary>총공격 슬롯 수.</summary>
        public const int AssaultSlotCount = 4;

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
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => standalone = null;

        private bool suppressEvents;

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
            Wallet = new RunWallet();
            Relics = new RunRelics();
            Scrolls = new RunScrolls(Wallet.Add);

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

        /// <summary>
        /// 런 골드. 전투 칸을 깨면 떨어지는 금화를 주워 들어오고(<see cref="NodeReward.gold"/>)
        /// 상점 · 이벤트 칸에서 나간다. 적을 잡을 때는 안 들어온다.
        /// </summary>
        public int Gold => Wallet.Gold;

        /// <summary>
        /// 보유 스킬의 종류별 카드 하나씩(읽기용 파생 뷰). 개수는 <see cref="CountOf"/>.
        /// 저장소가 아니다 — 부를 때마다 새로 만든다.
        /// </summary>
        public IReadOnlyList<ComboCard> Cards
        {
            get
            {
                var list = new List<ComboCard>(skillCounts.Count);
                foreach (KeyValuePair<string, int> kv in skillCounts)
                {
                    SkillData d = Resolve(kv.Key);
                    if (d != null) list.Add(new ComboCard(d));
                }

                return list;
            }
        }

        /// <summary>덱에 카드가 한 장이라도 있는가.</summary>
        public bool HasDeck => skillCounts.Count > 0;

        /// <summary>보유 스킬 이름 → 개수.</summary>
        public IReadOnlyDictionary<string, int> SkillCounts => skillCounts;

        /// <summary>총공격 슬롯. 길이 <see cref="AssaultSlotCount"/> 고정, 빈 칸은 null.</summary>
        public IReadOnlyList<string> AssaultSlots => assaultSlots;

        public int CountOf(string skillName)
            => skillName != null && skillCounts.TryGetValue(skillName, out int n) ? n : 0;

        /// <summary>이름으로 에셋을 찾는다. 이번 세션에 본 적 없으면 <see cref="SkillCatalog"/>에서 찾는다.</summary>
        public SkillData Resolve(string skillName)
        {
            if (string.IsNullOrEmpty(skillName)) return null;
            if (skillLookup.TryGetValue(skillName, out SkillData d) && d != null) return d;

            SkillCatalog catalog = SkillCatalog.Get();
            if (catalog != null)
                foreach (SkillData s in catalog.Skills)
                    if (s != null && s.skillName == skillName)
                    {
                        skillLookup[skillName] = s;
                        return s;
                    }

            return null;
        }

        /// <summary>스킬을 <paramref name="count"/>개 더한다(음수면 뺀다). 0 이하가 되면 지운다.</summary>
        public void AddSkill(SkillData data, int count = 1)
        {
            if (data == null || string.IsNullOrEmpty(data.skillName) || count == 0) return;

            skillLookup[data.skillName] = data;
            int next = CountOf(data.skillName) + count;

            if (next > 0) skillCounts[data.skillName] = next;
            else
            {
                skillCounts.Remove(data.skillName);
                ClearSlotsOf(data.skillName);
            }

            OnChanged?.Invoke();
        }

        /// <summary>
        /// 스킬 하나를 <b>개수째 전부</b> 지우고 총공격 편성에서도 뺀다(UC16). 다른 스킬과 뒤 칸은 그대로다.
        /// 안 가진 스킬이면 거짓이고 아무 일도 없다.
        /// </summary>
        public bool RemoveSkill(string skillName)
        {
            if (skillName == null || !skillCounts.Remove(skillName)) return false;

            ClearSlotsOf(skillName);
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>한 칸을 채운다(null이면 비운다). 빈 칸을 비워도 뒤 칸은 안 당긴다.</summary>
        public bool SetAssaultSlot(int index, string skillName)
        {
            if (index < 0 || index >= AssaultSlotCount) return false;
            if (skillName != null && CountOf(skillName) <= 0) return false;

            // 한 스킬(합성된 한 장)은 한 슬롯에만 들어간다. 다른 칸에 있던 건 이쪽으로 옮겨 온다.
            if (skillName != null) ClearSlotsOf(skillName);

            assaultSlots[index] = skillName;
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>가장 앞 빈 칸에 넣는다(push_back). 가득 찼으면 -1.</summary>
        public int PushAssaultSlot(string skillName)
        {
            if (CountOf(skillName) <= 0 || IsInAssaultSlot(skillName)) return -1;

            for (int i = 0; i < AssaultSlotCount; i++)
                if (assaultSlots[i] == null)
                {
                    assaultSlots[i] = skillName;
                    OnChanged?.Invoke();
                    return i;
                }

            return -1;
        }

        /// <summary>두 칸을 맞바꾼다(빈 칸 포함).</summary>
        public void SwapAssaultSlots(int a, int b)
        {
            if (a < 0 || b < 0 || a >= AssaultSlotCount || b >= AssaultSlotCount || a == b) return;

            (assaultSlots[a], assaultSlots[b]) = (assaultSlots[b], assaultSlots[a]);
            OnChanged?.Invoke();
        }

        /// <summary>
        /// 빈 총공격 칸을 슬롯에 없는 보유 스킬로 앞에서부터 채운다. 전투에 들어갈 때 부른다 —
        /// 편집창을 안 열었거나 비워 둔 채 들어가도 총공격이 나간다. 순서는 편집창 목록과 같다(역할 → 이름).
        /// </summary>
        public void FillEmptyAssaultSlots()
        {
            var names = new List<string>();
            foreach (string name in skillCounts.Keys)
                if (!IsInAssaultSlot(name)) names.Add(name);

            names.Sort((a, b) =>
            {
                SkillData da = Resolve(a), db = Resolve(b);
                int ra = da != null ? (int)da.role : 99;
                int rb = db != null ? (int)db.role : 99;
                return ra != rb ? ra.CompareTo(rb) : string.CompareOrdinal(a, b);
            });

            foreach (string name in names)
                if (PushAssaultSlot(name) < 0) break;   // 가득 찼다
        }

        public bool IsInAssaultSlot(string skillName)
        {
            if (skillName == null) return false;
            for (int i = 0; i < AssaultSlotCount; i++)
                if (assaultSlots[i] == skillName) return true;

            return false;
        }

        private void ClearSlotsOf(string skillName)
        {
            for (int i = 0; i < AssaultSlotCount; i++)
                if (assaultSlots[i] == skillName) assaultSlots[i] = null;
        }

        private void ClearSkills()
        {
            skillCounts.Clear();
            for (int i = 0; i < AssaultSlotCount; i++) assaultSlots[i] = null;
        }

        /// <summary>
        /// 시작 덱이 이미 정해졌는가. <b><see cref="HasDeck"/>과 다르다</b> —
        /// 테스트 모드는 0장으로 시작하므로, 장수로 판단하면 씬이 바뀔 때마다
        /// "아직 안 짰다"로 보고 파티 카드 16장을 도로 부어 버린다.
        /// </summary>
        public bool Seeded { get; private set; }

        /// <summary>골드 · 덱 중 무엇이든 바뀌면 발화. UI가 이걸 보고 다시 그린다.</summary>
        public event Action OnChanged;

        // ── 골드 (Wallet 위임) ───────────────────────────

        public void AddGold(int amount) => Wallet.Add(amount);

        /// <summary>
        /// 가진 만큼만 쓴다. 모자라면 한 푼도 안 빠지고 거짓이다 —
        /// 음수 골드를 허용하면 "사지도 못한 카드 값이 빚으로 남는" 상태가 생긴다.
        /// </summary>
        public bool TrySpendGold(int amount) => Wallet.TrySpend(amount);

        // ── 유물 (Relics 위임) ───────────────────────────

        /// <summary>보유 유물이 바뀌면 발화. 서 있는 몸이 스탯을 다시 계산한다(<c>PartyAssembler</c>).</summary>
        public event Action OnRelicsChanged;

        /// <summary>유물을 얻는다. 이미 있거나(겹치지 않는 유물) 한도가 찼으면 거짓이고 아무 일도 없다.</summary>
        /// <param name="maxHeld">보유 한도(<see cref="RelicCatalog.MaxHeld"/>). 0이면 제한 없음.</param>
        public bool AddRelic(RelicData relic, int maxHeld = 0) => Relics.Add(relic, maxHeld);

        /// <summary>
        /// 표(<see cref="RelicCatalog"/>)에서 하나 뽑는다. <b>아직 얻지는 않는다</b> — 한도가 차 있어도 나오고,
        /// 그때는 받는 쪽이 교체 창을 연다. 나올 유물이 없으면 null.
        /// </summary>
        /// <param name="kind">깬 칸. 보스는 보스 등급만, 나머지는 일반 등급만 나온다(<see cref="RelicCatalog.WeightOf"/>).</param>
        public RelicData RollRelic(MapNodeKind kind) => Relics.Roll(kind);

        /// <summary><paramref name="index"/>번째 유물을 버리고 그 자리에 새 유물을 넣는다. 못 바꾸면 거짓이고 아무 일도 없다.</summary>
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

        /// <summary>
        /// 이 조건의 스크롤을 <b>종류마다 하나씩</b> 쓰고, 쓴 것을 돌려준다. 이미 효과가 도는 종류는 아낀다.
        /// 골드 · 최대 체력은 여기서 들어가고, 회복 · 부활은 몸을 아는 쪽이 돌려받은 목록으로 한다.
        /// </summary>
        /// <param name="limit">최대 몇 종류까지. 부활처럼 하나면 되는 조건이 1을 준다.</param>
        /// <param name="when">더 따질 조건. 비우면 전부.</param>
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

        /// <summary>도는 효과를 전부 끝낸다. 칸을 끝낼 때 <c>GameManager</c>가 부른다.</summary>
        public void EndBattle() => Scrolls.EndBattle();

        /// <summary>효과 시간이 흐른다.</summary>
        public void TickScrolls(float dt) => Scrolls.Tick(dt);

        /// <summary>도는 스크롤이 그 효과에 거는 합. 없으면 0.</summary>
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

        // ── 런 덱 ───────────────────────────────────────

        /// <summary>
        /// 시작 덱의 씨를 뿌린다. <b>런에 한 번뿐이다</b> — 두 번째 스테이지에서 다시 뿌리면
        /// 보상으로 얻은 카드가 지워진다. <paramref name="source"/>가 비어 있어도
        /// "정해졌다"는 사실은 남는다(테스트 모드의 0장 덱).
        /// </summary>
        public bool SeedDeck(IEnumerable<ComboCard> source)
        {
            if (Seeded) return false;

            Seeded = true;

            if (source != null)
                foreach (ComboCard c in source)
                {
                    if (c == null || c.Data == null) continue;
                    AddSkill(c.Data);

                    // 시작 스킬은 처음부터 총공격에 들어가 있다 — 편집창을 안 열어도 첫 싸움에서 총공격이 나간다.
                    // 같은 스킬은 한 칸, 넘치면 앞에서부터 네 칸(PushAssaultSlot).
                    PushAssaultSlot(c.Data.skillName);
                }

            OnChanged?.Invoke();
            return skillCounts.Count > 0;
        }

        /// <summary>
        /// 런을 떠나기 전(마을)에 편성이 바뀌었다 — 시작 덱을 지금 편성으로 다시 뿌린다. 씨를 아직 안 뿌렸으면 아무것도 안 한다.
        ///
        /// 남은 동료의 스킬은 총공격 칸을 그대로 지킨다(마을에서 순서를 바꿨을 수 있다). 빠진 동료의 스킬은 칸째 지우고,
        /// 새로 온 동료의 스킬은 앞쪽 빈 칸에 넣는다 — 처음 뿌릴 때(<see cref="SeedDeck"/>)와 같은 규칙이다.
        /// </summary>
        public void ReseedDeck(IEnumerable<ComboCard> source)
        {
            if (!Seeded) return;

            skillCounts.Clear();

            var names = new List<string>();
            if (source != null)
                foreach (ComboCard c in source)
                {
                    if (c == null || c.Data == null) continue;
                    AddSkill(c.Data);
                    names.Add(c.Data.skillName);
                }

            for (int i = 0; i < AssaultSlotCount; i++)
                if (assaultSlots[i] != null && CountOf(assaultSlots[i]) <= 0) assaultSlots[i] = null;

            foreach (string name in names) PushAssaultSlot(name);

            OnChanged?.Invoke();
        }

        /// <summary>
        /// 고른 카드를 런 덱에 넣는다.
        /// 실제로 들어간 카드를 돌려준다 — 부르는 쪽이 <b>같은 인스턴스</b>를 손패에도 꽂는다.
        /// </summary>
        public ComboCard Grant(in SkillOffer pick)
        {
            if (pick.IsEmpty) return null;

            AddSkill(pick.data);
            return new ComboCard(pick.data);
        }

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
                Seeded = false;
                ClearSkills();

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
