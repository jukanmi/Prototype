using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Prototype
{
    /// <summary>
    /// 효과음 표와 재생. <see cref="Sfx"/>로 불린 것과 전투 전역 알림(<see cref="CombatEvents"/>)을 소리로 바꾼다.
    /// 적중음은 <see cref="AudioManager"/>가 따로 낸다 — 음정을 흔드느라 제 소스를 쓰므로 여기도 소스를 따로 둔다.
    ///
    /// 음원을 바꾸려면 인스펙터에서 그 줄의 클립만 갈아 끼우면 된다. 비워 두면 그 소리만 안 난다.
    /// </summary>
    [RequireComponent(typeof(AudioManager))]
    public class SfxPlayer : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public SfxId id;
            [Tooltip("여럿이면 무작위로 하나.")]
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume;
            [Tooltip("이 간격 안에서는 한 번만 난다(초). 여럿이 한꺼번에 울려 찢어지는 것을 막는다.")]
            [Min(0f)] public float minInterval;
            [Tooltip("재생마다 이 사이에서 음정을 고른다. 비워 두면(0, 0) 원음 그대로.")]
            public Vector2 pitch;
        }

        [SerializeField] private Entry[] entries;

        public IReadOnlyList<Entry> Entries => entries;

        /// <summary>이 반경부터 "터졌다"로 들린다. 마력 화살의 착탄(0.4)은 적중음만 난다.</summary>
        private const float BigBlast = 2f;

        private readonly Dictionary<SfxId, float> lastAt = new Dictionary<SfxId, float>();
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private AudioManager manager;
        private AudioSource source;

        private void Awake()
        {
            manager = GetComponent<AudioManager>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
        }

        private void OnEnable()
        {
            Sfx.Requested += Play;
            CombatEvents.OnParried += HandleParried;
            CombatEvents.OnAnyDamageDealt += HandleDamage;
            CombatEvents.OnAnySkillCast += HandleSkillCast;
            CombatEvents.OnAnyProjectileLaunched += HandleLaunched;
            CombatEvents.OnAnyAreaStrike += HandleAreaStrike;
            CombatEvents.OnPhaseShift += HandlePhaseShift;
            BreakableProp.Struck += HandleStruck;
            BreakableProp.Broken += HandleBroken;
            Enemy.Created += HandleEnemyCreated;
        }

        private void OnDisable()
        {
            Sfx.Requested -= Play;
            CombatEvents.OnParried -= HandleParried;
            CombatEvents.OnAnyDamageDealt -= HandleDamage;
            CombatEvents.OnAnySkillCast -= HandleSkillCast;
            CombatEvents.OnAnyProjectileLaunched -= HandleLaunched;
            CombatEvents.OnAnyAreaStrike -= HandleAreaStrike;
            CombatEvents.OnPhaseShift -= HandlePhaseShift;
            BreakableProp.Struck -= HandleStruck;
            BreakableProp.Broken -= HandleBroken;
            Enemy.Created -= HandleEnemyCreated;
        }

        private void Play(SfxId id)
        {
            if (entries == null) return;

            foreach (Entry e in entries)
            {
                if (e.id != id) continue;
                if (e.clips == null || e.clips.Length == 0) return;

                // 시간 정지 연출과 일시정지 메뉴에서도 나야 해서 unscaled.
                float now = Time.unscaledTime;
                if (lastAt.TryGetValue(id, out float at) && now - at < e.minInterval) return;

                AudioClip clip = e.clips[UnityEngine.Random.Range(0, e.clips.Length)];
                if (clip == null) return;

                lastAt[id] = now;
                source.pitch = e.pitch.y > 0f ? UnityEngine.Random.Range(e.pitch.x, e.pitch.y) : 1f;
                source.PlayOneShot(clip, e.volume * manager.MasterVolume * manager.SfxVolume);
                return;
            }
        }

        // ── 전투 알림 ───────────────────────────────────

        private void HandleParried(Combat defender, Combat attacker) => Play(SfxId.Parry);

        /// <summary>파괴물은 Combat이 아니라 적중 알림을 안 울린다. 따로 듣는다.</summary>
        private void HandleStruck(BreakableProp prop) => Play(SfxId.PropHit);

        private void HandleBroken(BreakableProp prop) => Play(SfxId.PropBreak);

        /// <summary>아군이 맞은 것만. 적이 맞는 소리는 적중음이 이미 낸다.</summary>
        private void HandleDamage(Combat attacker, Combat victim, float dealt)
        {
            if (victim != null && victim.TryGetComponent(out Entity body) && body.Faction == Faction.Ally)
                Play(SfxId.Hurt);
        }

        /// <summary>적의 스킬은 예고(!)가 따로 있다. 아군 시전만 낸다.</summary>
        private void HandleSkillCast(Entity caster, SkillData skill, Entity target)
        {
            if (caster != null && caster.Faction == Faction.Ally) Play(SfxId.SkillCast);
        }

        /// <summary>아군은 직업으로 가른다(마법사 = 마력탄, 나머지 = 화살). 적은 던지는 것뿐이다.</summary>
        private void HandleLaunched(Combat attacker, bool thrown)
        {
            if (attacker == null) return;

            if (attacker.Owner is Ally ally) Play(ally.Role == Role.Wizard ? SfxId.MagicShot : SfxId.ArrowShot);
            else Play(SfxId.Throw);
        }

        /// <summary>
        /// 적의 반경 판정은 폭탄 · 바위가 터지는 것이다. 마법사는 큰 장판만 터지는 소리를 내고,
        /// 궁수의 장판은 화살 비라 쏘는 소리가 난다. 근접 직업은 적중음으로 충분하다.
        /// </summary>
        private void HandleAreaStrike(Combat attacker, float radius)
        {
            if (!(attacker.Owner is Ally ally)) { Play(SfxId.Explosion); return; }

            if (ally.Role == Role.Archer) Play(SfxId.ArrowShot);
            else if (ally.Role == Role.Wizard && radius >= BigBlast) Play(SfxId.MagicBlast);
        }

        /// <summary>포효에 힘을 모으는 소리, 충격파에 터지는 소리.</summary>
        private void HandlePhaseShift(Combat boss, bool burst) => Play(burst ? SfxId.Explosion : SfxId.MagicBlast);

        /// <summary>죽음 · 가드 브레이크는 전역 알림이 없어 몸마다 붙는다. 적이 사라지면 구독도 같이 사라진다.</summary>
        private void HandleEnemyCreated(Enemy enemy)
        {
            Combat combat = enemy.Combat;
            if (combat == null) return;

            combat.OnDead += () => Sfx.Play(SfxId.EnemyDie);
            combat.OnGuardBreakChanged += broken => { if (broken) Sfx.Play(SfxId.GuardBreak); };
        }

        // ── 마우스로 누른 버튼 ──────────────────────────

        /// <summary>키보드 선택은 <see cref="KeyMenu"/>가 부른다. 마우스는 버튼이 여기저기서 만들어져 누른 자리를 직접 본다.</summary>
        private void Update()
        {
            EventSystem events = EventSystem.current;
            if (events == null || !PlayerInputController.TryGetPointerPress(out Vector2 at)) return;

            events.RaycastAll(new PointerEventData(events) { position = at }, hits);
            if (hits.Count == 0) return;

            Button button = hits[0].gameObject.GetComponentInParent<Button>();
            if (button != null && button.IsInteractable()) Play(SfxId.MenuPick);
        }
    }
}
