// 디버그 저장(F9)의 내용 — 모아 둔 콘솔 로그(DebugLogBuffer), 지금 게임 상태 글(DebugReport), 폴더에 쓰기(DebugCaptureFiles).
// 누르는 것과 찍는 것은 DebugCapture가 맡는다. 전부 이 PC에만 남는다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Prototype
{
    /// <summary>
    /// 최근 콘솔 로그. 같은 줄이 이어지면 횟수로 접는다 — 매 프레임 나는 예외 하나가 앞의 기록을 다 밀어내지 않게.
    /// 로그는 다른 스레드에서도 오므로 잠그고 쓴다.
    /// </summary>
    public sealed class DebugLogBuffer
    {
        private sealed class Line
        {
            public DateTime at;
            public LogType type;
            public string message;
            public string stack;
            public int count;
        }

        private readonly int capacity;
        private readonly Queue<Line> lines = new Queue<Line>();
        private Line last;
        private int dropped;

        public DebugLogBuffer(int capacity) => this.capacity = Mathf.Max(1, capacity);

        public static bool IsError(LogType type)
            => type == LogType.Error || type == LogType.Exception || type == LogType.Assert;

        public void Add(string message, string stack, LogType type)
        {
            lock (lines)
            {
                if (last != null && last.type == type && last.message == message)
                {
                    last.count++;
                    return;
                }

                last = new Line { at = DateTime.Now, type = type, message = message, stack = stack, count = 1 };
                lines.Enqueue(last);
                if (lines.Count <= capacity) return;
                lines.Dequeue();
                dropped++;
            }
        }

        /// <summary>오래된 것부터. 스택은 오류에만 붙인다.</summary>
        public string Write()
        {
            var sb = new StringBuilder();
            lock (lines)
            {
                if (dropped > 0) sb.AppendLine($"(앞의 {dropped}줄은 밀려났다)");
                foreach (Line l in lines)
                {
                    sb.Append($"{l.at:HH:mm:ss.fff} [{l.type}] {l.message}");
                    if (l.count > 1) sb.Append($"  (x{l.count})");
                    sb.AppendLine();
                    if (IsError(l.type) && !string.IsNullOrEmpty(l.stack)) sb.AppendLine(l.stack.TrimEnd());
                }
            }
            return sb.ToString();
        }

        public int ErrorCount
        {
            get
            {
                int n = 0;
                lock (lines)
                    foreach (Line l in lines)
                        if (IsError(l.type)) n += l.count;
                return n;
            }
        }
    }

    /// <summary>
    /// 지금 게임 상태를 글로. <b>무언가 깨졌을 때 누르는 도구다</b> — 한 토막이 예외를 내도 나머지는 적는다.
    /// </summary>
    public static class DebugReport
    {
        public static string Describe()
        {
            var sb = new StringBuilder();
            Section(sb, "환경", Environment);
            Section(sb, "런", RunState);
            Section(sb, "파티", s => Bodies(s, BattleRegistry.Allies));
            Section(sb, "적", s => Bodies(s, BattleRegistry.Enemies));
            if (CombatDebug.IsTracking) Section(sb, "전투 디버그", CombatDebug.WriteReport);
            return sb.ToString();
        }

        public static void Section(StringBuilder sb, string title, Action<StringBuilder> write)
        {
            sb.AppendLine($"== {title}");
            try { write(sb); }
            catch (Exception e) { sb.AppendLine($"(못 읽었다 — {e.GetType().Name}: {e.Message})"); }
            sb.AppendLine();
        }

        private static void Environment(StringBuilder sb)
        {
            sb.AppendLine($"시각: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"버전: {Application.version} · Unity {Application.unityVersion} · {Application.platform}");
            if (PlayLog.Session != null) sb.AppendLine($"플레이 코드: {PlayLog.Session.code}");

            var scenes = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++) scenes.Add(SceneManager.GetSceneAt(i).name);
            sb.AppendLine($"씬: {string.Join(", ", scenes)}");

            sb.AppendLine($"화면: {Screen.width}x{Screen.height} · 최근 프레임 {Time.unscaledDeltaTime * 1000f:0.0}ms");
            sb.AppendLine($"timeScale: {Time.timeScale:0.##} · 창 열림: {GameplayModal.IsOpen}");
            sb.AppendLine($"기기: {SystemInfo.operatingSystem} · {SystemInfo.processorType} · {SystemInfo.graphicsDeviceName}");
        }

        private static void RunState(StringBuilder sb)
        {
            if (PlayLog.Run != null) sb.AppendLine($"시드: {PlayLog.Run.seed} · 파티: {PlayLog.Run.party}");

            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentNode != null)
                sb.AppendLine($"노드: {gm.FloorNumber}/{gm.FloorCount}층 {gm.CurrentNode.Kind} ({gm.CurrentNode.Scene})");
            else
                sb.AppendLine("노드: 없음");

            RunProgression run = RunProgression.Current;
            sb.AppendLine($"골드: {run.Gold} · 남은 부활: {run.Revives}");

            MetaProgression meta = MetaProgression.Current;
            sb.AppendLine($"제단: {Join((MetaUpgrade[])Enum.GetValues(typeof(MetaUpgrade)), u => $"{MetaRules.Label(u)} {meta.LevelOf(u)}")}");
            sb.AppendLine($"총공격 편성: {Join(run.AssaultSlots, s => string.IsNullOrEmpty(s) ? "-" : s)}");
            sb.AppendLine($"스킬: {Join(run.SkillCounts, p => $"{p.Key} x{p.Value}")}");
            sb.AppendLine($"유물: {Join(run.Relics, r => r.Label)}");
            sb.AppendLine($"스크롤: {Join(run.Scrolls, s => s.Label)}");
            sb.AppendLine($"발동 중: {Join(run.ActiveScrolls, a => a.IsTimed ? $"{a.Data.Label} {a.Left:0.0}초" : a.Data.Label)}");
        }

        private static void Bodies(StringBuilder sb, IReadOnlyList<Entity> bodies)
        {
            int n = 0;
            foreach (Entity e in bodies)
            {
                if (e == null) continue;
                n++;
                Vector3 p = e.transform.position;
                sb.AppendLine($"{e.name}: 체력 {e.Combat.Health.CurValue:0}/{e.Combat.Health.MaxValue:0} · {e.Combat.CombatState}"
                              + $" · 위치 ({p.x:0.0}, {p.y:0.0}, {p.z:0.0})"
                              + (e == BattleRegistry.Controlled ? " · 조작 중" : ""));
            }
            if (n == 0) sb.AppendLine("없음");
        }

        private static string Join<T>(IEnumerable<T> items, Func<T, string> label)
        {
            var names = new List<string>();
            foreach (T item in items) names.Add(label(item));
            return names.Count > 0 ? string.Join(", ", names) : "없음";
        }
    }

    /// <summary>한 번 누를 때마다 폴더 하나. 기록 폴더 안에 두어 F8의 "폴더 열기"로 같이 나온다.</summary>
    public static class DebugCaptureFiles
    {
        public const string ScreenFile = "screen.png";
        public const string LogFile = "log.txt";
        public const string StateFile = "state.txt";
        public const string PlayLogFile = "playlog.json";

        public static string Root => Path.Combine(PlayLog.Folder, "Captures");

        /// <summary>만든 폴더 경로를 돌려준다. 빈 것(null)은 파일을 안 만든다. 쓰기에 실패하면 예외를 낸다.</summary>
        public static string Save(string root, DateTime at, byte[] png, string log, string state, string playLog)
        {
            string stem = Path.Combine(root, $"{at:yyyyMMdd_HHmmss}");
            string folder = stem;
            for (int i = 2; Directory.Exists(folder); i++) folder = $"{stem}_{i}";
            Directory.CreateDirectory(folder);

            var utf8 = new UTF8Encoding(true);   // 메모장에서도 한글이 안 깨지게
            if (log != null) File.WriteAllText(Path.Combine(folder, LogFile), log, utf8);
            if (state != null) File.WriteAllText(Path.Combine(folder, StateFile), state, utf8);
            if (playLog != null) File.WriteAllText(Path.Combine(folder, PlayLogFile), playLog, new UTF8Encoding(false));
            if (png != null) File.WriteAllBytes(Path.Combine(folder, ScreenFile), png);
            return folder;
        }
    }
}
