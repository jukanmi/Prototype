using System;
using System.Collections.Generic;

namespace Prototype
{
    /// <summary>상점 구매·삭제 시도 결과.</summary>
    public enum ShopBuyStatus
    {
        Ok,
        Unavailable,
        InsufficientGold,
    }

    /// <summary>
    /// 상점 한 번 방문의 진열 · 할인 가격 · 재고 · 구매 규칙. 순수 클래스라 창 없이 검증한다(<c>ShopStockTests</c>).
    ///
    /// 값을 고칠 때는 일반 전투 한 번으로 스킬 하나를 못 사게 둔다 — 매 판 하나씩 사지면 상점이 보상 상자의 복사본이 된다.
    /// </summary>
    public sealed class ShopStock
    {
        private readonly List<SkillOffer> offers;
        private readonly bool[] sold;

        public IReadOnlyList<SkillOffer> Offers => offers;
        public int SkillPrice { get; }
        public int FoodPrice { get; }
        public float FoodHealRatio { get; }
        public int FoodLeft { get; private set; }
        public int RemovePrice { get; }
        public int RemoveLeft { get; private set; }

        /// <summary>유산 제단의 상점 할인율(%).</summary>
        public static int DiscountPercent(MetaProgression meta)
            => meta != null ? MetaRules.ShopDiscountPercent(meta.LevelOf(MetaUpgrade.ShopDiscount)) : 0;

        /// <summary>할인율을 적용한 상점 가격.</summary>
        public static int PriceOf(int basePrice, int discountPercent)
            => MetaRules.Discounted(basePrice, discountPercent);

        /// <summary>현재 유산 제단 할인을 적용한 상점 가격(<paramref name="meta"/>가 null이면 <see cref="MetaProgression.Current"/>).</summary>
        public static int PriceNow(int basePrice, MetaProgression meta = null)
            => PriceOf(basePrice, DiscountPercent(meta ?? MetaProgression.Current));

        public ShopStock(ShopData shop, IReadOnlyList<SkillData> pool, Func<float> roll, int discountPercent = 0)
        {
            ShopData data = shop ?? new ShopData();
            SkillPrice = PriceOf(data.skillPrice, discountPercent);
            FoodPrice = PriceOf(data.foodPrice, discountPercent);
            FoodHealRatio = data.foodHealRatio;
            FoodLeft = Math.Max(0, data.foodStock);
            RemovePrice = PriceOf(data.removePrice, discountPercent);
            RemoveLeft = Math.Max(0, data.removeStock);

            offers = SkillOfferRules.Build(pool, Math.Max(0, data.skillStock), roll);
            sold = new bool[offers.Count];
        }

        public bool IsSold(int index) => index >= 0 && index < sold.Length && sold[index];

        public bool CanBuySkill(int index, int gold)
            => index >= 0 && index < offers.Count && !sold[index] && gold >= SkillPrice;

        public bool CanBuyFood(int gold) => FoodLeft > 0 && gold >= FoodPrice;

        public bool CanBuyRemoval(int gold) => RemoveLeft > 0 && gold >= RemovePrice;

        /// <summary>진열 스킬 하나를 산다. 실패하면 재고와 <paramref name="run"/>을 바꾸지 않는다.</summary>
        public ShopBuyStatus TryBuySkill(int index, RunProgression run, out SkillData acquired)
        {
            acquired = null;
            if (run == null || index < 0 || index >= offers.Count || sold[index])
                return ShopBuyStatus.Unavailable;

            if (!run.TrySpendGold(SkillPrice))
                return ShopBuyStatus.InsufficientGold;

            acquired = run.AcquireSkill(offers[index]);
            sold[index] = true;
            return ShopBuyStatus.Ok;
        }

        /// <summary>
        /// 음식을 산다 — 골드 차감과 재고 감소만 처리하고 회복 비율을 돌려준다.
        /// 씬에 서 있는 몸의 체력 동기화(<c>PartyHeal.Apply</c>)는 호출부가 수행한다.
        /// </summary>
        public ShopBuyStatus TryBuyFood(RunProgression run, out float healRatio)
        {
            healRatio = 0f;
            if (run == null || FoodLeft <= 0)
                return ShopBuyStatus.Unavailable;

            if (!run.TrySpendGold(FoodPrice))
                return ShopBuyStatus.InsufficientGold;

            FoodLeft--;
            healRatio = FoodHealRatio;
            return ShopBuyStatus.Ok;
        }

        /// <summary>보유 스킬 하나를 골드로 삭제한다. 미보유·품절·잔액 부족 시 아무것도 바꾸지 않는다.</summary>
        public ShopBuyStatus TryRemoveSkill(string skillName, RunProgression run)
        {
            if (run == null || string.IsNullOrEmpty(skillName) || RemoveLeft <= 0 || run.CountOf(skillName) <= 0)
                return ShopBuyStatus.Unavailable;

            if (!run.TrySpendGold(RemovePrice))
                return ShopBuyStatus.InsufficientGold;

            run.RemoveSkill(skillName);
            RemoveLeft--;
            return ShopBuyStatus.Ok;
        }
    }
}
