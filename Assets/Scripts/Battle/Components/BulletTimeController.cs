using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Prototype
{
    /// <summary>
    /// 전투 지휘 관제탑. 평타 적중 스킬 발동(<see cref="BasicSkillTrigger"/>)과
    /// 총공격(<see cref="AssaultCoordinator"/>) · 전술 페이즈(<see cref="TacticPhase"/>)를 연결한다.
    ///
    /// <list type="bullet">
    /// <item><b>평타 적중 스킬 발동</b> — <see cref="BasicSkillTrigger"/>가 보유 스킬별 개별 확률(<see cref="ISkillTriggerRule"/>) ·
    /// 3타 1.5배(<see cref="Entity.ActiveAttackStage"/>) · 시전 중 동료 제외 · 쿨타임 · 서로 다른 동료 동시 발동을 판정한다.</item>
    /// <item><b>총공격</b> — 게이지가 가득 찼을 때 총공격키(기본 Space)를 눌러야만 나간다(<see cref="TryFireAssault"/>).
    /// 런의 총공격 슬롯 4칸을 왼쪽부터 차례로 실행한다.</item>
    /// <item><b>시작 스킬 시드</b> — <see cref="PartySkillSeeder"/>가 파티 장착 스킬을 <see cref="RunProgression"/>에 한 번만 채운다.</item>
    /// </list>
    ///
    /// <b>Time.timeScale은 쓰지 않는다</b> — 시간 배율은 <see cref="TimeControl"/>만 만진다.
    /// </summary>
    public partial class BulletTimeController : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private Player player;
        [SerializeField] private AssaultRunner executor;

        [Header("시작 스킬")]
        [Tooltip("Start에서 파티 장착 스킬로 런 보유 스킬을 초기화한다.")]
        [FormerlySerializedAs("buildDeckOnStart")]
        [SerializeField] private bool seedSkillsOnStart = true;

        [Tooltip("이 씬만 단독으로 Play할 때 쓰는 시작 스킬 규칙.\n\n" +
                 "Boot 씬을 거쳐 들어오면 GameManager(런의 주인)의 설정이 이긴다 — " +
                 "여기 값은 무시된다. 시작 스킬은 런 단위 결정이라 스테이지마다 다를 수 없다.\n\n" +
                 "· Party — 파티 장착 스킬로 시작. 게임의 실제 시작이다.\n" +
                 "· Empty — 테스트 모드. 0개로 시작해 보상 상자로만 스킬이 들어온다.")]
        [SerializeField] private SkillStartupMode standaloneStartupMode = SkillStartupMode.Party;

        /// <summary>전술 페이즈 기계. 엔티티와 같은 <see cref="StateMachine"/>, 인스턴스만 따로.</summary>
        private StateMachine tactic;
        private RealTimeState realTimeState;
        private ResolveState resolveState;

        private TacticState CurTactic => tactic?.CurState as TacticState;

        private readonly BasicSkillTrigger skillTrigger = new BasicSkillTrigger();
        private AssaultCoordinator assault;

        /// <summary>평타 적중 콜백에서 기록한 타수 단계. 히트박스 처리가 끝난 LateUpdate에 안전하게 발동 판정한다.</summary>
        private readonly List<int> pendingBasicHits = new List<int>(4);

        /// <summary>총공격 큐를 굳혀 둔 채 ResolveState 진입을 기다리는 중. 진입하면 비운다.</summary>
        private List<CastRequest> assaultQueue;

        /// <summary>총공격이 실행 중이다(Resolve 동안).</summary>
        private bool assaultCast;

        // ── 페이즈 · UI 창구 ─────────────────────────────

        public TacticPhase Phase => CurTactic?.Phase ?? TacticPhase.RealTime;

        public Energy Gauge => assault?.Gauge;

        /// <summary>게이지가 가득 찼는지. 적이 있는지, 주인공이 살아 있는지는 안 본다.</summary>
        public bool IsGaugeReady => assault != null && assault.IsReady;

        public CastDirector Director { get; private set; }

        public void SetCastDirector(CastDirector director)
        {
            Director = director;
            if (executor != null) executor.Director = director;
        }

        public void CancelAssistSequence()
        {
            pendingBasicHits.Clear();
            assaultQueue = null;
            assaultCast = false;
            executor?.Abort();
            if (tactic != null) ChangePhase(realTimeState);
        }

        /// <summary>
        /// 파티 명단의 주인을 꽂는다. <see cref="PartyAssembler"/>가 <c>Awake</c>(-200)에서
        /// 부르므로 이 컴포넌트의 <see cref="Awake"/>(0)보다 먼저 도착한다.
        /// </summary>
        public void SetHero(Player hero)
        {
            if (hero != null) player = hero;
        }

        private void Awake()
        {
            assault = new AssaultCoordinator(this);

            if (player == null) player = FindAnyObjectByType<Player>();
            if (executor == null) executor = GetComponentInChildren<AssaultRunner>();

            tactic = new StateMachine { OwnerName = "전술" };
            realTimeState = new RealTimeState(this);
            resolveState = new ResolveState(this);
        }

        private void Start()
        {
            if (seedSkillsOnStart)
                SeedStartingSkills();

            BeginTactic();
        }

        private void OnEnable()
        {
            CombatEvents.OnParried += HandleParried;
            CombatEvents.OnAnyBasicHitLanded += HandleBasicHitLanded;
            CombatEvents.OnAnyHitLanded += TrackRecentTarget;
        }

        private void OnDisable()
        {
            Director?.Abort();
            pendingBasicHits.Clear();
            skillTrigger.ClearCooldowns();
            assault?.ClearTarget();

            CombatEvents.OnParried -= HandleParried;
            CombatEvents.OnAnyBasicHitLanded -= HandleBasicHitLanded;
            CombatEvents.OnAnyHitLanded -= TrackRecentTarget;
        }

        private void Update()
        {
            float dt = TimeControl.DeltaTime;
            skillTrigger.Tick(dt);

            RunProgression run = RunProgression.Current;
            assault.Tick(dt, 1f + run.ScrollTotal(ScrollStat.GaugeCharge));

            // 총공격은 여기서 내지 않는다. 키를 눌렀을 때만 나간다(TryFireAssault).
            tactic.Tick(TimeControl.UnscaledDeltaTime);
        }

        private void LateUpdate()
        {
            if (pendingBasicHits.Count == 0) return;

            for (int i = 0; i < pendingBasicHits.Count; i++)
                TriggerBasicAttackSkills(pendingBasicHits[i]);

            pendingBasicHits.Clear();
        }

        // ── 평타 적중 스킬 발동 ──────────────────────────

        private void HandleParried(Combat defender, Combat attacker) => assault?.RewardParry(defender);

        private void TrackRecentTarget(Combat attacker, Combat victim) => assault?.TrackHit(attacker, victim);

        /// <summary>
        /// 평타 적중. 게이지 보상을 주고(한 대당 한 번), 타수 단계를 기록해 <see cref="LateUpdate"/>에서 스킬 발동을 판정한다.
        /// </summary>
        private void HandleBasicHitLanded(Combat attacker, Combat victim, int swing)
        {
            if (assault == null || !assault.RewardBasicHit(attacker, victim, swing)) return;
            if (Phase != TacticPhase.RealTime || assaultCast || Director == null || TimeControl.Scale <= 0f) return;

            int hitStage = attacker.Owner != null ? attacker.Owner.ActiveAttackStage : 0;
            pendingBasicHits.Add(hitStage);
        }

        /// <summary>기록된 평타 타수 1회에 대해 보유 스킬별 확률 판정과 동시 시전을 수행한다.</summary>
        public int TriggerBasicAttackSkills(int hitStage)
        {
            if (Phase != TacticPhase.RealTime || assaultCast || Director == null || player == null || player.Combat.IsDead)
                return 0;

            float chanceScale = Mathf.Max(0f, 1f + RunProgression.Current.ScrollTotal(ScrollStat.SkillChance));
            List<SkillTriggerHit> hits = skillTrigger.Evaluate(
                RunProgression.Current,
                ResolveCaster,
                Director.IsCasterBusy,
                hitStage,
                chanceScale,
                () => UnityEngine.Random.value);

            int fired = 0;
            for (int i = 0; i < hits.Count; i++)
            {
                SkillTriggerHit hit = hits[i];
                TargetInfo target = hit.Caster.AutoTarget(hit.Skill);
                CastTicket ticket = Director.Cast(new CastRequest(hit.Caster, hit.Skill, target, hit.DamageScale));
                if (ticket == null) continue;

                fired++;
                BattleLog.Log(LogCategory.Combo,
                    $"평타 적중 스킬 발동 — {hit.Skill.skillName} ({hitStage + 1}타)", this);
            }

            return fired;
        }

        // ── 총공격 ───────────────────────────────────────

        /// <summary>
        /// 총공격키(기본 Space)를 눌렀다. 낼 수 있으면 런의 총공격 슬롯 4칸을 왼쪽부터 차례로 발동하고,
        /// 못 내면 그 이유를 돌려준다(<see cref="AssaultRules"/>). 못 냈을 때 게이지는 그대로다.
        /// </summary>
        public AssaultBlock TryFireAssault()
        {
            bool running = Phase != TacticPhase.RealTime || assaultCast || executor == null || executor.IsRunning;
            bool heroDown = player != null && player.Combat.IsDead;

            AssaultBlock block = assault.TryPrepareFire(
                running, heroDown, BattleRegistry.AliveEnemyCount(),
                RunProgression.Current, ResolveCaster, out List<CastRequest> requests);

            if (block != AssaultBlock.None)
            {
                string detail = block == AssaultBlock.Charging ? $" ({(Gauge != null ? Gauge.Ratio : 0f) * 100f:0}%)" : "";
                BattleLog.Log(LogCategory.Assault, $"총공격 안 나감 — {AssaultRules.Describe(block)}{detail}", this);
                return block;
            }

            assaultQueue = requests;
            assaultCast = true;
            BattleLog.Log(LogCategory.Assault, $"<b>총공격 발동</b> — {requests.Count}슬롯", this);
            ChangePhase(resolveState);
            return AssaultBlock.None;
        }

        /// <summary>
        /// 총공격 슬롯 편집창을 연다(E키). 총공격이 도는 중이면 무시한다.
        /// "노드 안 · 싸움 밖"은 편집창이 직접 본다(<see cref="AssaultEditorWindow.CanOpen"/>).
        /// </summary>
        public void OpenAssaultEditor()
        {
            if (Phase != TacticPhase.RealTime || assaultCast) return;
            AssaultEditorWindow.RequestOpen();
        }

        // ── 페이즈 · 파티 조회 · 시작 스킬 ───────────────

        private void ChangePhase(TacticState next) => tactic.ForceChangeState(next);

        private void BeginTactic() => ChangePhase(realTimeState);

        /// <summary>스킬의 직업에 맞는 동료를 찾는다. 스킬은 직업 전용이다.</summary>
        public Ally ResolveCaster(Role role)
        {
            if (player == null) return null;

            foreach (Ally a in player.Party)
                if (a != null && a.Role == role)
                    return a;

            return null;
        }

        private SkillStartupMode StartupMode
            => RunHost.Current != null
                ? RunHost.Current.SkillStartupMode
                : standaloneStartupMode;

        /// <summary>지금 스킬을 시전할 수 있는 직업들(<see cref="ResolveCaster"/>와 같은 규칙).</summary>
        public List<Role> AvailableRoles()
        {
            var roles = new List<Role>(Ally.EquipSlots);
            if (player == null) return roles;

            foreach (Ally a in player.Party)
            {
                if (a == null) continue;
                if (!roles.Contains(a.Role)) roles.Add(a.Role);
            }

            return roles;
        }

        /// <summary>보상 상자가 뽑을 수 있는 스킬 전부(파티 직업 기준).</summary>
        public List<SkillData> AvailableSkillPool()
        {
            List<SkillData> partySkills = player != null ? PartySkillSeeder.CollectPartySkills(player, out _) : null;
            return SkillCatalog.Pool(AvailableRoles(), partySkills);
        }

        /// <summary>파티 장착 스킬을 런 보유 스킬에 시드한다(런 시작 시 한 번만 적용).</summary>
        public void SeedStartingSkills()
            => PartySkillSeeder.SeedIfNeeded(player, StartupMode, RunProgression.Current, this);
    }
}
