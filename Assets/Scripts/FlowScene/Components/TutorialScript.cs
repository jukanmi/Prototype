using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>튜토리얼 씬이 어떤 순간에 시간을 멈추고 조작을 가르치는가.</summary>
    public enum TutorialPause
    {
        None = 0,

        /// <summary>적의 "!" 예고가 뜬 뒤 <c>chargeDelay</c>초에 멈춘다. 대시(패링)로 푼다.</summary>
        ChargeImminent = 1,

        /// <summary>적 투사체가 <c>projectileDistance</c> 안으로 들어오면 멈춘다. 점프로 푼다.</summary>
        ProjectileNear = 2,
    }

    /// <summary>
    /// 튜토리얼 씬 하나의 진행. 씬에 하나 놓는다.
    ///
    /// 하는 일은 셋뿐이다 — <b>끝내는 조건은 보지 않는다.</b> 튜토리얼 씬도 적을 다 잡으면 끝나고,
    /// 그 판정과 다음 씬 이동은 <see cref="BattleSceneController"/>(<c>tutorialNextScene</c>)가 한다.
    /// <list type="number">
    /// <item><b>시작 대사</b> — 씬에 들어오면 NPC가 바로 말을 건다. 대사가 끝날 때까지 웨이브와 승패 판정이 기다린다.</item>
    /// <item><b>타이밍 정지</b> — 돌진 직전 · 투사체 접근 때 시간을 멈추고 누를 키를 띄운다. 성공할 때까지 매번 멈춘다.</item>
    /// <item><b>게이지 채우기</b> — 총공격 씬은 가득 찬 채로 시작한다.</item>
    /// </list>
    ///
    /// <b>실행 순서가 -200인 이유:</b> 정지 중에는 <see cref="PlayerPilot"/>(-100)이 입력을 통째로 버리고,
    /// 대시 · 점프는 선입력 버퍼도 없다. 그래서 이쪽이 먼저 눌림을 보고 같은 프레임에 정지를 풀어 준다 —
    /// 뒤에 도는 조종사는 풀린 시간에서 그 눌림을 그대로 읽는다.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class TutorialScript : MonoBehaviour
    {
        [Tooltip("말하는 사람. 시작 대사는 이 NPC의 lines, 이름은 Interactable 라벨을 쓴다.")]
        [SerializeField] private Npc npc;

        [Header("타이밍 정지")]
        [SerializeField] private TutorialPause pause = TutorialPause.None;

        [Tooltip("돌진: \"!\"가 뜬 뒤 멈출 때까지(초, 전투 시간). 멈춘 순간 대시하면 패링되도록 맞춘다.")]
        [SerializeField, Min(0f)] private float chargeDelay = 0.5f;

        [Tooltip("투사체: 플레이어와의 평면 거리가 이 안으로 들어오면 멈춘다. 멈춘 순간 점프하면 피하도록 맞춘다.")]
        [SerializeField, Min(0f)] private float projectileDistance = 2.5f;

        [Tooltip("멈춘 동안 띄울 한 줄.")]
        [SerializeField] private string pausePrompt = "";

        [Tooltip("처음 성공했을 때 대사. 이후로는 멈추지 않는다.")]
        [SerializeField, TextArea(2, 4)] private string[] afterSuccessLines = new string[0];

        [Header("기타")]
        [Tooltip("적을 다 잡았을 때 대사. 출구로 걸어가기 전에 뜬다.")]
        [SerializeField, TextArea(2, 4)] private string[] afterClearLines = new string[0];

        [Tooltip("적을 다 잡았을 때 주는 스킬. 보유 스킬에 더하고 총공격 슬롯 앞칸부터 채운다.")]
        [SerializeField] private SkillData[] grantOnClear = new SkillData[0];

        [Tooltip("총공격 게이지를 가득 채운 채 시작한다.")]
        [SerializeField] private bool fillGauge;

        /// <summary>점프한 뒤 이 시간 동안 안 맞으면 피한 것으로 친다.</summary>
        private const float DodgeWatchSeconds = 1f;

        private static TutorialScript current;

        /// <summary>시작 대사가 끝날 때까지 참. 웨이브 · 승패 판정이 <see cref="GameplayModal"/>로 이걸 보고 기다린다.</summary>
        private bool blocking = true;

        private bool opened;
        private bool talking;
        private System.Action afterTalk;
        private bool frozen;
        private bool succeeded;
        private bool pendingSuccess;
        private bool clearTalked;

        private bool wasTelegraphing;
        private float telegraphTimer = -1f;
        private float dodgeWatch = -1f;

        /// <summary>지난 프레임에 사거리 안에 있던 투사체. "막 들어온" 것만 멈추게 한다 — 투사체는 풀에서 재사용된다.</summary>
        private HashSet<Projectile> nearLast = new HashSet<Projectile>();
        private HashSet<Projectile> nearNow = new HashSet<Projectile>();

        private Player player;
        private StageProgressSource progress;

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterModal() => GameplayModal.Register(IsBlocking);

        private static bool IsBlocking() => current != null && current.blocking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => current = null;

        private string Speaker
            => npc != null && npc.TryGetComponent(out Interactable i) ? i.Label : "";

        private void Awake()
        {
            // StageDirector.Start 보다 먼저 막아야 첫 웨이브가 대사보다 먼저 안 나온다.
            current = this;
            blocking = npc != null && npc.Lines.Length > 0;
        }

        private void OnEnable()
        {
            CombatEvents.OnParried += HandleParried;
            CombatEvents.OnAnyHitLanded += HandleHit;
        }

        private void OnDisable()
        {
            CombatEvents.OnParried -= HandleParried;
            CombatEvents.OnAnyHitLanded -= HandleHit;
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
        }

        private void Start()
        {
            player = FindAnyObjectByType<Player>();
            progress = FindAnyObjectByType<StageProgressSource>();

            // 게이지는 BulletTimeController.Awake 에서 생긴다 — Start 면 이미 있다.
            if (fillGauge)
            {
                Energy gauge = FindAnyObjectByType<BulletTimeController>()?.Gauge;
                if (gauge != null) gauge.Recover(gauge.MaxValue);
                else Debug.LogWarning("[Tutorial] 게이지를 못 찾아 채우지 못했다.", this);
            }
        }

        private void Update()
        {
            if (!opened)
            {
                // 페이드가 걷힌 뒤에 말을 건다. 가려진 화면에 대사가 넘어가면 첫 장을 못 본다.
                if (SceneLoader.Instance != null && SceneLoader.Instance.IsBusy) return;

                opened = true;
                Talk(npc != null ? npc.Lines : null, () => blocking = false);
                return;
            }

            if (talking)
            {
                // ESC로 닫혔다 — 대화창은 ESC면 onFinished를 안 부른다. 끝까지 읽은 것과 똑같이 마무리한다.
                if (!DialogueWindow.IsOpen) EndTalk();
                return;
            }

            if (frozen)
            {
                TickFrozen();
                return;
            }

            // 다른 대화(NPC에게 직접 말 건 것 등)가 떠 있으면 기다린다. 그 위에 Talk 하면 창이 안 열린 채 시간만 멈춘다.
            if (DialogueWindow.IsOpen) return;

            if (pendingSuccess)
            {
                pendingSuccess = false;
                succeeded = true;
                Talk(afterSuccessLines, null);
                return;
            }

            if (!clearTalked && Cleared())
            {
                clearTalked = true;
                GrantSkills();
                Talk(afterClearLines, null);
                return;
            }

            if (succeeded) return;

            float dt = TimeControl.DeltaTime;

            if (pause == TutorialPause.ChargeImminent) TickCharge(dt);
            else if (pause == TutorialPause.ProjectileNear) TickProjectile(dt);
        }

        // ── 대사 ────────────────────────────────────────

        /// <summary>대사를 띄우고 그동안 시간을 멈춘다. 대화창은 조작만 잠그고 적은 계속 움직이기 때문이다.</summary>
        private void Talk(string[] lines, System.Action then)
        {
            if (lines == null || lines.Length == 0)
            {
                then?.Invoke();
                return;
            }

            talking = true;
            TimeControl.Scale = 0f;

            var shown = new string[lines.Length];
            for (int i = 0; i < lines.Length; i++) shown[i] = WithKeys(lines[i]);

            afterTalk = then;
            DialogueWindow.Open(Speaker, shown, EndTalk, npc);
        }

        /// <summary>대사가 끝났다(끝까지 읽음 · ESC). 시간을 풀고 이어서 할 일을 부른다. 두 번 불려도 한 번만 돈다.</summary>
        private void EndTalk()
        {
            if (!talking) return;

            talking = false;
            TimeControl.Scale = 1f;

            System.Action then = afterTalk;
            afterTalk = null;
            then?.Invoke();
        }

        /// <summary>
        /// 대사 속 키 토큰을 <b>지금 키 설정</b>으로 바꾼다 — <c>{Attack}</c> → <c>[J]</c>.
        /// 글자로 박아 두면 리바인드 · 프리셋을 바꾼 사람에게 틀린 키를 가르친다(<see cref="InputHints"/>와 같은 이유).
        /// 토큰은 Gameplay 맵의 액션 이름 그대로다: Move · Attack · Jump · Dash · BulletTime · Assault · Interact.
        /// </summary>
        private static string WithKeys(string line)
        {
            if (string.IsNullOrEmpty(line) || line.IndexOf('{') < 0) return line;

            const string map = InputActionNames.Gameplay.Map;

            if (line.Contains("{Move}"))
            {
                string move = ActiveInput.UsingGamepad ? InputHints.MenuMove : string.Join("/",
                    InputHints.Key(map, InputActionNames.Gameplay.Move, "up"),
                    InputHints.Key(map, InputActionNames.Gameplay.Move, "left"),
                    InputHints.Key(map, InputActionNames.Gameplay.Move, "down"),
                    InputHints.Key(map, InputActionNames.Gameplay.Move, "right"));
                line = line.Replace("{Move}", $"[{move}]");
            }

            foreach (string action in KeyTokens)
            {
                string token = "{" + action + "}";
                if (line.Contains(token)) line = line.Replace(token, $"[{InputHints.Key(map, action)}]");
            }

            return line;
        }

        private static readonly string[] KeyTokens =
        {
            InputActionNames.Gameplay.Attack,
            InputActionNames.Gameplay.Jump,
            InputActionNames.Gameplay.Dash,
            InputActionNames.Gameplay.BulletTime,
            InputActionNames.Gameplay.Assault,
            InputActionNames.Gameplay.Interact,
        };

        /// <summary>
        /// 처치 보상 스킬. 시작 스킬이 비어 있는 런(<see cref="SkillStartupMode.Empty"/>)이라
        /// 여기서 주지 않으면 다음 씬의 총공격이 빈 슬롯으로 막힌다.
        /// </summary>
        private void GrantSkills()
        {
            RunProgression run = RunProgression.Current;
            if (run == null || grantOnClear == null) return;

            foreach (SkillData s in grantOnClear)
            {
                if (s == null) continue;
                run.AddSkill(s);
                run.PushAssaultSlot(s.skillName);
            }
        }

        // ── 정지 ────────────────────────────────────────

        private void Freeze()
        {
            frozen = true;
            TimeControl.Scale = 0f;

            // Hold 는 조작을 잠그지 않는다 — 대시 · 점프 맵이 살아 있어야 그 키로 풀 수 있다.
            DialogueWindow.Hold(Speaker, WithKeys(pausePrompt), npc);
        }

        private void TickFrozen()
        {
            PlayerInputController input = PlayerInputController.Instance;
            if (input == null) return;

            bool release = pause == TutorialPause.ChargeImminent ? input.DashPressed : input.JumpPressed;
            if (!release) return;

            frozen = false;
            DialogueWindow.Release();
            TimeControl.Scale = 1f;

            if (pause == TutorialPause.ProjectileNear) dodgeWatch = DodgeWatchSeconds;
        }

        /// <summary>"!"가 켜지는 순간부터 <see cref="chargeDelay"/>를 센다. 실패하면 다음 돌진에 또 멈춘다.</summary>
        private void TickCharge(float dt)
        {
            bool telegraphing = false;
            foreach (Entity e in BattleRegistry.Enemies)
                if (e != null && !e.Combat.IsDead && e.IsTelegraphing) { telegraphing = true; break; }

            if (telegraphing && !wasTelegraphing) telegraphTimer = chargeDelay;
            wasTelegraphing = telegraphing;

            if (telegraphTimer < 0f) return;

            telegraphTimer -= dt;
            if (telegraphTimer > 0f) return;

            telegraphTimer = -1f;
            Freeze();
        }

        /// <summary>적 투사체가 막 사거리 안으로 들어오면 멈춘다. 점프 뒤 1초 동안 안 맞으면 성공.</summary>
        private void TickProjectile(float dt)
        {
            if (dodgeWatch > 0f)
            {
                dodgeWatch -= dt;
                if (dodgeWatch <= 0f)
                {
                    dodgeWatch = -1f;
                    pendingSuccess = true;
                }
                return;
            }

            if (player == null) player = FindAnyObjectByType<Player>();
            if (player == null) return;

            // ponytail: 매 프레임 투사체 전수 검색. 튜토리얼 한 씬 · 적 한 기라 그대로 둔다.
            (nearLast, nearNow) = (nearNow, nearLast);
            nearNow.Clear();

            bool trigger = false;
            float limit = projectileDistance * projectileDistance;

            foreach (Projectile p in FindObjectsByType<Projectile>(FindObjectsSortMode.None))
            {
                Attack hit = p.GetComponent<Attack>();
                Entity owner = hit != null && hit.Attacker != null ? hit.Attacker.Owner : null;
                if (owner == null || owner.Faction != Faction.Enemy) continue;

                Vector3 d = p.transform.position - player.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > limit) continue;

                nearNow.Add(p);
                if (!nearLast.Contains(p)) trigger = true;
            }

            if (trigger) Freeze();
        }

        // ── 판정 신호 ───────────────────────────────────

        private void HandleParried(Combat defender, Combat attacker)
        {
            if (pause != TutorialPause.ChargeImminent || succeeded) return;
            if (defender == null || defender.Owner == null || defender.Owner.Faction != Faction.Ally) return;

            // 콜백 안에서 대화창을 열면 진행 중인 패링 처리 위에 시간이 멈춘다. 다음 Update 로 미룬다.
            pendingSuccess = true;
        }

        private void HandleHit(Combat attacker, Combat victim)
        {
            if (dodgeWatch <= 0f || player == null || victim != player.Combat) return;

            // 맞았다 — 피하기 실패. 다음 투사체에 또 멈춘다.
            dodgeWatch = -1f;
        }

        private bool Cleared()
            => progress != null && progress.HasSpawnedAny && !progress.ThreatsRemaining
               && BattleRegistry.AliveEnemyCount() == 0;
    }
}
