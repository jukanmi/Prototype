using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    [RequireComponent(typeof(AssistManager))]
    public sealed class CastDirector : MonoBehaviour
    {
        // ── 웨이브가 끝나면 남은 시전을 회수한다 (StageDirector.AnyWaveCleared) ──

#if UNITY_EDITOR
        // 에디트 모드(EditMode 테스트)에서도 꽂혀 있어야 예전 동작과 같다.
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InstallStageHooks()
        {
            StageDirector.AnyWaveCleared -= RecallScene;
            StageDirector.AnyWaveCleared += RecallScene;
        }

        [SerializeField, Min(0f)] private float impactGapSeconds = 0.2f;
        [SerializeField, Min(0f)] private float maxReactionWaitSeconds = 1f;
        private AssistManager assists;
        private BulletTimeController bulletTime;
        private int generation;
        private Action<int> consumeSlot;
        private readonly HashSet<int> consumedSlots = new HashSet<int>();
        private int slotCount;
        private bool aborting;
        private Ally activeCaster;
        private readonly HashSet<Entity> slotVictims = new HashSet<Entity>();
        public bool IsResolving { get; private set; }
        public AssistManager Assists => assists != null ? assists : assists = GetComponent<AssistManager>();

        public void Configure(Player hero, BulletTimeController controller)
        {
            bulletTime = controller;
            Assists.Initialize(hero);
        }

        public CastTicket Cast(CastRequest request, Action<CastTicket> completed = null)
            => Assists.Queue(request, completed);

        public bool IsCasterBusy(Ally ally) => Assists.IsBusy(ally);

        public void EndSelection() => Assists.EndSelection();

        public IEnumerator Resolve(IReadOnlyList<CastRequest> requests, Action<int> consumed)
        {
            if (IsResolving) yield break;
            IsResolving = true;
            consumeSlot = consumed;
            consumedSlots.Clear();
            slotCount = requests.Count;
            int run = generation;
            // Only selection freezes the battlefield. Confirmation resumes live combat.
            TimeControl.Reset();
            Assists.BeginSelection();
            // Bind each card to its chosen enemy before any earlier card moves that enemy.
            var prepared = new List<CastRequest>(requests.Count);
            foreach (CastRequest request in requests) prepared.Add(RefreshChainRequest(request));
            // 동료는 전부 주인공 곁에 바로 나타난다. 첫 스킬은 아무것도 기다리지 않는다.
            Assists.PrepareFormation(prepared);
            for (int i = 0; i < prepared.Count && run == generation; i++)
            {
                CastRequest request = RefreshChainRequest(prepared[i]);
                if (run != generation) yield break;
                int index = i;
                activeCaster = request.Caster;
                slotVictims.Clear();
                CastTicket ticket = Cast(request, _ => Consume(index));
                if (ticket == null) { Consume(index); continue; }
                while (run == generation && !ticket.IsDone) yield return null;
                // Finish this hand slot, including detached attacks, before starting the next.
                float effectWait = 0f;
                while (run == generation && HasCastEffects && effectWait < 10f)
                { effectWait += TimeControl.DeltaFor(TimeDomain.Cast); yield return null; }
                if (run != generation) yield break;
                if (HasCastEffects)
                {
                    Debug.LogWarning("Assist effects exceeded the 10 second completion budget; cancelling remaining effects.", this);
                    Projectile.CancelCastEffects();
                    Installation.CancelCastEffects();
                }
                // 때리고 나면 바로 사라진다. 뒤에 이 동료의 차례가 또 있으면 남아서 기다린다.
                if (!UsedLater(prepared, i, request.Caster)) Assists.Dismiss(request.Caster);
                // Give this impact time to visibly move its victims before the next card aims.
                float reactionWait = 0f;
                float reactionLimit = Mathf.Max(impactGapSeconds, maxReactionWaitSeconds);
                while (run == generation && (reactionWait < impactGapSeconds ||
                    (reactionWait < reactionLimit && HasMovingVictims)))
                { reactionWait += TimeControl.DeltaFor(TimeDomain.Cast); yield return null; }
            }
            if (run != generation) yield break;
            Assists.ReleaseFormation();
            while (run == generation && !Assists.FormationGone) yield return null;
            if (run != generation) yield break;
            IsResolving = false;
            activeCaster = null;
            slotVictims.Clear();
            consumeSlot = null;
            slotCount = 0;
            TimeControl.Reset();
            Assists.EndSelection();
        }

        private static bool HasCastEffects => Projectile.HasCastEffects || Installation.HasCastEffects;

        private static bool UsedLater(List<CastRequest> requests, int index, Ally caster)
        {
            for (int j = index + 1; j < requests.Count; j++)
                if (requests[j].Caster == caster) return true;
            return false;
        }

        private bool HasMovingVictims
        {
            get
            {
                foreach (Entity enemy in slotVictims)
                    if (enemy != null && !enemy.Combat.IsDead &&
                        enemy.Physics.HorizontalVelocity.sqrMagnitude > 0.0225f) return true;
                return false;
            }
        }

        public static CastRequest RefreshChainRequest(CastRequest request)
        {
            if (!request.IsValid) return request;
            Entity target = request.TargetEntity;
            if (target == null || target.Combat.IsDead || !target.IsTargetable || !target.gameObject.activeInHierarchy)
                target = request.Target.type == TargetingType.GroundPoint
                    ? BattleRegistry.NearestEnemy(request.Target.point)
                    : BattleRegistry.PickEnemy(request.Caster.transform.position, request.Skill.targetPick);
            if (target == null) return request;
            TargetInfo aim = request.Target;
            if (request.Skill.targeting == TargetingType.GroundPoint)
                aim = TargetInfo.Ground(target.Physics.GroundPosition);
            else if (request.Skill.targeting == TargetingType.Direction)
                aim = TargetInfo.Dir(target.Physics.GroundPosition - request.Caster.Physics.GroundPosition);
            return new CastRequest(request.Caster, request.Skill, aim, request.DamageScale, true, target);
        }

        private void Consume(int index)
        {
            if (consumedSlots.Add(index)) consumeSlot?.Invoke(index);
        }

        public void Abort()
        {
            if (aborting) return;
            aborting = true;
            generation++;
            IsResolving = false;
            activeCaster = null;
            slotVictims.Clear();
            Assists.RecallAll();
            Projectile.CancelCastEffects();
            Installation.CancelCastEffects();
            for (int i = 0; i < slotCount; i++) Consume(i);
            consumeSlot = null;
            slotCount = 0;
            TimeControl.Reset();
            bulletTime?.CancelAssistSequence();
            aborting = false;
        }

        public static void RecallScene()
        {
            foreach (var director in FindObjectsByType<CastDirector>()) director.Abort();
        }

        private void HandleHitLanded(Combat attacker, Combat victim)
        {
            if (IsResolving && attacker != null && attacker.Owner == activeCaster &&
                victim != null && victim.Owner != null && victim.Owner.Faction == Faction.Enemy)
                slotVictims.Add(victim.Owner);
        }

        private void OnEnable() => CombatEvents.OnAnyHitLanded += HandleHitLanded;
        private void OnDisable()
        {
            CombatEvents.OnAnyHitLanded -= HandleHitLanded;
            Abort();
        }
    }
}
