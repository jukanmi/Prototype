using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 플레이를 지켜보며 <see cref="PlayLog"/>에 센다. 게임이 켜질 때 스스로 생겨 끝까지 산다 — 씬 배선이 없다.
    ///
    /// 듣고 보기만 하고 게임을 건드리지 않는다. 알림이 있는 것은 구독하고, 없는 것(평타 시작 · 대시)은 매 프레임 상태를 본다.
    /// 몸의 <c>Update</c>보다 뒤에 돌아야 누른 프레임에 나간 평타를 그 프레임에 본다.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class PlayLogRecorder : MonoBehaviour
    {
        /// <summary>전조가 이보다 짧으면 따로 센다(기획 기준 0.4초).</summary>
        public const float ShortTelegraph = 0.4f;

        /// <summary>누른 뒤 이 시간 안에 평타가 안 나오면 "안 나간 입력"이다.</summary>
        public const float MissedAfter = 0.5f;

        /// <summary>전조가 끝난 뒤 이 시간 안에 그 적에게 맞으면 그 공격에 맞은 것으로 친다. 투사체가 날아오는 시간까지다.</summary>
        public const float HitWindow = 2.5f;

        /// <summary>한 프레임이 이보다 길면 끊긴 것으로 센다(30fps 미만).</summary>
        public const float SlowFrame = 1f / 30f;

        /// <summary>적 하나의 전조 추적.</summary>
        private sealed class Watch
        {
            public Enemy enemy;
            public EnemyPatternAction special;
            public float startedAt;
            public float length;
            public bool ended;          // 이번 프레임에 전조가 끝났다. 다음 프레임에 진짜 공격이 나왔는지 본다
            public float hitUntil = -1f;
            public bool guardTouched;
        }

        private readonly List<Watch> watches = new List<Watch>();

        /// <summary>전투 시계. 시간이 멈춘 동안은 안 간다 — 전조 길이가 부풀지 않게.</summary>
        private float clock;

        private RunProgression run;
        private BulletTimeController tactic;
        private float nextTacticLookup;
        private bool inAssault;

        private bool editorOpen;
        private string slotsBefore;

        private Entity hero;
        private bool swinging;
        private int stage;
        private bool jumping;
        private bool dashReady = true;
        private float pressedAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            PlayLog.StartSession();

            var go = new GameObject("PlayLog");
            DontDestroyOnLoad(go);
            go.AddComponent<PlayLogRecorder>();
            go.AddComponent<PlayLogWindow>();
            go.AddComponent<DebugCapture>();
        }

        private void OnEnable()
        {
            Enemy.Created += Follow;
            CombatEvents.OnAnyDamageDealt += OnDamage;
            CombatEvents.OnAnySkillCast += OnSkill;
            CombatEvents.OnParried += OnParried;
            StageDirector.AnyWaveCleared += OnWave;
        }

        private void OnDisable()
        {
            Enemy.Created -= Follow;
            CombatEvents.OnAnyDamageDealt -= OnDamage;
            CombatEvents.OnAnySkillCast -= OnSkill;
            CombatEvents.OnParried -= OnParried;
            StageDirector.AnyWaveCleared -= OnWave;
            if (run != null) run.OnScrollsFired -= OnScrolls;
            run = null;
        }

        private void OnApplicationQuit()
        {
            PlayLog.EndRun();
            PlayLog.Save();
        }

        private void Update()
        {
            if (run != RunProgression.Current)
            {
                if (run != null) run.OnScrollsFired -= OnScrolls;
                run = RunProgression.Current;
                run.OnScrollsFired += OnScrolls;
            }

            clock += TimeControl.DeltaTime;

            PlayStats s = PlayLog.Stats;
            if (s == null) return;

            // 창을 내려 뒀다 돌아온 프레임 하나가 몇 분으로 잡히지 않게 자른다.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.25f);

            TickEditor(s, dt);
            if (PlayLog.ShopOpen) s.shopSeconds += dt;
            if (RelicSwapWindow.IsOpen) s.relicSwapSeconds += dt;

            if (Time.timeScale <= 0f) return;   // 일시정지 · 기록 창

            PlayLog.Run.seconds += dt;
            PlayNode node = PlayLog.Node;
            if (node == null || node.result != PlayNode.Playing) return;

            node.seconds += dt;
            s.frames++;
            if (Time.unscaledDeltaTime > SlowFrame) s.slowFrames++;

            TickAssault(s, dt);
            TickHero(s);
            TickWatches(s);
        }

        // ── 총공격 ──────────────────────────────────────

        private void TickAssault(PlayStats s, float dt)
        {
            if (tactic == null && Time.unscaledTime >= nextTacticLookup)
            {
                nextTacticLookup = Time.unscaledTime + 1f;
                tactic = FindAnyObjectByType<BulletTimeController>();
            }

            bool assault = InAssault;
            if (assault && !inAssault) s.assaults++;
            inAssault = assault;

            if (tactic != null && !assault && tactic.IsGaugeReady && BattleRegistry.AliveEnemyCount() > 0)
                s.gaugeIdleSeconds += dt;
        }

        private bool InAssault => tactic != null && tactic.Phase == TacticPhase.Resolve;

        private void TickEditor(PlayStats s, float dt)
        {
            bool open = AssaultEditorWindow.IsOpen;
            if (open) s.assaultEditSeconds += dt;
            if (open == editorOpen) return;

            editorOpen = open;
            string slots = string.Join("|", RunProgression.Current.AssaultSlots);
            if (open)
            {
                s.assaultEdits++;
                slotsBefore = slots;
            }
            else if (slots != slotsBefore) s.assaultChanges++;
        }

        // ── 주인공 조작 ──────────────────────────────────

        private void TickHero(PlayStats s)
        {
            Entity body = BattleRegistry.Controlled;
            if (body != hero)
            {
                hero = body;
                swinging = jumping = false;
                dashReady = hero == null || hero.DashReady;
                pressedAt = -1f;
            }
            if (hero == null || hero.StateMachine == null) return;

            // 상태를 매 프레임 본다. 연타는 상태가 안 바뀌고 단계만 오른다.
            bool nowSwinging = hero.StateMachine.CurState is BasicAttackState;
            bool started = nowSwinging && (!swinging || hero.ActiveAttackStage != stage);
            swinging = nowSwinging;
            stage = hero.ActiveAttackStage;
            if (started) s.swings++;

            bool nowJumping = hero.StateMachine.CurState == hero.JumpState;
            if (nowJumping && !jumping) s.jumps++;
            jumping = nowJumping;

            if (!hero.DashReady && dashReady) s.dashes++;
            dashReady = hero.DashReady;

            TickPress(s, started);
        }

        /// <summary>누름 → 평타 시작까지. 한 번 재는 동안의 연타는 새로 재지 않는다.</summary>
        private void TickPress(PlayStats s, bool started)
        {
            // 맞아서 굳었거나 멈춘 동안은 안 나가는 게 정상이라 세지 않는다.
            if (TimeControl.IsFrozen || hero.IsCommanded || hero.Combat.IsDead ||
                CombatStateRules.IsStunned(hero.Combat.CombatState))
            {
                pressedAt = -1f;
                return;
            }

            float now = Time.unscaledTime;
            PlayerInputController input = PlayerInputController.Instance;
            if (pressedAt < 0f && input != null && input.AttackPressed)
            {
                pressedAt = now;
                s.attackPresses++;
            }
            if (pressedAt < 0f) return;

            if (started)
            {
                s.attackDelaySum += now - pressedAt;
                s.attackDelayCount++;
                pressedAt = -1f;
            }
            else if (now - pressedAt > MissedAfter)
            {
                s.attackMissed++;
                pressedAt = -1f;
            }
        }

        // ── 적의 전조 ────────────────────────────────────

        private void Follow(Enemy enemy)
        {
            var w = new Watch { enemy = enemy, special = enemy.GetComponent<EnemyPatternAction>() };
            watches.Add(w);

            enemy.OnTelegraphChanged += on =>
            {
                if (on)
                {
                    w.startedAt = clock;
                    return;
                }
                w.length = clock - w.startedAt;
                w.ended = true;
            };
            enemy.Combat.OnGuardDrained += _ =>
            {
                if (w.guardTouched || PlayLog.Stats == null) return;
                w.guardTouched = true;
                PlayLog.Stats.guardTargets++;
            };
            enemy.Combat.OnGuardBreakChanged += broken =>
            {
                if (broken && PlayLog.Stats != null) PlayLog.Stats.guardBreaks++;
            };
        }

        /// <summary>
        /// 전조가 끝난 적이 <b>정말 공격했는지</b> 본다. 전조는 맞아서 끊기거나 대상이 멀어져도 꺼진다 —
        /// 그것까지 세면 "피했다"가 부풀려진다. 끊긴 적은 이때 이미 공격 상태가 아니다.
        /// </summary>
        private void TickWatches(PlayStats s)
        {
            for (int i = watches.Count - 1; i >= 0; i--)
            {
                Watch w = watches[i];
                if (w.enemy == null)
                {
                    watches.RemoveAt(i);
                    continue;
                }
                if (!w.ended) continue;
                w.ended = false;
                if (w.enemy.Combat.IsDead || !IsAttacking(w)) continue;

                s.enemyAttacks++;
                s.telegraphSum += w.length;
                if (w.length < ShortTelegraph) s.shortTelegraphs++;
                w.hitUntil = clock + HitWindow;
            }
        }

        private static bool IsAttacking(Watch w)
            => (w.special != null && w.special.Phase == EnemySpecialPhase.Active)
               || (w.enemy.StateMachine != null && w.enemy.StateMachine.CurState == w.enemy.AttackState);

        // ── 전투 알림 ────────────────────────────────────

        private void OnDamage(Combat attacker, Combat victim, float damage)
        {
            PlayStats s = PlayLog.Stats;
            if (s == null || victim == null || victim.Owner == null) return;

            Entity from = attacker != null ? attacker.Owner : null;

            if (victim.Owner.Faction == Faction.Enemy)
            {
                if (from == null || from.Faction != Faction.Ally) return;
                s.partyDamage += damage;
                if (InAssault) s.assaultDamage += damage;
                else if (from is Ally) s.autoSkillDamage += damage;
                return;
            }

            if (victim.Owner != BattleRegistry.Controlled) return;
            s.hitsTaken++;
            s.damageTaken += damage;

            Watch w = from != null ? watches.Find(x => x.enemy == from) : null;
            if (w == null) return;

            // 판정이 전조가 끝난 그 프레임에 바로 닿으면 아직 공격으로 안 셌다. 여기서 마저 센다.
            if (w.ended) TickWatches(s);
            if (clock > w.hitUntil) return;
            w.hitUntil = -1f;   // 다단 공격도 한 번으로
            s.enemyAttacksHit++;
        }

        private void OnSkill(Entity caster, SkillData skill, Entity target)
        {
            PlayStats s = PlayLog.Stats;
            if (s == null || skill == null || !(caster is Ally) || InAssault) return;
            s.autoSkills++;
            NamedCount.Add(s.autoSkillNames, skill.skillName);
        }

        private void OnParried(Combat defender, Combat attacker)
        {
            if (PlayLog.Stats != null) PlayLog.Stats.parries++;
        }

        private void OnWave()
        {
            if (PlayLog.Stats != null) PlayLog.Stats.waves++;
        }

        private void OnScrolls(IReadOnlyList<ScrollData> fired)
        {
            if (PlayLog.Stats == null) return;
            foreach (ScrollData s in fired) NamedCount.Add(PlayLog.Stats.scrolls, s.Label);
        }
    }
}
