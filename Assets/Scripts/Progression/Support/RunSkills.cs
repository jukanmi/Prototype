using System;
using System.Collections.Generic;

namespace Prototype
{
    /// <summary>
    /// 한 런의 보유 스킬과 총공격 슬롯 상태. <see cref="RunProgression"/>이 소유하며, 씬을 넘어 살아남는다.
    ///
    /// 스킬은 <b>키:개수</b>로만 저장하고(합성 레벨은 <see cref="SkillFusion"/>이 개수에서 계산),
    /// <see cref="KeyOf(SkillData)"/>를 유일한 키 창구로 둔다 — 추후 <see cref="SkillData"/>에
    /// 불변 ID가 추가되면 그 한 곳만 바꿔 저장 · 조회 · 슬롯을 일괄 전환할 수 있다.
    /// </summary>
    public sealed class RunSkills
    {
        /// <summary>총공격 슬롯 수.</summary>
        public const int AssaultSlotCount = 4;

        /// <summary>보유 스킬. 키 → 개수.</summary>
        private readonly Dictionary<string, int> counts = new Dictionary<string, int>();

        /// <summary>키 → 에셋. 저장 대상이 아니라 이번 세션에 본 에셋을 되찾는 조회용이다.</summary>
        private readonly Dictionary<string, SkillData> lookup = new Dictionary<string, SkillData>();

        /// <summary>총공격 슬롯(스킬 키). 빈 칸은 null. 뒤 칸이 앞으로 당겨지지 않는다.</summary>
        private readonly string[] assaultSlots = new string[AssaultSlotCount];

        /// <summary>
        /// 스킬을 구분하는 키. 현재는 <see cref="SkillData.skillName"/>을 쓴다.
        /// 추후 SkillData에 불변 ID가 추가되면 이 한 곳만 바꾸면 저장 · 조회 · 슬롯이 전부 전환된다.
        /// </summary>
        public static string KeyOf(SkillData data)
            => data != null && !string.IsNullOrEmpty(data.skillName) ? data.skillName : null;

        /// <summary>보유 스킬이 하나라도 있는가.</summary>
        public bool HasAny => counts.Count > 0;

        /// <summary>
        /// 시작 스킬이 이미 정해졌는가. <b><see cref="HasAny"/>와 다르다</b> —
        /// 테스트 모드는 0개로 시작하므로, 개수로 판단하면 씬이 바뀔 때마다
        /// "아직 안 짰다"로 보고 파티 스킬을 도로 부어 버린다.
        /// </summary>
        public bool IsSeeded { get; private set; }

        /// <summary>보유 스킬 키 → 개수.</summary>
        public IReadOnlyDictionary<string, int> Counts => counts;

        /// <summary>보유 스킬 종류별 에셋 목록(읽기용 파생 뷰). 개수는 <see cref="CountOf"/>.</summary>
        public IReadOnlyList<SkillData> Owned
        {
            get
            {
                var list = new List<SkillData>(counts.Count);
                foreach (KeyValuePair<string, int> kv in counts)
                {
                    SkillData d = Resolve(kv.Key);
                    if (d != null) list.Add(d);
                }

                return list;
            }
        }

        /// <summary>총공격 슬롯. 길이 <see cref="AssaultSlotCount"/> 고정, 빈 칸은 null.</summary>
        public IReadOnlyList<string> AssaultSlots => assaultSlots;

        /// <summary>보유 스킬이나 총공격 편성이 바뀌면 발화.</summary>
        public event Action OnChanged;

        public int CountOf(string key)
            => key != null && counts.TryGetValue(key, out int n) ? n : 0;

        /// <summary>키로 에셋을 찾는다. 이번 세션에 본 적 없으면 <see cref="SkillCatalog"/>에서 찾는다.</summary>
        public SkillData Resolve(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (lookup.TryGetValue(key, out SkillData d) && d != null) return d;

            SkillCatalog catalog = SkillCatalog.Get();
            if (catalog != null)
                foreach (SkillData s in catalog.Skills)
                    if (KeyOf(s) == key)
                    {
                        lookup[key] = s;
                        return s;
                    }

            return null;
        }

        /// <summary>스킬을 <paramref name="count"/>개 더한다(음수면 뺀다). 0 이하가 되면 지우고 총공격 슬롯에서도 뺀다.</summary>
        public void Add(SkillData data, int count = 1)
        {
            if (!AddCore(data, count)) return;
            OnChanged?.Invoke();
        }

