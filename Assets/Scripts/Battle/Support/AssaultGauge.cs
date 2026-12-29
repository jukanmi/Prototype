using System.Collections.Generic;

namespace Prototype
{
    /// <summary>
    /// 총공격 게이지와, 게이지를 채워 주는 보상 규칙. <see cref="BulletTimeController"/>가 소유한다.
    /// 총공격을 <b>낼지</b>는 게이지가 가득 찼는지만 여기서 보고,
    /// 나머지(콤보가 도는 중인가 · 주인공이 살아 있나)는 컨트롤러가 본다. 값은 <see cref="AssaultGaugeBalance"/>가 든다.
    /// </summary>
    public sealed class AssaultGauge
    {
        private readonly AssaultGaugeBalance numbers = Balance.Get<AssaultGaugeBalance>();
        private readonly UnityEngine.Object logContext;

        /// <summary>평타 적중 보상을 이미 받은 평타 번호. 한 대가 여럿을 맞혀도 한 번만 주려고 든다.</summary>
        private readonly BasicHitLedger basicHitLedger = new BasicHitLedger();

        public AssaultGauge(UnityEngine.Object logContext = null)
        {
            this.logContext = logContext;
            Gauge = new Energy(EnergyType.BulletTimeGauge, numbers.Max);
        }

        public Energy Gauge { get; }

        /// <summary>게이지가 차는 속도 배율. 자연 회복과 모든 보상에 걸린다. 스크롤이 올린다.</summary>
        public float ChargeScale { get; set; } = 1f;

        /// <summary>가득 찼는가. 총공격은 이때만 나간다.</summary>
        public bool IsReady => Gauge.Ratio >= 1f;

        public void Tick(float dt) => Gauge.Recover(numbers.Regen * dt * ChargeScale);

        /// <summary>총공격을 내며 게이지를 비운다.</summary>
        public void Spend() => Gauge.Lose(Gauge.MaxValue);

        // ── 보상 ─────────────────────────────────────────

        /// <summary>
        /// 이 몸의 행동이 총공격 게이지를 채우는가. 아군 진영만 — 적의 패링 · 평타는 보상이 아니다.
        /// </summary>
        public static bool EarnsGauge(Entity actor) => actor != null && actor.Faction == Faction.Ally;

        /// <summary>
        /// 평타 적중이 보상감인가. 때린 쪽이 아군이고 <b>맞은 쪽이 적</b>이어야 한다.
        /// 히트박스가 이미 같은 진영을 거르지만, 진영을 모르는 몸(허수아비 · 파괴물)까지 치지 않게 한 번 더 본다.
        /// </summary>
        public static bool EarnsBasicHitGauge(Entity attacker, Entity victim)
            => EarnsGauge(attacker) && victim != null && victim.Faction == Faction.Enemy;

        /// <summary>
        /// 대시 패링 보상. 막은 쪽이 아군일 때만 준다 —
        /// 적이 패링했는데 플레이어 게이지가 차면 안 된다.
        /// </summary>
        public void RewardParry(Combat defender)
        {
            if (defender == null || !EarnsGauge(defender.Owner)) return;

            float reward = numbers.ParryReward * ChargeScale;
            Gauge.Recover(reward);

            BattleLog.Log(LogCategory.Combo,
                $"{BattleLog.Name(defender.Owner)} 패링 보상 — 게이지 +{reward:0.#} " +
                $"({Gauge.Ratio * 100f:0}%)", logContext);
        }

        /// <summary>
        /// 평타 적중 보상. 한 대당 한 번 — 같은 번호로 두 번째 적을 맞힌 건 장부가 거른다.
        /// 로그는 남기지 않는다. 연타마다 한 줄씩 쌓여 전투 로그가 묻힌다.
        ///
        /// 보상받을 적중으로 인정됐으면 true. 게이지 보상이 0이어도 인정은 한다 —
        /// 평타 적중 스킬 발동(<see cref="BasicSkillTrigger"/>)이 같은 기준을 쓴다.
        /// </summary>
        public bool RewardBasicHit(Combat attacker, Combat victim, int swing)
        {
            if (attacker == null || victim == null) return false;
            if (!EarnsBasicHitGauge(attacker.Owner, victim.Owner)) return false;
            if (!basicHitLedger.TryClaim(attacker, swing)) return false;

            if (numbers.BasicHitReward > 0f) Gauge.Recover(numbers.BasicHitReward * ChargeScale);
            return true;
        }
    }

    // ══ BasicHitLedger ══════════════════════════════════════════════
    /// <summary>
    /// 평타 한 대당 보상을 한 번만 내주는 장부. 순수 규칙이라 씬 없이 테스트한다.
    ///
    /// 한 대가 적 여럿을 베거나 관통하면 적중 신호가 같은 번호(<see cref="HitData.basicSwing"/>)로
    /// 여러 번 온다. 그중 첫 번째만 통과시킨다.
    ///
    /// <b>때린 몸마다 마지막 번호 하나만 기억한다.</b> 한 몸의 평타는 한 대씩 차례로 나가므로
    /// 새 번호가 오면 앞 대는 끝난 것이다 — 번호를 전부 쌓아 둘 필요가 없다.
    /// 전역 하나로 두면 두 동료의 평타가 섞여 들어올 때 앞 대의 두 번째 적중이 다시 보상을 받는다.
    /// </summary>
    public sealed class BasicHitLedger
    {
        private readonly Dictionary<object, int> lastClaimed = new Dictionary<object, int>();

        /// <summary>이 몸의 이 평타가 처음 보상을 청구하면 true. 평타 번호 0(평타 아님)은 늘 거절한다.</summary>
        public bool TryClaim(object attacker, int swing)
        {
            if (attacker == null || swing == 0) return false;

            if (lastClaimed.TryGetValue(attacker, out int last) && last == swing) return false;

            lastClaimed[attacker] = swing;
            return true;
        }
    }
}
