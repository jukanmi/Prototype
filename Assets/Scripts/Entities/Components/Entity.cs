using System;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 모든 캐릭터의 뼈대. 상속이 아닌 <b>컴포지션</b>으로 기능을 조립한다.
    /// </summary>
    [RequireComponent(typeof(Physics))]
    [RequireComponent(typeof(Combat))]
    public class Entity : MonoBehaviour
    {
        [SerializeField] private Stats stats = new Stats();
        [SerializeField] private Energies energies = new Energies();

        // ── 평타 ────────────────────────────────────────
        //
        // 값은 전부 BasicAttackProfile 컴포넌트가 든다. 단계 표가 비면 단발이다.
        // 여기 남은 것은 호출부가 계속 Entity 하나만 보게 하는 위임뿐이다 —
        // AttackState · EntityAnimator · EnemyControl 이 프로필을 직접 알 이유가 없다.

        private BasicAttackProfile profileCache;

        /// <summary>
        /// 이 몸의 평타 한 벌. 안 붙어 있으면 null이고, 그 몸은 <b>평타가 없다</b> —
        /// <see cref="Start"/>가 경고를 낸다. 아래 위임들이 전부 null을 견디는 이유가 이것이다.
        /// 조용히 기본값으로 도는 것보다 "안 때린다"가 배선 실수를 빨리 드러낸다.
        ///
        /// <b>캐시를 직렬화하지 않는다.</b> EditMode 테스트가 프리팹 에셋에서 이 API를
        /// 그대로 부르는데(Awake가 안 돈다), 직렬화 필드에 캐시하면 그 조회가
        /// 에셋을 더럽혀 테스트가 프로젝트를 바꾼다.
        /// </summary>
        public BasicAttackProfile AttackProfile
        {
            get
            {
                if (profileCache == null) profileCache = GetComponent<BasicAttackProfile>();
                return profileCache;
            }
        }

        public Attack BasicAttack => AttackProfile != null ? AttackProfile.Hitbox : null;
        public Attack SkillAttack => AttackProfile != null ? AttackProfile.SkillHitbox : null;

        // 1타 기준 값. 적 AI의 예고 타이밍이 읽는다(적은 한 타뿐이다).
        public float BasicAttackWindup => GetBasicStageTiming(0).windup;
        public float BasicAttackActiveEnd => GetBasicStageTiming(0).activeEnd;
        public float BasicAttackTotal => GetBasicStageTiming(0).total;

        /// <summary>평타가 날아가는지. AttackState가 이걸로 갈린다.</summary>
        public bool BasicIsRanged => AttackProfile != null && AttackProfile.IsRanged;

        /// <summary>
        /// 원거리 평타의 유효 사거리. AI가 이 거리에서 멈춰 선다.
        /// 최대 사거리보다 짧게 잡아 가장자리에서 헛쏘지 않게 한다.
        /// </summary>
        public float BasicAttackReach => AttackProfile != null ? AttackProfile.Reach : 0f;

        public float BasicProjectileSpeed => AttackProfile != null ? AttackProfile.ProjectileSpeed : 0f;
        public float BasicProjectileRange => AttackProfile != null ? AttackProfile.ProjectileRange : 0f;
        public int BasicProjectilePierce => AttackProfile != null ? AttackProfile.ProjectilePierce : 0;

        /// <summary>
        /// 평타를 투사체로 바꾼다. EnemyData 주입과 에디터 생성기가 같은 경로를 쓰도록 API로 연다.
        /// </summary>
        public void ConfigureBasicProjectile(Projectile prefab, float speed, float range, int pierce)
            => AttackProfile?.ConfigureProjectile(prefab, speed, range, pierce);

        /// <summary>
        /// 평타 연타 단계를 갈아 끼운다. <c>null</c>이나 빈 배열은 무시한다 —
        /// 표에 안 적었다고 프리팹의 연타가 사라지면 안 된다.
        ///
        /// <b>Awake보다 먼저</b> 불러야 안전하다. <see cref="EntityAnimator"/>가 Awake에서
        /// 1타 클립을 잡아 두고 그 위에 오버라이드를 씌우기 때문이다.
        ///
        /// 적에게는 조용히 무시한다 — 적에게 연타를 먹이는 경로가 데이터 주입으로 열리면 안 된다
        /// (AI는 이어치기를 못 해 1타에서 멈춘다).
        /// </summary>
        public void ConfigureBasicCombo(BasicAttackStage[] stages)
        {
            if (Faction == Faction.Enemy) return;
            AttackProfile?.ConfigureCombo(stages);
        }

        [Header("사망")]
        [Tooltip("쓰러진 채로 남아 있는 시간. 이 뒤에 서서히 사라진다.")]
        [SerializeField] private float despawnDelay = 1f;
        [Tooltip("페이드아웃에 걸리는 시간. 0이면 즉시 사라진다.")]
        [SerializeField] private float despawnFade = 0.5f;

        public float DespawnDelay => despawnDelay;
        public float DespawnFade => despawnFade;

        /// <summary>평타 HitData에 현재 공격력을 실어 새로 만든다. 원본은 건드리지 않는다.</summary>
        public HitData BuildBasicHit() => BuildBasicHit(0);

        /// <summary>
        /// 연타 <paramref name="stage"/>타째의 타격. 단계가 없으면 기본 평타와 같다 —
        /// 무인자 버전이 여기로 위임하므로 원거리 · 공중 평타 호출부는 손댈 필요가 없다.
        ///
        /// <b>부를 때마다 새 평타 한 대로 친다</b> — <see cref="HitData.basicSwing"/>에 새 번호를 찍는다.
        /// 한 대가 적 여럿을 베거나 관통해도 같은 번호를 달고 가므로, 적중 보상을 "한 대당 한 번"으로 셀 수 있다.
        /// </summary>
        public HitData BuildBasicHit(int stage)
        {
            if (AttackProfile == null) return default;

            HitData h = AttackProfile.Build(stats, stage);
            h.basicSwing = ++basicSwingSerial;

            // 달리다 친 1타는 적을 날려 버린다. 모션 · 타이밍은 평타 그대로, 반응만 덮는다.
            if (UsesRunStage(stage))
            {
                h = BasicComboRules.BuildStageHit(in h, in runStage);
            }
            else if (RunAttack && stage == 0 && !BasicIsRanged)
            {
                h.nextState = CombatState.Knockback;
                h.mode = KnockbackMode.Fixed;
                h.fixedDir = Vector3.forward;
                h.pushDistance = RunAttackPush;
                h.airborneHeight = RunAttackLift;
                h.hitStunDuration = Mathf.Max(h.hitStunDuration, 0.6f);
            }

            return h;
        }

        /// <summary>달리는 중인가. <see cref="MoveState"/>가 매 틱 기록하고 나갈 때 지운다.</summary>
        public bool IsRunning { get; set; }

        private BasicAttackStage runStage;
        private bool hasRunStage;

        /// <summary>달리기 공격 전용 모션 · 타이밍 · 반응. clip이 비었으면 무시한다(<see cref="PlayerData.runAttack"/>).</summary>
        public void ConfigureRunAttack(in BasicAttackStage stage)
        {
            runStage = stage;
            hasRunStage = stage.clip != null && stage.total > 0f;
        }

        /// <summary>달리기 공격 1타가 도는 동안의 전진 속도. 아니면 0.</summary>
        public float RunAdvanceSpeed => UsesRunStage(0) ? runStage.advanceSpeed : 0f;

        /// <summary>그 타의 전진 속도 — 달리기 공격이면 그 칸, 아니면 연타 표의 칸. 언제 미는지는 상태가 정한다.</summary>
        public float GetBasicStageAdvance(int stage)
        {
            if (UsesRunStage(stage)) return runStage.advanceSpeed;
            return AttackProfile != null ? AttackProfile.AdvanceFor(stage) : 0f;
        }

        /// <summary>
        /// 그 타의 판정 상자 크기. 배율(<see cref="BasicAttackStage.hitboxScale"/>)을 안 적었으면 zero —
        /// <see cref="Attack.Begin(in HitData, in SkillVfx, Vector3)"/>가 기본 크기로 친다.
        /// </summary>
        public Vector3 GetBasicStageHitbox(int stage)
        {
            float scale = UsesRunStage(stage) ? runStage.hitboxScale
                        : AttackProfile != null ? AttackProfile.HitboxScaleFor(stage) : 0f;

            return scale > 0f && BasicAttack != null ? BasicAttack.DefaultSize * scale : Vector3.zero;
        }

        private bool UsesRunStage(int stage) => hasRunStage && RunAttack && stage == 0 && !BasicIsRanged;

        /// <summary>지금 도는 평타가 달리기 공격인가. 공격 상태가 끝나면 지워진다.</summary>
        public bool RunAttack { get; set; }

        private const float RunAttackPush = 2f;
        private const float RunAttackLift = 1f;

        /// <summary>
        /// 평타 번호표. 전역으로 올린다 — 몸마다 따로 세면 두 동료의 번호가 겹친다.
        /// Domain Reload가 꺼져 static이 살아남아도 상관없다. 겹치지만 않으면 된다.
        /// </summary>
        private static int basicSwingSerial;

        // ── 평타 연타 ────────────────────────────────────

        /// <summary>연타 단계 수. 저작하지 않았으면 1 — 단발이라는 뜻이다.</summary>
        public int BasicComboStageCount => AttackProfile != null ? AttackProfile.StageCount : 1;

        /// <summary>연타를 저작한 몸인지.</summary>
        public bool HasBasicCombo => BasicComboStageCount > 1;

        /// <summary>이 단계에 재생할 클립. 비워 뒀으면 null — 애니메이터가 기본 평타 클립으로 떨어진다.</summary>
        public AnimationClip GetBasicStageClip(int stage)
        {
            if (UsesRunStage(stage)) return runStage.clip;
            return AttackProfile != null ? AttackProfile.ClipFor(stage) : null;
        }

        /// <summary>단계 타이밍. 0으로 비워 둔 값은 기본 평타 값으로 접어서 돌려준다.</summary>
        public BasicAttackTiming GetBasicStageTiming(int stage)
        {
            if (UsesRunStage(stage)) return BasicComboRules.ResolveTiming(in runStage);
            if (AttackProfile != null) return AttackProfile.TimingFor(stage);

            BasicAttackStage none = default;
            return BasicComboRules.ResolveTiming(in none);
        }

        /// <summary>
        /// 지금 도는 평타 한 타의 길이. <see cref="EntityAnimator"/>가 클립 속도를 여기에 맞춘다 —
        /// 고정 <see cref="BasicAttackTotal"/>을 보면 10프레임짜리 마무리가 1타 길이에 우겨넣어져 배속으로 보인다.
        /// </summary>
        public float ActiveAttackTotal { get; private set; }

        /// <summary>지금 도는 단계. 애니메이터가 클립을 고를 때 본다.</summary>
        public int ActiveAttackStage { get; private set; }

        /// <summary><see cref="AttackState"/>만 부른다. 단계에 들어갈 때 한 번.</summary>
        public void SetActiveAttackStage(int stage, float total)
        {
            ActiveAttackStage = stage;
            ActiveAttackTotal = total > 0f ? total : BasicAttackTotal;
        }

        /// <summary>
        /// 원거리 평타 발사. 가장 가까운 상대를 스스로 겨눈다 —
        /// 근접과 달리 바라보는 방향만으로는 맞히기 어렵다.
        /// </summary>
        public void FireBasicProjectile()
        {
            Projectile prefab = AttackProfile != null ? AttackProfile.Projectile : null;
            if (prefab == null || Physics == null) return;

            Entity target = BattleRegistry.NearestOpponent(this);

            // 히트박스 레이어를 물려받아야 충돌 매트릭스가 맞는다.
            Attack box = BasicAttack;
            int layer = box != null ? box.gameObject.layer : gameObject.layer;

            Projectile shot = Instantiate(prefab);
            HitData hit = BuildBasicHit();

            // 내 총구에서 대상 총구로. 공중에서 쏘면 내리꽂고, 띄운 적을 쏘면 올려 쏜다.
            Vector3 from = shot.Muzzle(Physics);
            Vector3 dir = target != null && target.Physics != null
                ? shot.Muzzle(target.Physics) - from
                : Physics.Facing;

            // 적 투사체는 자기 총구 높이 · Z 줄을 따라 수평으로 곧게 나간다. 줄 맞추기(EnemyControl)가
            // 전제하는 규칙이라 Z를 안 지우면 오차 안에서도 비스듬하고, 상대가 점프 · 공중에 떠 있어도
            // 위아래로 겨누지 않는다 — 피할 수 있는 높이 정보를 투사체가 지워 주지 않는다.
            if (Faction == Faction.Enemy)
            {
                dir.y = 0f;
                dir.z = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = new Vector3(Physics.Facing.x >= 0f ? 1f : -1f, 0f, 0f);
            }

            // 폭발 반경 · 연출 · 만료 폭발 옵션은 프리팹(BasicAttackProfile)이 든다.
            // 전부 기본값이 꺼짐/0이라 기존 화살 · 마력탄은 동작이 그대로다.
            float blast = AttackProfile != null ? AttackProfile.ProjectileBlast : 0f;
            SkillVfx blastVfx = AttackProfile != null ? AttackProfile.ProjectileBlastVfx : default;
            bool burst = AttackProfile != null && AttackProfile.ProjectileBurst;
            bool detonateOnExpire = AttackProfile != null && AttackProfile.ProjectileDetonateOnExpire;
            float expireScale = AttackProfile != null ? AttackProfile.ProjectileExpireDamageScale : 1f;

            shot.Launch(Combat, in hit, from, dir,
                        BasicProjectileSpeed, BasicProjectileRange, BasicProjectilePierce,
                        Physics.WallMask, layer, in blastVfx, blast,
                        detonateOnArrival: false,
                        burstAtCenter: burst,
                        detonateOnExpire: detonateOnExpire,
                        expireDamageScale: expireScale);

            // 쏘는 순간 방향을 맞춰 준다. 히트박스 자식과 스프라이트가 따라 돈다.
            Physics.Face(dir);
        }

        /// <summary>히트박스가 아군을 때리지 않게 거르는 기준. Enemy만 덮어쓴다.</summary>
        public virtual Faction Faction => Faction.Ally;

        private Physics cachedPhysics;
        private Combat cachedCombat;

        /// <summary>
        /// Awake 없이 접근하는 경로(에디터 테스트 · 생성기)가 있어 지연 해석한다.
        /// RequireComponent가 존재를 보장하므로 GetComponent는 반드시 성공한다.
        /// </summary>
        public Physics Physics => cachedPhysics != null ? cachedPhysics : cachedPhysics = GetComponent<Physics>();
        public Combat Combat => cachedCombat != null ? cachedCombat : cachedCombat = GetComponent<Combat>();

        /// <summary>지금 걸린 디버프 비트. Combat이 없는 몸(프리팹 조각)은 아무것도 안 걸린 것으로 본다.</summary>
        public Debuff Debuffs => Combat != null ? Combat.Debuffs : Debuff.None;

        public bool HasDebuff(Debuff mask) => (Debuffs & mask) != 0;

        private Vector3 cachedHurtboxSize;

        /// <summary>
        /// 이 몸의 <b>피격 범위</b> — 루트에 붙은 트리거 아닌 콜라이더의 크기.
        /// 기획서가 스킬 범위를 "플레이어 피격 가로 × 2"처럼 <b>배수로</b> 적으므로,
        /// 그 배수를 실제 유닛으로 바꾸려면 기준이 되는 이 값이 필요하다
        /// (<see cref="HitData.castRangeScale"/>).
        ///
        /// 몸마다 다르다 — Player · Ally는 (1, 1, 1)이고 Enemy_Dummy는 (1.4, 2.28, 1.4)다.
        /// 상수로 박지 않고 콜라이더에서 읽는 이유가 그것이다.
        ///
        /// <see cref="Physics"/>와 같은 이유로 지연 해석한다. 콜라이더가 없으면 (1, 1, 1) —
        /// 배수를 그대로 유닛으로 쓰는 셈이라 저작 의도에서 가장 덜 벗어난다.
        /// </summary>
        public Vector3 HurtboxSize
        {
            get
            {
                if (cachedHurtboxSize != Vector3.zero) return cachedHurtboxSize;

                // bounds가 아니라 콜라이더 치수를 직접 읽는다 — bounds는 월드 AABB라
                // 씬에 서 있지 않은 몸(EditMode 테스트 · 프리팹 편집)에서는 0으로 나온다.
                cachedHurtboxSize = Vector3.one;

                switch (GetComponent<Collider>())
                {
                    case CapsuleCollider cap when !cap.isTrigger:
                        cachedHurtboxSize = new Vector3(cap.radius * 2f, cap.height, cap.radius * 2f);
                        break;
                    case BoxCollider box when !box.isTrigger:
                        cachedHurtboxSize = box.size;
                        break;
                }

                return cachedHurtboxSize;
            }
        }

        private EntityAnimator cachedAnimator;

        /// <summary>
        /// 스프라이트 애니메이터. 없는 몸도 있으므로(생성기 · 테스트) 항상 null 검사를 하고 쓴다.
        /// <see cref="Physics"/>와 같은 이유로 지연 해석한다.
        /// </summary>
        public EntityAnimator Animator => cachedAnimator != null
            ? cachedAnimator
            : cachedAnimator = GetComponentInChildren<EntityAnimator>(true);

        /// <summary>
        /// 이 몸에 붙은 AI 드라이버. 이제 <see cref="EnemyControl"/>뿐이다.
        /// 유저가 모는 몸은 null이다 — 조종사(<see cref="PlayerPilot"/>)가 밖에서 몬다.
        /// </summary>
        public IControl Control { get; private set; }
        public TimeDomain TimeDomain { get; set; } = TimeDomain.Battle;
        public float LocalDeltaTime => Time.deltaTime * LocalTimeScale;
        public float LocalTimeScale => TimeControl.ScaleFor(TimeDomain);

        public void SetControl(IControl control) => Control = control;

        /// <summary>
        /// true면 <b>어떤 Control도 명령을 내지 않는다</b>. <see cref="ComboExecutor"/>가
        /// 상태머신을 강탈하는 동안 켠다(결정 로그 ②).
        ///
        /// 조종사가 아니라 몸에 있는 이유는 지휘받는 몸이 대개 조종사가 몰지 않는 동료(시전자)이기 때문이다.
        /// </summary>
        public bool IsCommanded { get; set; }

        /// <summary>
        /// 유저가 지금 이 몸을 몰고 있는가. <see cref="PlayerPilot"/>이 켜고 끈다.
        ///
        /// <see cref="IsCommanded"/>와 같은 이유로 여기 있다 — 조종사가 몸 밖에 있으므로
        /// "이 몸이 조종 대상인가"는 몸이 들고 있어야 한다. 대시 패리처럼
        /// <b>유저가 몰 때만 열리는 규칙</b>이 이 값을 본다.
        /// </summary>
        public bool IsPiloted { get; set; }

        // ── 의도 ────────────────────────────────────────────

        /// <summary>
        /// 이번 프레임의 명령. 조종사(<see cref="PlayerPilot"/>)나 AI(<see cref="EnemyControl"/>)가
        /// 채우고 상태머신이 읽어 소비한다.
        ///
        /// <b>Control이 아니라 몸이 들고 있다.</b> 조종사가 몸 밖으로 나갔으므로,
        /// 의도를 조종사가 들고 있으면 몸이 바뀌는 순간 값이 통째로 사라진다 —
        /// <see cref="IsCommanded"/>를 여기로 올린 것과 같은 이유다.
        /// </summary>
        public Command Command { get; private set; } = Command.None;

        /// <summary>이번 프레임의 이동 방향. 벨트스크롤이라 XZ 평면이다.</summary>
        public Vector3 MoveDirection { get; private set; }

        /// <summary>
        /// 평타 선입력. 의도의 유효기간을 늘린 것뿐이라 의도와 같은 층에 둔다.
        ///
        /// 덤으로 <b>AI는 연타를 칠 수단 자체가 없어진다</b> — <see cref="EnemyControl"/>은
        /// <see cref="BufferAttack"/>을 부르지 않는다. bool 플래그로 막는 것보다 강한 보장이다.
        /// </summary>
        private AttackInputBuffer attackBuffer;

        // 대시 · 점프 선입력. 평타와 달리 몸이 실제로 나갔을 때만 비운다 — 못 받는 순간에 누른 것을 살리는 게 목적이다.
        private AttackInputBuffer dashBuffer;
        private AttackInputBuffer jumpBuffer;

        /// <summary>이번 프레임의 의도를 통째로 갈아 끼운다. 조종사와 AI가 부른다.</summary>
        public void Drive(Command command, Vector3 moveDirection)
        {
            Command = command;
            MoveDirection = moveDirection;
        }

        /// <summary>달리기 의도. 조종사가 더블탭을 읽어 채우고, 프레임마다 <see cref="ClearCommand"/>가 지운다.</summary>
        public bool WantsRun { get; set; }

        /// <summary>명령만 지운다. <b>이동 방향은 남긴다</b> — 걷는 도중에 명령만 소비되는 경우가 있다.</summary>
        public void Consume() => Command = Command.None;

        /// <summary>이번 프레임 이동 속도 배율. 프레임마다 ClearCommand가 1로 되돌린다.</summary>
        public float MoveSpeedScale { get; set; } = 1f;

        // ── 빠르기 (스크롤이 건다) ───────────────────────
        // 스탯이 아니라 따로 둔다 — 보스 패턴이 이동 속도 스탯에 직접 곱하므로 거기 섞으면 되돌릴 기준이 없다.

        /// <summary>평타 빠르기. 1.35면 35% 빠르다. 선딜 · 판정 · 후딜과 모션이 같이 줄고, 앞으로 미는 거리는 그대로다.</summary>
        public float AttackSpeedScale { get; set; } = 1f;

        /// <summary>
        /// 이 몸이 쓰는 스킬의 피해 배율. 표의 스킬 피해는 <b>공격력이 <see cref="BaseAttackPower"/>일 때의 값</b>이라(14면 계수 140%)
        /// 지금 공격력과의 비율을 곱한다. 공격력 강화(유물 · 스크롤 · 제단)는 스탯에 이미 들어 있다.
        /// </summary>
        public float SkillDamageScale => stats.GetValue(StatType.AttackPower, BaseAttackPower) / BaseAttackPower;

        /// <summary>기본 공격력. 스킬 표의 피해를 적은 기준이기도 하다.</summary>
        public const float BaseAttackPower = 10f;

        /// <summary>아군의 기본 치명타 확률.</summary>
        public const float BaseCritChance = 0.05f;

        /// <summary>공격 전조(평타 선딜 · 특수 행동의 차징과 예고)의 빠르기. 0.7이면 30% 느리다. 휘두르기 시작하면 원래 속도다.</summary>
        public float WindupSpeedScale { get; set; } = 1f;

        /// <summary>걷기 빠르기. <see cref="MoveSpeedScale"/>과 달리 프레임마다 안 지워진다. 돌진 같은 공격의 전진에는 안 걸린다.</summary>
        public float WalkSpeedScale { get; set; } = 1f;

        /// <summary>지금 하는 공격 동작의 빠르기. 공격을 굴리는 쪽이 매 틱 적고 끝나면 1로 되돌린다. 애니메이터가 따라간다.</summary>
        public float ActionPace { get; set; } = 1f;

        /// <summary>이번 프레임 의도를 비운다. 선입력은 건드리지 않는다.</summary>
        public void ClearCommand()
        {
            Command = Command.None;
            MoveDirection = Vector3.zero;
            WantsRun = false;
            MoveSpeedScale = 1f;
        }

        /// <summary>
        /// 남은 의도를 통째로 비운다. 몸에서 손을 뗄 때.
        /// <see cref="Consume"/>는 이동 방향을 남기므로 여기서는 못 쓴다 —
        /// 꺼졌던 몸이 마지막 이동 방향을 물고 있으면 다시 섰을 때 혼자 걸어간다.
        ///
        /// 선입력도 같이 버린다. 안 그러면 내려간 몸이 물고 있던 입력이
        /// 다시 섰을 때 터져 아무도 안 누른 평타가 나간다.
        /// </summary>
        public void ClearIntent()
        {
            ClearCommand();
            attackBuffer.Clear();
            ClearMoveBuffers();
        }

        /// <summary>선입력을 채운다. 유저 입력을 읽는 쪽만 부른다.</summary>
        public void BufferAttack(float window) => attackBuffer.Press(window);

        /// <summary>
        /// 선입력 창과 대시 쿨을 흘린다. <see cref="ClearCommand"/>와 달리 프레임마다 지워지지 않는다.
        /// <b>조종 중인 몸만</b> 흐른다 — 조종사가 안 부르는 몸은 얼어 있다.
        /// </summary>
        public void TickPilotTimers(float dt)
        {
            attackBuffer.Tick(dt);
            dashBuffer.Tick(dt);
            jumpBuffer.Tick(dt);
            if (dashTimer > 0f) dashTimer -= dt;
        }

        /// <summary>선입력이 살아 있는지 들여다본다. 비우지 않는다.</summary>
        public bool HasAttackBuffer => attackBuffer.HasInput;

        /// <summary>남아 있으면 true를 내고 비운다.</summary>
        public bool TryConsumeAttackBuffer() => attackBuffer.TryConsume();

        /// <summary>선입력을 버린다. 공격에 들어가는 순간, 그 입력을 두 번 쓰지 않으려고 부른다.</summary>
        public void ClearAttackBuffer() => attackBuffer.Clear();

        /// <summary>대시를 잠깐 기억한다. 기다리던 점프는 버린다 — 마지막에 누른 것이 이긴다.</summary>
        public void BufferDash(float window)
        {
            jumpBuffer.Clear();
            dashBuffer.Press(window);
        }

        /// <summary>점프를 잠깐 기억한다. 기다리던 대시는 버린다.</summary>
        public void BufferJump(float window)
        {
            dashBuffer.Clear();
            jumpBuffer.Press(window);
        }

        public bool HasDashBuffer => dashBuffer.HasInput;
        public bool HasJumpBuffer => jumpBuffer.HasInput;

        /// <summary>기다리던 대시 · 점프를 버린다. 실제로 나갔거나 다른 행동을 눌렀을 때.</summary>
        public void ClearMoveBuffers()
        {
            dashBuffer.Clear();
            jumpBuffer.Clear();
        }

        // ── 조작감 (옛 Pilotable) ────────────────────────
        // 값은 스탯이다(StatType.DashCooldown · AttackBufferWindow). 조종사가 이 몸을 몰 때만 읽는다.

        private float dashTimer;

        /// <summary>평타 선입력이 살아 있는 시간. 조종사가 누름을 버퍼에 넣을 때 쓴다.</summary>
        public float AttackBufferWindow => stats.GetValue(StatType.AttackBufferWindow, 0.25f);

        public bool DashReady => dashTimer <= 0f;

        /// <summary>
        /// 지금 대시를 낼 수 있는가 — 쿨이 돌았고 <b>땅 위</b>다. 공중 상태(점프 · 공중 평타)는 대시 명령을 안 받는다.
        /// 공중에서 누른 대시는 선입력이 착지까지 잠깐 기다린다.
        /// </summary>
        public bool CanDash => DashReady && Physics.PhysicsState == PhysicsState.Ground;

        /// <summary>점프는 땅에서만 — 공중 평타가 착지 전에 끝나면 뜬 채로 Idle에 오므로, 안 막으면 거기서 또 뛴다.</summary>
        public bool CanJump => Physics.PhysicsState == PhysicsState.Ground;

        private float dashTotal;

        public void StartDashCooldown() => dashTimer = dashTotal = stats.GetValue(StatType.DashCooldown, 0.6f);

        /// <summary>대시 쿨이 얼마나 돌았나. 0 = 막 썼다, 1 = 쓸 수 있다. HUD가 읽는다.</summary>
        public float DashCharge => dashTotal <= 0f ? 1f : 1f - Mathf.Clamp01(dashTimer / dashTotal);

        /// <summary>
        /// 공격 예고(선딜) 중인가. <b>맞기 전에 읽을 수 있는 유일한 신호</b>다.
        ///
        /// 평타는 선딜(<see cref="BasicAttackWindup"/>), 보스 · 돌진은
        /// <see cref="EnemySpecialPhase.Telegraph"/> 구간이 여기 해당한다.
        /// 화면 표현(<see cref="EnemyStateTint"/>)이 이 값을 보고 몸을 하얗게 번쩍인다 —
        /// 대시 패링은 이 신호를 보고 누르는 것이라, 신호가 없으면 패링은 운이 된다.
        /// </summary>
        public bool IsTelegraphing { get; private set; }

        /// <summary>예고가 켜지고 꺼질 때. 표현 쪽이 매 프레임 폴링하지 않게 이벤트로 알린다.</summary>
        public event Action<bool> OnTelegraphChanged;

        /// <summary>예고 표시를 켜고 끈다. 같은 값이면 아무 일도 하지 않는다.</summary>
        public void SetTelegraph(bool on)
        {
            if (IsTelegraphing == on) return;

            IsTelegraphing = on;
            OnTelegraphChanged?.Invoke(on);
        }

        public StateMachine StateMachine { get; private set; }

        /// <summary>
        /// 이 몸에서 무언가를 모으는 주체(지금은 보스 패턴). 없으면 null.
        /// 머리 위 게이지(<see cref="ChargeGauge"/>)가 읽는다.
        /// </summary>
        public IChargeState ChargeState
        {
            get
            {
                // 한 번만 찾는다. 매 프레임 GetComponent를 도는 자리다.
                if (!chargeComponentResolved)
                {
                    chargeComponentResolved = true;
                    chargeComponent = GetComponent<IChargeState>();
                }

                return chargeComponent;
            }
        }

        private IChargeState chargeComponent;
        private bool chargeComponentResolved;

        public Stats Stats => stats;
        public Energies Energies => energies;

        // 자주 쓰는 상태는 캐싱해서 매 전이마다 할당하지 않는다.
        public IdleState IdleState { get; private set; }
        public MoveState MoveState { get; private set; }
        public JumpState JumpState { get; private set; }
        public AttackState AttackState { get; private set; }
        public AerialAttackState AerialAttackState { get; private set; }
        public HitState HitState { get; private set; }
        public AerialHitState AerialHitState { get; private set; }
        public StunState StunState { get; private set; }
        public FrozenState FrozenState { get; private set; }
        public AirBoundState AirBoundState { get; private set; }
        public DownState DownState { get; private set; }
        public GetupState GetupState { get; private set; }
        public DeadState DeadState { get; private set; }

        protected virtual void Awake()
        {
            cachedPhysics = GetComponent<Physics>();
            cachedCombat = GetComponent<Combat>();

            Control = FirstEnabledControl();

            StateMachine = new StateMachine { OwnerName = name };

            AttackProfile?.ResolveHitbox(Combat);

            EnsureDefaults();
            BuildStates();

            // 같은 GameObject라 함께 파괴된다 — 해제할 시점이 따로 없다.
            if (cachedCombat != null) cachedCombat.OnCombatStateChanged += FollowCombatState;
        }

        protected virtual void Start()
        {
            string profile = AttackProfile != null ? AttackProfile.GetType().Name : "없음(옛 배선)";

            BattleLog.Log(LogCategory.State,
                $"{name} 준비 완료 | {GetType().Name} | Control {(Control != null ? Control.GetType().Name : "없음")} | " +
                $"HP {Combat.Health.MaxValue:0.#} | 평타 {profile} | " +
                $"평타 히트박스 {(BasicAttack != null ? "O" : "X")} | " +
                $"스킬 히트박스 {(SkillAttack != null ? "O" : "X")}",
                this);

            // A pooled body may receive an assist order before its first Start callback.
            if (StateMachine.CurState == null) StateMachine.ForceChangeState(IdleState);

            if (AttackProfile != null)
            {
                AttackProfile.Validate(this);
                return;
            }

            // 프로필이 없으면 이 몸은 평타를 못 친다. 조용히 0으로 도는 것보다 여기서 말한다 —
            // AttackState에 들어가긴 하는데 히트박스를 켜는 시점이 오지 않아, 화면에서는
            // "가끔 안 때린다"로만 보인다.
            BattleLog.Warn(LogCategory.Combat,
                $"{name}: 평타 프로필이 없다 — 이 몸은 평타를 못 친다. " +
                $"{nameof(BasicAttackProfile)}을 같은 " +
                "GameObject에 붙일 것.", this);
        }

        /// <summary>
        /// true면 시간이 멈춰도 Control이 계속 돈다.
        /// 시간이 멈춘 동안에도 입력을 받아야 하는 플레이어만 해당된다.
        /// </summary>
        protected virtual bool ControlUsesUnscaledTime => false;

        protected virtual void Update()
        {
            float dt = LocalDeltaTime;

            // 등장 연출이 도는 동안에는 AI가 몸을 몰지 않는다. 안 막으면 화면 밖에서
            // 날아 들어오는 도중에 제 판단으로 걸어 나가 궤적이 어긋난다.
            // 의도는 그래도 비운다 — 묵혀 두면 착지하는 프레임에 그대로 터진다.
            if (IsEntering) ClearCommand();
            else Control?.Tick(ControlUsesUnscaledTime ? TimeControl.UnscaledDeltaTime : dt);

            if (dt <= 0f) return;

            StateMachine.Tick(dt);
            Combat.Tick(dt);
        }

        private void EnsureDefaults()
        {
            if (stats.GetStat(StatType.MoveSpeed) == null) stats.Set(StatType.MoveSpeed, 6f);
            if (stats.GetStat(StatType.DashSpeed) == null) stats.Set(StatType.DashSpeed, 18f);
            if (stats.GetStat(StatType.JumpHeight) == null) stats.Set(StatType.JumpHeight, 2.5f);
            if (stats.GetStat(StatType.JumpTime) == null) stats.Set(StatType.JumpTime, 0.35f);
            if (stats.GetStat(StatType.AttackPower) == null) stats.Set(StatType.AttackPower, BaseAttackPower);
            if (stats.GetStat(StatType.Defense) == null) stats.Set(StatType.Defense, 0f);
            if (stats.GetStat(StatType.DashCooldown) == null) stats.Set(StatType.DashCooldown, 0.6f);
            if (stats.GetStat(StatType.AttackBufferWindow) == null) stats.Set(StatType.AttackBufferWindow, 0.25f);
            if (stats.GetStat(StatType.CritChance) == null)
                stats.Set(StatType.CritChance, Faction == Faction.Ally ? BaseCritChance : 0f);
            if (stats.GetStat(StatType.CritDamage) == null) stats.Set(StatType.CritDamage, 0f);

            energies.Ensure(EnergyType.Mana, 100f);
        }

        private void BuildStates()
        {
            IdleState = new IdleState(this);
            MoveState = new MoveState(this);
            JumpState = new JumpState(this);
            AttackState = new AttackState(this);
            AerialAttackState = new AerialAttackState(this);
            HitState = new HitState(this);
            AerialHitState = new AerialHitState(this);
            StunState = new StunState(this);
            FrozenState = new FrozenState(this);
            AirBoundState = new AirBoundState(this);
            DownState = new DownState(this);
            GetupState = new GetupState(this);
            DeadState = new DeadState(this);
        }

        // ── 전투 상태 → 몸 상태 ─────────────────────────
        // Combat은 CombatState만 바꾼다. 그 값에 몸(IState)을 맞추는 건 <b>여기 한 곳</b>이다 —
        // 예전에는 Combat의 다섯 군데와 경직 상태들의 폴링이 제각각 몸을 옮겼다.
        //
        //   LightHit                      → HitState
        //   AerialHit · Knockback · WallBound → AerialHitState
        //   Down / Getup                  → DownState / GetupState
        //   Neutral                       → 피격 반응 중이었으면 Idle
        //   Dead                          → Combat.Die가 ForceDead로 직접 (정리 순서를 그쪽이 쥔다)

        private void FollowCombatState(CombatState prev, CombatState next)
        {
            if (next == CombatState.Dead) return;

            if (next == CombatState.Neutral)
            {
                // 피격 반응에서 풀려나는 것만 다룬다. 스킬 · 디버프로 굳은 몸은 그쪽 주인이 푼다.
                if (IsHitReaction(StateMachine.CurState))
                    StateMachine.TryChangeState(IdleState);
                return;
            }

            RequestHitReaction(next);
        }

        private bool IsHitReaction(IState s)
            => s != null && (s == HitState || s == AerialHitState || s == DownState || s == GetupState);

        /// <summary>
        /// 피격 반응으로 몸을 옮긴다. 슈퍼아머 중이면 상태머신이 거부하고 false를 돌려준다.
        /// <see cref="Combat.Hit"/>가 전투 상태를 바꾸기 <b>전에</b> 이걸로 슈퍼아머를 묻는다.
        /// </summary>
        public bool RequestHitReaction(CombatState next)
        {
            IState target;
            switch (next)
            {
                case CombatState.LightHit: target = HitState; break;
                case CombatState.AerialHit:
                case CombatState.Knockback:
                case CombatState.WallBound: target = AerialHitState; break;
                case CombatState.Down: target = DownState; break;
                case CombatState.Getup: target = GetupState; break;
                case CombatState.Dead: ForceDead(); return true;
                default: return true;
            }

            // 이미 그 상태면 전이할 게 없을 뿐, 거부된 게 아니다.
            // TryChangeState는 같은 상태에도 false를 주므로 여기서 갈라 준다.
            // 안 그러면 공중에 뜬 대상의 추가타 넉백이 슈퍼아머로 오인돼 전부 무시된다.
            if (target == StateMachine.CurState)
                return true;

            return StateMachine.TryChangeState(target);
        }

        // ── 강제 전이 ───────────────────────────────────
        // 슈퍼아머(CanBeInterrupted == false)를 관통하는 길은 <b>이 넷뿐이다</b>.
        // StateMachine.ForceChangeState를 밖에서 직접 부르지 말 것 — 관통 경로를 찾을 곳이 흩어진다.

        /// <summary>사망은 슈퍼아머를 관통한다(결정 로그 ②③).</summary>
        public void ForceDead()
        {
            SetTelegraph(false);
            StateMachine.ForceChangeState(DeadState);
        }

        /// <summary>
        /// 스킬 시전. 지금 무엇을 하든 끊고 들어간다 — 콤보 지휘(<see cref="ComboExecutor"/>)가 쓴다.
        /// </summary>
        public void BeginSkill(IState skill) => StateMachine.ForceChangeState(skill);

        /// <summary>
        /// 그 스킬이 <b>아직 돌고 있으면</b> 끝내고 Idle로. 사망이나 다른 강제 전이로
        /// 이미 빼앗겼으면 아무것도 안 한다 — 남의 상태를 끊으면 안 된다.
        /// </summary>
        public void EndSkill(IState skill)
        {
            if (StateMachine.CurState == skill && !Combat.IsDead)
                StateMachine.ForceChangeState(IdleState);
        }

        /// <summary>
        /// 무조건 Idle로. 시작 · 필드에서 빠질 때 · 디버프가 풀릴 때(스스로는 못 나오는 상태) 쓴다.
        /// 시체에 부르면 되살아나므로 부르는 쪽이 사망을 본다.
        /// </summary>
        public void ForceIdle() => StateMachine.ForceChangeState(IdleState);

        /// <summary>상태머신이 지금 중단 가능한지. AI · UI 판단용.</summary>
        public bool IsBusy => StateMachine.CurState != null && !StateMachine.CurState.CanBeInterrupted;

        /// <summary>
        /// 자동 조준이 이 몸을 후보로 삼아도 되는가. 기본 true.
        ///
        /// 벽에서 걸어 나오는 중인 적이 false를 건다(<see cref="EnemySpawnGuard"/>).
        /// 판정을 끄는 것만으로는 모자라다 — 조준은 여전히 그쪽을 향하므로,
        /// 플레이어의 스킬이 <b>때릴 수 없는 적</b>을 향해 나가 헛돈다.
        /// </summary>
        public bool IsTargetable { get; set; } = true;

        /// <summary>보스인가. 스킬이 보스에게 다른 수치를 줄 때 본다.</summary>
        public virtual bool IsBoss => false;

        /// <summary>
        /// 지금 화면 밖을 오가는 등장 · 퇴장 연출 중인가(<see cref="EntrancePlayer"/>가 켜고 끈다).
        ///
        /// <b><see cref="IsCommanded"/>를 재활용하지 않는 이유가 있다.</b> 그쪽은
        /// <see cref="ComboExecutor"/>가 슬롯이 끝날 때마다 false로 내린다 —
        /// 등장이 슬롯 실행과 겹치는 순간 남의 연출을 통째로 풀어 버린다.
        /// 잠그는 주체가 둘이면 플래그도 둘이어야 한다.
        ///
        /// 읽는 곳은 둘이다 — <see cref="Update"/>가 AI를,
        /// <see cref="PlayerPilot"/>이 유저 입력을 막는다.
        /// </summary>
        public bool IsEntering { get; set; }

        // ── 필드에서 빠질 때 ────────────────────────────────────────────

        /// <summary>
        /// 몸이 꺼질 때(<c>OnDisable</c>)의 공통 뒷정리 — 동료가 어시스트를 마치고 들어갈 때가 그렇다.
        /// <b>아래를 반드시 되돌려야 한다.</b>
        ///
        /// <list type="number">
        /// <item><see cref="IsCommanded"/> 해제 — Executor가 켠 채로 잘리면 다시 섰을 때
        /// 어떤 Control도 명령을 못 낸다.</item>
        /// <item>상태머신을 Idle로 — 코루틴은 <c>SetActive(false)</c>에 죽는다.
        /// 스킬 상태 뒷정리가 중간에 잘리면 <c>CanBeInterrupted == false</c>인 채로 굳어,
        /// 다시 섰을 때 이 몸이 영구히 <see cref="IsBusy"/>가 된다.</item>
        /// <item>경직 해제(<see cref="Combat.ClearHitStun"/>) — 꺼진 몸은 <c>Combat.Tick</c>도
        /// 멈춘다. 맞고 뜬 채로 내려가면 그 상태가 얼어붙고, 다시 설 때
        /// <c>Physics.Teleport</c>가 착지 이벤트 없이 지면에 세우므로 경직이 안 풀린 채 남는다.</item>
        /// </list>
        ///
        /// 사망 상태는 건드리지 않는다 — 시체를 Idle로 되돌리면 다시 섰을 때 되살아난다.
        /// </summary>
        protected void ReleaseBody()
        {
            IsCommanded = false;

            // 등장 연출 도중에 내려간 몸이 잠금을 물고 가면, 다시 섰을 때
            // 어떤 입력도 안 먹는 몸이 된다 — IsCommanded와 같은 이유다.
            IsEntering = false;

            SetTelegraph(false);

            if (Combat.IsDead) return;

            Combat.ClearHitStun();
            Combat.ClearDebuffs();
            if (StateMachine != null) ForceIdle();
        }

        /// <summary>
        /// 이 몸을 모는 드라이버. 이제 <see cref="EnemyControl"/>뿐이라 사실상 적만 잡힌다.
        ///
        /// <c>enabled</c>를 보는 이유는 인스펙터에서 꺼 둔 AI를 존중하기 위해서다 —
        /// 훈련용 허수아비처럼 서 있기만 해야 하는 몸이 있다.
        /// </summary>
        private IControl FirstEnabledControl()
        {
            foreach (IControl c in GetComponents<IControl>())
                if (c != null && c.enabled) return c;

            return null;
        }
    }
}