        /// <summary>
        /// 스킬 하나를 <b>개수째 전부</b> 지우고 총공격 편성에서도 뺀다(UC16). 다른 스킬과 뒤 칸은 그대로다.
        /// 안 가진 스킬이면 거짓이고 아무 일도 없다.
        /// </summary>
        public bool Remove(string key)
        {
            if (key == null || !counts.Remove(key)) return false;

            ClearSlotsOf(key);
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>한 칸을 채운다(null이면 비운다). 빈 칸을 비워도 뒤 칸은 안 당긴다.</summary>
        public bool SetAssaultSlot(int index, string key)
        {
            if (index < 0 || index >= AssaultSlotCount) return false;
            if (key != null && CountOf(key) <= 0) return false;

            // 한 스킬(합성된 한 장)은 한 슬롯에만 들어간다. 다른 칸에 있던 건 이쪽으로 옮겨 온다.
            if (key != null) ClearSlotsOf(key);

            assaultSlots[index] = key;
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>가장 앞 빈 칸에 넣는다(push_back). 가득 찼으면 -1.</summary>
        public int PushAssaultSlot(string key)
        {
            int slot = PushAssaultSlotCore(key);
            if (slot >= 0) OnChanged?.Invoke();
            return slot;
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
        /// 편집창을 안 열었거나 비워 둔 채 들어가도 총공격이 나간다. 순서는 편집창 목록과 같다(역할 → 키).
        /// </summary>
        public void FillEmptyAssaultSlots()
        {
            var keys = new List<string>();
            foreach (string key in counts.Keys)
                if (!IsInAssaultSlot(key)) keys.Add(key);

            keys.Sort((a, b) =>
            {
                SkillData da = Resolve(a), db = Resolve(b);
                int ra = da != null ? (int)da.role : 99;
                int rb = db != null ? (int)db.role : 99;
                return ra != rb ? ra.CompareTo(rb) : string.CompareOrdinal(a, b);
            });

            bool added = false;
            foreach (string key in keys)
            {
                if (PushAssaultSlotCore(key) < 0) break;   // 가득 찼다
                added = true;
            }

            if (added) OnChanged?.Invoke();
        }

        public bool IsInAssaultSlot(string key)
        {
            if (key == null) return false;
            for (int i = 0; i < AssaultSlotCount; i++)
                if (assaultSlots[i] == key) return true;

            return false;
        }

        /// <summary>
        /// 시작 스킬의 씨를 뿌린다. <b>런에 한 번뿐이다</b> — 두 번째 스테이지에서 다시 뿌리면
        /// 보상으로 얻은 스킬이 지워진다. <paramref name="source"/>가 비어 있어도
        /// "정해졌다"는 사실은 남는다(테스트 모드의 0개 시작).
        /// </summary>
        public bool Seed(IEnumerable<SkillData> source)
        {
            if (IsSeeded) return false;

            IsSeeded = true;

            if (source != null)
                foreach (SkillData d in source)
                {
                    if (!AddCore(d, 1)) continue;

                    // 시작 스킬은 처음부터 총공격에 들어가 있다 — 편집창을 안 열어도 첫 싸움에서 총공격이 나간다.
                    // 같은 스킬은 한 칸, 넘치면 앞에서부터 네 칸.
                    PushAssaultSlotCore(KeyOf(d));
                }

            OnChanged?.Invoke();
            return counts.Count > 0;
        }

        /// <summary>
        /// 런을 떠나기 전(마을)에 편성이 바뀌었다 — 시작 스킬을 지금 편성으로 다시 뿌린다. 씨를 아직 안 뿌렸으면 아무것도 안 한다.
        ///
        /// 남은 동료의 스킬은 총공격 칸을 그대로 지킨다(마을에서 순서를 바꿨을 수 있다). 빠진 동료의 스킬은 칸째 지우고,
        /// 새로 온 동료의 스킬은 앞쪽 빈 칸에 넣는다 — 처음 뿌릴 때(<see cref="Seed"/>)와 같은 규칙이다.
        /// </summary>
        public void Reseed(IEnumerable<SkillData> source)
        {
            if (!IsSeeded) return;

            counts.Clear();

            var keys = new List<string>();
            if (source != null)
                foreach (SkillData d in source)
                {
                    if (!AddCore(d, 1)) continue;
                    keys.Add(KeyOf(d));
                }

            for (int i = 0; i < AssaultSlotCount; i++)
                if (assaultSlots[i] != null && CountOf(assaultSlots[i]) <= 0) assaultSlots[i] = null;

            foreach (string key in keys) PushAssaultSlotCore(key);

            OnChanged?.Invoke();
        }

        /// <summary>고른 스킬 선택지를 보유 스킬에 넣고 그 <see cref="SkillData"/>를 돌려준다.</summary>
        public SkillData Acquire(in SkillOffer pick)
        {
            if (pick.IsEmpty) return null;

            Add(pick.data);
            return pick.data;
        }

        /// <summary>새 런 초기화.</summary>
        public void Clear()
        {
            IsSeeded = false;
            counts.Clear();
            for (int i = 0; i < AssaultSlotCount; i++) assaultSlots[i] = null;
            OnChanged?.Invoke();
        }

        private bool AddCore(SkillData data, int count)
        {
            string key = KeyOf(data);
            if (key == null || count == 0) return false;

            lookup[key] = data;
            int next = CountOf(key) + count;

            if (next > 0) counts[key] = next;
            else
            {
                counts.Remove(key);
                ClearSlotsOf(key);
            }

            return true;
        }

        private int PushAssaultSlotCore(string key)
        {
            if (CountOf(key) <= 0 || IsInAssaultSlot(key)) return -1;

            for (int i = 0; i < AssaultSlotCount; i++)
                if (assaultSlots[i] == null)
                {
                    assaultSlots[i] = key;
                    return i;
                }

            return -1;
        }

        private void ClearSlotsOf(string key)
        {
            for (int i = 0; i < AssaultSlotCount; i++)
                if (assaultSlots[i] == key) assaultSlots[i] = null;
        }
    }
}
