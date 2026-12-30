// 전투 칸 클리어 보상 — 바닥에 떨어지는 금화 하나와 상자 하나. 상자를 열면 스킬 두루마리 셋 중 하나를 고른다.
// 자리 계산(ClearLootRules)은 순수 함수, 오브젝트를 짓고 줍는 일(ClearLoot)은 그 위에 얹힌다.

using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    // ══ ClearLootRules ═══════════════════════════════════════════

    /// <summary>
    /// 보상이 떨어지는 자리. 순수 함수라 씬 없이 검증한다(<c>ClearLootRulesTests</c>).
    ///
    /// <b>출구선 안쪽에만 놓는다.</b> 출구선(<see cref="StageOutcomeRules.ExitLine"/>)을 넘는 순간 칸이 끝나므로,
    /// 줍다가 그 선을 밟을 자리에 놓이면 주우러 가는 길이 곧 나가는 길이 된다.
    /// </summary>
    public static class ClearLootRules
    {
        /// <summary>금화와 상자 사이의 반 간격.</summary>
        public const float PairHalfGap = 1.1f;

        /// <summary>출구선에서 이만큼 안쪽까지만 놓는다.</summary>
        public const float ExitClearance = 1.6f;

        /// <summary>벽에서 이만큼 떨어뜨린다.</summary>
        public const float WallClearance = 1f;

        /// <summary>
        /// 두루마리 사이 간격. 이름표("[F] 원거리 사격" ≈ 3)가 옆과 안 겹치는 폭이다.
        /// 상호작용 반경(<see cref="SkillRadius"/>)의 두 배보다도 넓어 둘이 같이 안 잡힌다.
        /// </summary>
        public const float SkillGap = 3.2f;

        /// <summary>두루마리 줄이 상자에서 떨어지는 깊이. 화면 아래(카메라 쪽)로 내려 상자와 안 겹친다.</summary>
        public const float SkillRowDepth = 1.4f;

        public const float PickRadius = 1.3f;
        public const float SkillRadius = 0.8f;

        /// <summary>금화와 상자 한가운데 — <paramref name="at"/>(보통 방 한가운데)를 방 안 · 출구선 안쪽으로 민 자리.</summary>
        public static Vector3 Center(Vector3 at, RoomRect room, float exitLine)
        {
            float x = Fit(at.x,
                          room.MinX + WallClearance + PairHalfGap,
                          Mathf.Min(room.MaxX - WallClearance, exitLine - ExitClearance) - PairHalfGap);

            float z = Fit(at.z, room.MinZ + WallClearance, room.MaxZ - WallClearance);
            return new Vector3(x, at.y, z);
        }

        public static Vector3 GoldAt(Vector3 center) => center + Vector3.left * PairHalfGap;

        public static Vector3 ChestAt(Vector3 center) => center + Vector3.right * PairHalfGap;

        /// <summary>
        /// 상자에서 튀어나온 두루마리 <paramref name="count"/>개가 앉을 자리. 상자 앞(카메라 쪽)에 가로로 늘어선다.
        /// 앞이 벽에 막히면 뒤로 놓는다. 줄 전체를 방 · 출구선 안으로 민다.
        /// </summary>
        public static Vector3[] SkillRow(Vector3 chest, RoomRect room, float exitLine, int count)
            => Row(chest, room, exitLine, count, SkillGap, -SkillRowDepth);

        /// <summary>뒷줄(음식 · 스크롤 · 유물) 사이 간격. 두루마리와 같다 — 이름표("[F] 음식 (+20%)")가 옆과 안 겹치는 폭이다.</summary>
        public const float FoodGap = SkillGap;

        /// <summary>음식 줄이 한가운데에서 떨어지는 깊이. 화면 위(안쪽)로 올려 앞쪽 두루마리 줄과 안 겹친다.</summary>
        public const float FoodRowDepth = 1.6f;

        public const float FoodRadius = 0.8f;

        /// <summary>
        /// 음식 · 스크롤 · 유물 <paramref name="count"/>개가 놓일 자리. 금화 · 상자 한가운데(<see cref="Center"/>)의 뒤(안쪽)에 가로로 늘어선다.
        /// 뒤가 벽에 막히면 앞으로 놓는다. 줄 전체를 방 · 출구선 안으로 민다.
        /// </summary>
        public static Vector3[] FoodRow(Vector3 center, RoomRect room, float exitLine, int count)
            => Row(center, room, exitLine, count, FoodGap, FoodRowDepth);

        /// <summary>
        /// <paramref name="anchor"/>에서 z로 <paramref name="depth"/>만큼 떨어진 가로 줄. 그쪽이 벽에 막히면 반대편으로 놓는다.
        /// 줄이 방보다 길면 간격을 좁힌다 — 벽 속이나 출구선 너머에 놓이지 않게.
        /// </summary>
        private static Vector3[] Row(Vector3 anchor, RoomRect room, float exitLine, int count, float gap, float depth)
        {
            var row = new Vector3[Mathf.Max(0, count)];
            if (row.Length == 0) return row;

            float left = room.MinX + WallClearance;
            float right = Mathf.Min(room.MaxX - WallClearance, exitLine - ExitClearance);
            if (row.Length > 1) gap = Mathf.Min(gap, Mathf.Max(0f, right - left) / (row.Length - 1));
            float span = gap * (row.Length - 1) * 0.5f;
            float mid = Fit(anchor.x, left + span, right - span);

            float wanted = anchor.z + depth;
            bool fits = depth < 0f
                ? wanted >= room.MinZ + WallClearance * 0.5f
                : wanted <= room.MaxZ - WallClearance * 0.5f;
            float z = fits ? wanted : anchor.z - depth;

            for (int i = 0; i < row.Length; i++)
                row[i] = new Vector3(mid - span + gap * i, anchor.y, z);

            return row;
        }

        /// <summary>구간 안으로 민다. 구간이 뒤집혔으면(방이 너무 좁다) 가운데로.</summary>
        private static float Fit(float value, float min, float max)
            => min <= max ? Mathf.Clamp(value, min, max) : (min + max) * 0.5f;
    }

    // ══ ClearLoot ═══════════════════════════════════════════

    /// <summary>
    /// 전투 칸을 깨면 <see cref="BattleSceneController"/>가 부른다 — 금화와 상자를 바닥에 놓는다.
    ///
    /// <list type="bullet">
    /// <item><b>금화</b> — 주우면 그 칸의 클리어 골드(<see cref="GoldRules.StageClearReward"/>)가 들어온다.</item>
    /// <item><b>상자</b> — 열면 스킬 두루마리 셋이 튀어나온다(<see cref="CardOfferRules"/>로 뽑는다).
    /// 하나를 주우면 런 덱과 지금 손패에 들어가고 나머지 둘은 사라진다. 상자는 여는 순간 사라진다.</item>
    /// <item><b>음식</b> — 개수는 <see cref="FoodRules.DropCount"/>가 뽑는다. 먹으면 사라지고 파티 전원이 회복한다(<see cref="PartyHeal"/>).</item>
    /// <item><b>스크롤</b> — 확률로 하나(<see cref="ScrollDropRules"/>). 주우면 버프칸에 들어가 조건이 되면 저절로 쓰인다.</item>
    /// <item><b>유물</b> — 보유 한도가 찼을 때만 바닥에 놓인다(자리가 있으면 바로 들어온다). 주우면 교체 창(<see cref="RelicSwapUI"/>)이 뜬다.</item>
    /// </list>
    ///
    /// 줍지 않고 출구로 가도 된다 — 그 보상은 버린 것이다.
    /// </summary>
    public static class ClearLoot
    {
        private static readonly Color GoldTextColor = new Color(1f, 0.86f, 0.35f);
        private static readonly Color SkillTextColor = new Color(0.75f, 0.92f, 1f);

        private const float CoinSize = 0.55f;
        private const float ChestSize = 1.15f;
        private static readonly Color FoodTextColor = new Color(0.55f, 1f, 0.55f);

        private const float ScrollSize = 0.8f;
        private const float FoodSize = 0.6f;
        private const float FlySeconds = 0.45f;

        /// <param name="spot">보상이 놓일 한가운데 — 끝나는 방의 한가운데를 준다.</param>
        /// <param name="gold">금화 하나에 든 골드. 0 이하면 금화를 안 놓는다.</param>
        /// <param name="chest">상자를 놓는가(일반 전투 · 정예).</param>
        /// <param name="elite">정예 칸 — 빨간 상자.</param>
        /// <param name="food">음식 개수 표와 회복량. null이면 음식을 안 놓는다.</param>
        /// <param name="scroll">떨어진 스크롤. 없으면 null.</param>
        /// <param name="relic">한도가 차서 못 들어온 유물. 없으면 null.</param>
        public static void Drop(Vector3 spot, RoomRect room, float exitLine, int gold, bool chest, bool elite,
                                FoodDropTable food, ScrollData scroll, RelicData relic)
        {
            LootArt art = LootArt.Get();
            Vector3 center = ClearLootRules.Center(spot, room, exitLine);

            if (gold > 0) DropGold(ClearLootRules.GoldAt(center), gold, art);

            int foodCount = FoodRules.DropCount(food, Random.value);
            int count = foodCount + (scroll != null ? 1 : 0) + (relic != null ? 1 : 0);
            Vector3[] back = ClearLootRules.FoodRow(center, room, exitLine, count);

            if (foodCount > 0) DropFood(back, foodCount, food.healRatio, art);
            if (scroll != null) DropScroll(back[foodCount], scroll, art);
            if (relic != null) DropRelic(back[count - 1], relic, art);

            if (chest)
            {
                Vector3 at = ClearLootRules.ChestAt(center);
                Sprite closed = art != null ? art.ChestOf(elite, false) : null;

                LootPickup.Create(elite ? "Loot_EliteChest" : "Loot_Chest", at, closed, Color.white, ChestSize, 0f,
                                  "상자", ClearLootRules.PickRadius,
                                  box => OpenChest(box, room, exitLine));
            }

            Debug.Log($"[Loot] 보상 — 금화 {gold} · 상자 {(chest ? (elite ? "정예" : "일반") : "없음")} · 음식 {foodCount} · " +
                      $"스크롤 {(scroll != null ? scroll.Label : "없음")} · 놓인 유물 {(relic != null ? relic.Label : "없음")} @ {center}");
        }

        // ── 음식 ────────────────────────────────────────

        /// <summary>부서진 파괴물 자리에 음식 하나(<see cref="BattleSceneController"/>가 확률을 굴린다). 싸우는 중에도 먹을 수 있다.</summary>
        public static void DropFoodAt(Vector3 at, float healRatio)
        {
            at.y = 0f;
            DropFood(new[] { at }, 1, healRatio, LootArt.Get());
            Debug.Log($"[Loot] 파괴물 — 음식 @ {at}");
        }

        private static void DropFood(Vector3[] seats, int count, float healRatio, LootArt art)
        {
            Sprite sprite = art != null ? (art.food != null ? art.food : art.coin) : null;
            // 그림이 있으면 제 색 그대로, 없으면 원 그림을 음식 색으로 칠한다.
            Color color = art != null && art.food != null ? Color.white
                        : art != null ? art.foodColor : new Color(0.95f, 0.55f, 0.35f);

            for (int i = 0; i < count; i++)
                LootPickup.Create($"Loot_Food_{i}", seats[i], sprite, color, FoodSize, 0.2f,
                                  $"음식 (+{healRatio:0%})", ClearLootRules.FoodRadius,
                                  picked => EatFood(picked, healRatio));
        }

        private static void EatFood(LootPickup food, float healRatio)
        {
            Sfx.Play(SfxId.Food);
            PartyHeal.Apply(healRatio);
            LootPickup.Popup(food.transform.position, $"체력 +{healRatio:0%}", FoodTextColor);

            Debug.Log($"[Loot] 음식 — 파티 체력 +{healRatio:0%}");
            Object.Destroy(food.gameObject);
        }

        // ── 스크롤 · 유물 ───────────────────────────────

        private static void DropScroll(Vector3 at, ScrollData scroll, LootArt art)
        {
            // 아이콘이 아직 없는 스크롤은 스킬 두루마리 그림을 다른 색으로 빌린다.
            bool own = scroll.icon != null;
            LootPickup.Create("Loot_Scroll", at, own ? scroll.icon : art != null ? art.ScrollOf(Role.Wizard) : null,
                              own ? Color.white : UiTheme.Buff, ScrollSize, 0.35f,
                              scroll.Label, ClearLootRules.FoodRadius, picked => PickScroll(picked, scroll));
        }

        private static void PickScroll(LootPickup picked, ScrollData scroll)
        {
            Sfx.Play(SfxId.Pickup);
            RunProgression.Current.AddScroll(scroll);
            PlayLog.ScrollGained(scroll.Label);
            LootPickup.Popup(picked.transform.position, $"{scroll.Label} 획득 — {ScrollText.Trigger(scroll)}에 발동", UiTheme.Buff);

            Debug.Log($"[Loot] 스크롤 — {scroll.Label}");
            Object.Destroy(picked.gameObject);
        }

        private static void DropRelic(Vector3 at, RelicData relic, LootArt art)
        {
            bool own = relic.icon != null;
            LootPickup.Create("Loot_Relic", at, own ? relic.icon : art != null ? art.coin : null,
                              own ? Color.white : RelicText.RarityColor(relic.rarity), ScrollSize, 0.35f,
                              $"유물 — {relic.Label}", ClearLootRules.FoodRadius,
                              picked => RelicSwapUI.Open(relic, result => RelicDecided(picked, relic, result)));
        }

        /// <summary>교체 창이 닫혔다. 결정을 미뤘으면 바닥에 그대로 남아 다시 주울 수 있다.</summary>
        private static void RelicDecided(LootPickup picked, RelicData relic, RelicSwapResult result)
        {
            if (result == RelicSwapResult.Later || picked == null) return;

            if (result == RelicSwapResult.Replaced) Sfx.Play(SfxId.Pickup);
            if (result == RelicSwapResult.Replaced)
                LootPickup.Popup(picked.transform.position, $"유물 — {relic.Label}", UiTheme.Gold);

            Debug.Log($"[Loot] 유물 {relic.Label} — {(result == RelicSwapResult.Replaced ? "교체" : "포기")}");
            Object.Destroy(picked.gameObject);
        }

        private static void DropGold(Vector3 at, int gold, LootArt art)
        {
            Sprite round = art != null ? art.coin : null;
            Color rim = art != null ? art.coinColor : new Color(1f, 0.85f, 0.35f);
            Color face = art != null ? art.coinFaceColor : new Color(0.93f, 0.66f, 0.18f);

            LootPickup coin = LootPickup.Create("Loot_Gold", at, round, rim, CoinSize, 0.25f,
                                                $"금화 {gold}", ClearLootRules.PickRadius,
                                                picked => PickGold(picked, gold));

            // 테두리 안에 한 겹 작은 원 — 납작한 원이 동전으로 읽힌다.
            coin.AddLayer("Face", round, face, 0.68f, true);
            coin.Spinning();
        }

        private static void PickGold(LootPickup coin, int gold)
        {
            Sfx.Play(SfxId.Gold);
            RunProgression.Current.AddGold(gold);
            LootPickup.Popup(coin.transform.position, $"+{gold} 골드", GoldTextColor);

            Debug.Log($"[Loot] 금화 — 골드 +{gold} (누적 {RunProgression.Current.Gold})");
            Object.Destroy(coin.gameObject);
        }

        // ── 상자 ────────────────────────────────────────

        private static void OpenChest(LootPickup box, RoomRect room, float exitLine)
        {
            Sfx.Play(SfxId.ChestOpen);

            // Destroy는 프레임 끝에 일어나 아래에서 box 자리를 읽어도 된다.
            Object.Destroy(box.gameObject);

            LootArt art = LootArt.Get();

            List<CardOffer> offers = CardOfferRules.Build(SkillPool(), () => Random.value);
            if (offers.Count == 0)
            {
                // 표 배선이 빠졌다. 조용히 빈 상자가 되면 원인을 못 찾는다.
                BattleLog.Warn(LogCategory.State,
                    "상자에 넣을 스킬이 없다 — Assets/Data/Resources/SkillCatalog.asset을 확인할 것", box);
                LootPickup.Popup(box.transform.position, "텅 비었다", Color.gray);
                return;
            }

            Vector3 from = box.transform.position;
            Vector3[] seats = ClearLootRules.SkillRow(from, room, exitLine, offers.Count);
            var group = new List<LootPickup>(offers.Count);

            for (int i = 0; i < offers.Count; i++)
            {
                SkillData skill = offers[i].data;
                Color glow = SkillCutinUI.RoleColor(skill.role);
                glow.a = 0.55f;

                LootPickup scroll = LootPickup.Create($"Loot_Skill_{i}", seats[i],
                                                      art != null ? art.ScrollOf(skill.role) : null, Color.white,
                                                      ScrollSize, 0.35f, skill.skillName, ClearLootRules.SkillRadius,
                                                      picked => PickSkill(picked, group));
                scroll.Skill = skill;
                scroll.AddLayer("Glow", art != null ? art.coin : null, glow, 1.25f, false);
                scroll.LaunchFrom(from, FlySeconds + 0.08f * i);

                group.Add(scroll);
            }

            BattleLog.Log(LogCategory.State, $"<b>상자</b> — 두루마리 {offers.Count}개", box);
        }

        /// <summary>
        /// 뽑을 스킬 — <b>파티</b>가 정한다(시전할 동료가 없는 스킬은 빠진다).
        /// 지금 든 카드에서 긁으면 0장으로 시작하는 테스트 모드에서 뽑을 것이 없다.
        /// </summary>
        private static List<SkillData> SkillPool()
        {
            BulletTimeController bulletTime = Object.FindAnyObjectByType<BulletTimeController>();
            return bulletTime != null
                ? bulletTime.AvailableSkillPool()
                : SkillCatalog.Pool(null, RunProgression.Current.Cards);
        }

        private static void PickSkill(LootPickup picked, List<LootPickup> group)
        {
            SkillData skill = picked.Skill;
            Sfx.Play(SfxId.Pickup);

            // 런 덱에 넣고, 들어간 <b>그 카드</b>를 지금 손패에 바로 꽂는다 — 다음 판까지 기다리면 고른 보람이 없다.
            ComboCard granted = RunProgression.Current.Grant(new CardOffer { data = skill });
            BulletTimeController bulletTime = Object.FindAnyObjectByType<BulletTimeController>();
            if (granted != null && bulletTime != null) bulletTime.GrantCard(granted);

            LootPickup.Popup(picked.transform.position, $"{skill.skillName} 획득", SkillTextColor);
            BattleLog.Log(LogCategory.State,
                $"스킬 선택 — {skill.skillName} | 런 덱 {RunProgression.Current.Cards.Count}종", picked);

            foreach (LootPickup other in group)
                if (other != null) Object.Destroy(other.gameObject);

            group.Clear();
        }
    }
}
