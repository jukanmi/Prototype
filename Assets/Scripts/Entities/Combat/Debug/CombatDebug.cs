using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Prototype
{
    [AddComponentMenu("")]
    internal sealed class CombatDebug : MonoBehaviour
    {
        private const int HistorySize = 32;
        private static CombatDebug instance;

        private readonly Dictionary<object, ActionTiming> timings = new Dictionary<object, ActionTiming>();
        private readonly Dictionary<Collider, Attack> hitboxes = new Dictionary<Collider, Attack>();
        private readonly HashSet<Combat> bodies = new HashSet<Combat>();
        private readonly Dictionary<EntityAnimator, ClipWatch> animators = new Dictionary<EntityAnimator, ClipWatch>();
        private readonly Queue<string> history = new Queue<string>(HistorySize);
        private readonly CombatDebugOverlay overlay = new CombatDebugOverlay();
        private readonly List<object> inactiveActions = new List<object>();
        private bool visible;
        private int hurtboxCount;

        internal bool Visible => visible;
        internal bool ShowHitboxes { get; set; } = true;
        internal bool ShowHurtboxes { get; set; } = true;

        private void Awake() => instance = this;

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        internal void TogglePanel()
        {
            visible = !visible;
            if (!visible) animators.Clear();
        }

        private void OnGUI()
        {
            if (visible && Event.current.type == EventType.Repaint)
                hurtboxCount = overlay.Draw(hitboxes, bodies, ShowHitboxes, ShowHurtboxes);
        }

        internal string PanelText()
        {
            var text = new StringBuilder();
            text.AppendLine($"Actions {timings.Count}  /  Hitboxes {hitboxes.Count}  /  Hurtboxes {hurtboxCount}");
            int detailRows = AppendActions(text, 4) + AppendHitboxes(text, 3);

            int skip = history.Count - Mathf.Min(8, 12 - detailRows);
            foreach (string entry in history)
                if (skip-- <= 0) text.AppendLine(entry);
            return text.ToString();
        }

        internal static bool IsTracking => instance != null;

        internal static void WriteReport(StringBuilder report)
        {
            if (instance == null) return;

            report.AppendLine($"Frame {Time.frameCount} · BattleLog {BattleLog.Mask}");
            instance.AppendActions(report, instance.timings.Count);
            instance.AppendHitboxes(report, instance.hitboxes.Count);

            foreach (string entry in instance.history) report.AppendLine(entry);
        }

        private int AppendActions(StringBuilder text, int limit)
        {
            int count = 0;
            foreach (ActionTiming action in timings.Values)
            {
                if (count == limit) break;
                text.AppendLine($"{action.Phase}  {action.Title}  |  {action.Durations}");
                count++;
            }
            return count;
        }

        private int AppendHitboxes(StringBuilder text, int limit)
        {
            int count = 0;
            foreach (var pair in hitboxes)
            {
                if (count == limit) break;
                if (!CombatDebugOverlay.IsLive(pair.Key) || pair.Value == null) continue;
                text.AppendLine($"Hitbox  {HitboxName(pair.Value)}  |  {CombatDebugOverlay.HitboxDimensions(pair.Key)}");
                count++;
            }
            return count;
        }

        internal static void BeginAction(object source, Entity owner, string label, float windup, float recovery, int stage = -1)
        {
            if (instance == null || owner == null) return;

            var timing = new ActionTiming(owner, label, windup, recovery, stage);
            instance.timings[source] = timing;
            instance.Record($"Start  {timing.Title}  {timing.Durations}");
        }

        internal static void ActivateAction(object source) => ChangePhase(source, ActionPhase.Active);
        internal static void RecoverAction(object source) => ChangePhase(source, ActionPhase.Recovery);

        private static void ChangePhase(object source, ActionPhase phase)
        {
            if (instance == null || !instance.timings.TryGetValue(source, out var timing) || timing.Phase >= phase)
                return;

            timing.Phase = phase;
            instance.timings[source] = timing;
            instance.Record($"{phase}  {timing.Title}");
        }

        internal static void EndAction(object source)
        {
            if (instance == null || !instance.timings.TryGetValue(source, out var timing)) return;

            instance.timings.Remove(source);
            instance.Record($"End  {timing.Title}  {timing.Durations}");
        }

        internal static void OpenHitbox(Attack attack, Collider collider)
        {
            if (instance == null || !CombatDebugOverlay.IsLive(collider)) return;

            instance.hitboxes[collider] = attack;
            instance.Record($"Hitbox ON  {HitboxName(attack)}  {CombatDebugOverlay.HitboxDimensions(collider)}");
        }

        internal static void CloseHitbox(Collider collider)
        {
            if (instance == null || collider == null || !instance.hitboxes.TryGetValue(collider, out var attack))
                return;

            instance.hitboxes.Remove(collider);
            if (attack != null) instance.Record($"Hitbox OFF  {HitboxName(attack)}");
        }

        internal static string HitboxName(Attack attack) => attack.Attacker != null
            ? $"{attack.Attacker.name}/{attack.name}" : attack.name;

        internal static void TrackBody(Combat body)
        {
            if (instance != null) instance.bodies.Add(body);
        }

        internal static void UntrackBody(Combat body)
        {
            if (instance != null) instance.bodies.Remove(body);
        }

        internal static void SampleClips(EntityAnimator source, Animator animator)
        {
            if (instance == null || !instance.visible) return;

            if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized || animator.layerCount == 0)
            {
                StopSamplingClips(source);
                return;
            }

            if (!instance.animators.TryGetValue(source, out var watch))
            {
                watch = new ClipWatch();
                instance.animators.Add(source, watch);
            }

            watch.Sample(instance, source.name, animator);
        }

        internal static void StopSamplingClips(EntityAnimator source)
        {
            if (instance == null || !instance.animators.TryGetValue(source, out var watch)) return;

            watch.Stop(instance, source.name);
            instance.animators.Remove(source);
        }

        private void Record(string message)
        {
            if (history.Count == HistorySize) history.Dequeue();
            history.Enqueue($"{Time.unscaledTimeAsDouble:0.000}s / #{Time.frameCount}  {message}");
        }

        private void LateUpdate()
        {
            foreach (var entry in timings)
            {
                if (entry.Value.Owner == null || !entry.Value.Owner.gameObject.activeInHierarchy)
                    inactiveActions.Add(entry.Key);
            }
            foreach (object source in inactiveActions) EndAction(source);
            inactiveActions.Clear();
        }

        internal enum ActionPhase { Windup, Active, Recovery }

        internal struct ActionTiming
        {
            internal readonly Entity Owner;
            private readonly string label;
            private readonly float windup;
            private readonly float recovery;
            private readonly int stage;
            internal ActionPhase Phase;

            internal ActionTiming(Entity owner, string label, float windup, float recovery, int stage)
            {
                Owner = owner;
                this.label = label;
                this.windup = windup;
                this.recovery = recovery;
                this.stage = stage;
                Phase = ActionPhase.Windup;
            }

            internal string Title => $"{(Owner != null ? Owner.name : "(removed)")}  {label}"
                + (stage >= 0 ? $" [{stage + 1}]" : "");
            internal string Durations => $"windup {windup:0.###}s  /  recovery {recovery:0.###}s";
        }

        private sealed class ClipWatch
        {
            private readonly List<AnimatorClipInfo> clipInfo = new List<AnimatorClipInfo>();
            private HashSet<AnimationClip> previous = new HashSet<AnimationClip>();
            private HashSet<AnimationClip> current = new HashSet<AnimationClip>();
            private bool hasSample;

            internal void Sample(CombatDebug debug, string owner, Animator animator)
            {
                current.Clear();
                animator.GetCurrentAnimatorClipInfo(0, clipInfo);
                Collect();
                if (animator.IsInTransition(0))
                {
                    animator.GetNextAnimatorClipInfo(0, clipInfo);
                    Collect();
                }

                foreach (AnimationClip clip in previous)
                    if (clip != null && !current.Contains(clip)) debug.Record($"Clip OFF  {owner} / {clip.name}");

                // 이미 재생 중인 클립을 처음 발견한 시각과 재생이 시작된 시각을 구분한다.
                string clipEvent = hasSample ? "Clip ON" : "Clip live";
                foreach (AnimationClip clip in current)
                    if (!previous.Contains(clip)) debug.Record($"{clipEvent}  {owner} / {clip.name}");

                (previous, current) = (current, previous);
                hasSample = true;
            }

            private void Collect()
            {
                foreach (AnimatorClipInfo info in clipInfo)
                    if (info.clip != null && info.weight > 0f) current.Add(info.clip);
            }

            internal void Stop(CombatDebug debug, string owner)
            {
                foreach (AnimationClip clip in previous)
                    if (clip != null) debug.Record($"Clip OFF  {owner} / {clip.name}");
            }
        }
    }
}
