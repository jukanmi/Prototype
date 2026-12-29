using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace Prototype
{
    [AddComponentMenu("")]
    internal sealed class CombatDebug : MonoBehaviour
    {
        private const string ToggleCode = "vmfhxhxkdlq";
        private const int HistorySize = 12;
        private static CombatDebug instance;

        private readonly Dictionary<object, ActionTiming> timings = new Dictionary<object, ActionTiming>();
        private readonly Dictionary<Collider, Attack> hitboxes = new Dictionary<Collider, Attack>();
        private readonly HashSet<Combat> bodies = new HashSet<Combat>();
        private readonly Dictionary<EntityAnimator, ClipWatch> animators = new Dictionary<EntityAnimator, ClipWatch>();
        private readonly Queue<string> history = new Queue<string>(HistorySize);
        private readonly CombatDebugOverlay overlay = new CombatDebugOverlay();
        private readonly List<object> inactiveActions = new List<object>();
        private int matchedKeys;
        private float offNoticeUntil;
        private bool visible;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            var host = new GameObject("Combat Debug");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<CombatDebug>();
            instance.visible = Application.isEditor;
        }

        private void OnEnable() => InputSystem.onEvent += OnInputEvent;
        private void OnDisable() => InputSystem.onEvent -= OnInputEvent;

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) matchedKeys = 0;
        }

        private void OnInputEvent(InputEventPtr inputEvent, InputDevice device)
        {
            if (!(device is Keyboard) || (!inputEvent.IsA<StateEvent>() && !inputEvent.IsA<DeltaStateEvent>()))
                return;

            // 물리 키를 읽어 한/영 입력 모드와 게임의 액션 맵에 관계없이 동작한다.
            foreach (InputControl control in inputEvent.EnumerateChangedControls(device, 0.5f))
            {
                if (!(control is KeyControl key)) continue;

                int letter = (int)key.keyCode - (int)Key.A;
                char typed = letter >= 0 && letter <= 'z' - 'a' ? (char)('a' + letter) : '\0';
                matchedKeys = typed == ToggleCode[matchedKeys] ? matchedKeys + 1 : typed == ToggleCode[0] ? 1 : 0;
                if (matchedKeys != ToggleCode.Length) continue;

                matchedKeys = 0;
                visible = !visible;
                if (visible) continue;

                animators.Clear();
                history.Clear();
                offNoticeUntil = Time.unscaledTime + 1.5f;
            }
        }

        internal static void BeginAction(object source, Entity owner, string label, float windup, float recovery, int stage = -1)
        {
            if (instance == null || owner == null) return;

            var timing = new ActionTiming(owner, label, windup, recovery, stage);
            instance.timings[source] = timing;
            if (instance.visible) instance.Record($"Start  {timing.Title}  {timing.Durations}");
        }

        internal static void ActivateAction(object source) => ChangePhase(source, ActionPhase.Active);
        internal static void RecoverAction(object source) => ChangePhase(source, ActionPhase.Recovery);

        private static void ChangePhase(object source, ActionPhase phase)
        {
            if (instance == null || !instance.timings.TryGetValue(source, out var timing) || timing.Phase >= phase)
                return;

            timing.Phase = phase;
            instance.timings[source] = timing;
            if (instance.visible) instance.Record($"{phase}  {timing.Title}");
        }

        internal static void EndAction(object source)
        {
            if (instance == null || !instance.timings.TryGetValue(source, out var timing)) return;

            instance.timings.Remove(source);
            if (instance.visible) instance.Record($"End  {timing.Title}  {timing.Durations}");
        }

        internal static void OpenHitbox(Attack attack, Collider collider)
        {
            if (instance == null || !collider.gameObject.activeInHierarchy) return;

            instance.hitboxes[collider] = attack;
            if (instance.visible)
                instance.Record($"Hitbox ON  {HitboxName(attack)}  {CombatDebugOverlay.HitboxDimensions(collider)}");
        }

        internal static void CloseHitbox(Collider collider)
        {
            if (instance == null || collider == null || !instance.hitboxes.TryGetValue(collider, out var attack))
                return;

            instance.hitboxes.Remove(collider);
            if (instance.visible) instance.Record($"Hitbox OFF  {HitboxName(attack)}");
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

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;

            if (visible) overlay.Draw(timings.Values, hitboxes, bodies, history);
            else if (Time.unscaledTime < offNoticeUntil) overlay.DrawOffNotice();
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
