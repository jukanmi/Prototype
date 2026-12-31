using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.SceneManagement;

namespace Prototype.EditorTools
{
    /// <summary>
    /// 게임을 <b>직접 해 보는</b> 자동 플레이. Boot에서 시작해 새 런을 열고, 지도에서 칸을 골라 싸우고,
    /// 보상을 줍고, 출구로 걸어 나간다. 로그 · 화면 · 요약을 <c>Logs/AutoPlay/날짜_시각/</c>에 남긴다.
    ///
    /// 키보드를 흉내 내지 않는다. <see cref="PlayerPilot"/>을 끄고 같은 창구(<see cref="Entity.Drive"/>)로 몸을 몬다 —
    /// 그래서 게임 창에 포커스가 없어도 돈다. 대신 <b>키 입력 · 메뉴 조작은 검증하지 못한다.</b>
    ///
    /// 영구 진행 파일(meta.json)은 시작할 때 떠 두었다가 끝나면 되돌린다.
    /// </summary>
    [InitializeOnLoad]
    public static class AutoPlayRunner
    {
        private const string TourMenu = "Prototype/자동 플레이 - 칸 종류별로 하나씩";
        private const string Menu = "Prototype/자동 플레이 - 처음부터 보스까지";
        private const string Key = "AutoPlay.Options";

        /// <summary>이만큼(실제 초) 아무 진전이 없으면 막힌 것으로 보고 끝낸다.</summary>
        private const float StuckSeconds = 60f;

        /// <summary>한 칸에서 이만큼 지면 그만둔다.</summary>
        private const int MaxTries = 3;

        /// <summary>칸 종류별 순회가 도는 칸. 이벤트는 내용물이 세 벌이라 셋 다 들른다.</summary>
        private static readonly (MapNodeKind kind, string scene)[] TourStops =
        {
            (MapNodeKind.Battle, SceneNames.Stage01),
            (MapNodeKind.Event, SceneNames.NodeEvent),
            (MapNodeKind.Event, SceneNames.NodeEventFight),
            (MapNodeKind.Event, SceneNames.NodeEventCamp),
            (MapNodeKind.Shop, SceneNames.NodeShop),
            (MapNodeKind.Elite, "Stage_04"),
            (MapNodeKind.Boss, SceneNames.StageBoss),
        };

        [Serializable]
        private class Options
        {
            public bool tour;
            public int nodes = 99;
            public int seed;
            public float speed = 1f;
            public string folder;
            public string meta;
            public bool hadMeta;
            public string startScene;
        }

        private class DriverTick { }

        private static Options options;
        private static readonly List<string> log = new List<string>();
        private static readonly List<string> notes = new List<string>();
        private static readonly Dictionary<string, int> problems = new Dictionary<string, int>();
        private static readonly HashSet<int> skipped = new HashSet<int>();

        private static bool running;
        private static bool runStarted;
        private static bool ending;
        private static int cleared;
        private static double startedAt;
        private static double endAt;
        private static double progressAt;
        private static string progressKey;
        private static Vector3 lastSpot;
        private static float lastMoved;
        private static float nextShot;
        private static int shots;
        private static float windowSince;
        private static string lastNodeShot;

        static AutoPlayRunner()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        // ── 시작 · 끝 ────────────────────────────────────

        [MenuItem(TourMenu, true)]
        private static bool CanStartTour() => CanStart();

        [MenuItem(TourMenu)]
        private static void StartTour() => Begin(tour: true);

        [MenuItem(Menu, true)]
        private static bool CanStart() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu)]
        private static void StartFromMenu() => Begin();

        /// <summary>자동 플레이를 건다. 결과 폴더를 돌려주고, 못 걸면 이유를 돌려준다.</summary>
        /// <param name="nodes">끝낼 칸 수. 지도보다 크면 보스까지 간다.</param>
        /// <param name="seed">지도 시드. 0이면 매번 다르다. 전투 난수는 고정되지 않는다.</param>
        /// <param name="speed">게임 빠르기.</param>
        /// <param name="tour">참이면 뽑은 지도 대신 <see cref="TourStops"/>를 한 줄로 잇는다.</param>
        public static string Begin(int nodes = 99, int seed = 0, float speed = 1f, bool tour = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "실패: 이미 플레이 중이다.";
            if (EditorApplication.isCompiling) return "실패: 컴파일 중이다.";

            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    return Refuse($"저장 안 한 씬이 있다({SceneManager.GetSceneAt(i).name}). 저장하고 다시 할 것.");

            string bootPath = EditorBuildSettings.scenes.Select(s => s.path)
                .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == "Boot");
            var boot = AssetDatabase.LoadAssetAtPath<SceneAsset>(bootPath);
            if (boot == null) return Refuse("Boot 씬을 못 찾았다.");

            string metaPath = MetaPath;
            var o = new Options
            {
                tour = tour,
                nodes = Mathf.Max(1, nodes),
                seed = seed,
                speed = Mathf.Clamp(speed, 0.5f, 4f),
                folder = Path.GetFullPath($"Logs/AutoPlay/{DateTime.Now:yyyyMMdd_HHmmss}"),
                hadMeta = File.Exists(metaPath),
                startScene = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
            };
            Directory.CreateDirectory(o.folder);
            if (o.hadMeta)
            {
                o.meta = Path.Combine(o.folder, "meta_backup.json");
                File.Copy(metaPath, o.meta, true);
            }

            SessionState.SetString(Key, JsonUtility.ToJson(o));
            EditorSceneManager.playModeStartScene = boot;
            EditorApplication.EnterPlaymode();
            return o.folder;
        }

        private static string Refuse(string why)
        {
            Debug.LogWarning($"[AutoPlay] {why}");
            return "실패: " + why;
        }

        private static string MetaPath => Path.Combine(Application.persistentDataPath, MetaProgression.FileName);

        private static void OnPlayMode(PlayModeStateChange change)
        {
            string saved = SessionState.GetString(Key, "");
            if (saved.Length == 0) return;

            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                options = JsonUtility.FromJson<Options>(saved);
                StartDriving();
            }
            else if (change == PlayModeStateChange.ExitingPlayMode)
            {
                // 사람이 도중에 멈춰도 요약은 남긴다.
                if (running && !ending) Finish("사람이 플레이를 멈췄다", exit: false);
                StopDriving();
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                options = JsonUtility.FromJson<Options>(saved);
                RestoreMeta(options);
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(options.startScene)
                    ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(options.startScene);
                SessionState.EraseString(Key);
            }
        }

        private static void RestoreMeta(Options o)
        {
            if (o.hadMeta) File.Copy(o.meta, MetaPath, true);
            else if (File.Exists(MetaPath)) File.Delete(MetaPath);   // 이번 자동 플레이가 만든 것이다
        }

        private static void StartDriving()
        {
            log.Clear();
            notes.Clear();
            problems.Clear();
            skipped.Clear();
            runStarted = ending = false;
            cleared = shots = 0;
            progressKey = lastNodeShot = null;
            nextShot = windowSince = 0f;
            startedAt = progressAt = EditorApplication.timeSinceStartup;
            running = true;

            Application.runInBackground = true;
            Application.logMessageReceived += OnLog;

            // 모든 Update보다 먼저 돌아야 이번 프레임의 의도를 같은 프레임의 상태머신이 읽는다.
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                if (loop.subSystemList[i].type != typeof(UnityEngine.PlayerLoop.Update)) continue;

                List<PlayerLoopSystem> list = loop.subSystemList[i].subSystemList.ToList();
                list.Insert(0, new PlayerLoopSystem { type = typeof(DriverTick), updateDelegate = SafeTick });
                loop.subSystemList[i].subSystemList = list.ToArray();
            }
            PlayerLoop.SetPlayerLoop(loop);
        }

        private static void StopDriving()
        {
            running = false;
            Application.logMessageReceived -= OnLog;

            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            for (int i = 0; i < loop.subSystemList.Length; i++)
                if (loop.subSystemList[i].type == typeof(UnityEngine.PlayerLoop.Update))
                    loop.subSystemList[i].subSystemList = loop.subSystemList[i].subSystemList
                        .Where(s => s.type != typeof(DriverTick)).ToArray();
            PlayerLoop.SetPlayerLoop(loop);
        }

        private static void SafeTick()
        {
            if (!running) return;
            try { Tick(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish("러너 자체 오류 — " + e.Message);
            }
        }

        // ── 한 프레임 ────────────────────────────────────

        /// <summary>이보다 긴 프레임은 멈춘 것으로 보인다.</summary>
        private const float HitchSeconds = 0.3f;

        private static void Tick()
        {
            if (ending)
            {
                // 마지막 화면이 파일로 써질 틈을 준다.
                if (EditorApplication.timeSinceStartup >= endAt) EditorApplication.ExitPlaymode();
                return;
            }

            // 눈에 보이게 멈춘 프레임. 어느 칸에서 났는지 진행 기록 사이에 남는다.
            if (Time.unscaledDeltaTime >= HitchSeconds)
                Note($"끊김 {Time.unscaledDeltaTime:0.00}초 — {SceneManager.GetActiveScene().name}");

            GameManager gm = GameManager.Instance;
            SceneLoader loader = SceneLoader.Instance;
            if (gm == null || loader == null || loader.IsBusy) { CheckStuck("전환"); return; }

            if (SkipCutscene()) return;
            if (Time.timeScale > 0f && !GameplayModal.IsOpen) Time.timeScale = options.speed;

            if (!runStarted)
            {
                if (!SceneManager.GetSceneByName(SceneNames.MainMenu).isLoaded) { CheckStuck("부팅"); return; }

                if (options.seed != 0) gm.Configure(gm.RunStage, options.seed);
                PlayLog.StartSession(Path.Combine(options.folder, "playlog.json"));   // 사람의 기록과 섞이지 않게
                if (!gm.StartNewRun()) { Finish("런을 열지 못했다"); return; }

                if (options.tour) UseTourMap(gm);

                loader.SwapTo(SceneNames.RunMap, SceneNames.MainMenu);
                runStarted = true;
                return;
            }

            if (gm.CurrentNode == null) { PickNode(gm); return; }

            PlayNode node = PlayLog.Node;
            string place = $"{gm.FloorNumber}층 {gm.CurrentNode.Kind} {gm.CurrentNode.Scene}";
            if (node != null && node.result == PlayNode.Defeated)
            {
                Retry(place, node.attempt);
                return;
            }

            bool won = node != null && node.result == PlayNode.Cleared;
            if (won && !gm.HasNextNode) { cleared++; Finish("보스까지 클리어"); return; }

            if (lastNodeShot != place && Time.timeSinceLevelLoad > 2f) { lastNodeShot = place; Shoot("start"); }
            if (Time.unscaledTime >= nextShot) { nextShot = Time.unscaledTime + 15f; Shoot("play"); }

            Drive(gm, won);
        }

        /// <summary>뽑힌 지도를 한 줄짜리 순회 지도로 바꾼다. 게임 코드에 구멍을 내지 않으려고 리플렉션을 쓴다.</summary>
        private static void UseTourMap(GameManager gm)
        {
            var floors = new List<MapNode[]>();
            for (int i = 0; i < TourStops.Length; i++)
                floors.Add(new[]
                {
                    new MapNode(i, i, 0, TourStops[i].kind, TourStops[i].scene,
                                i + 1 < TourStops.Length ? new[] { i + 1 } : null),
                });

            typeof(GameManager).GetProperty(nameof(GameManager.Progress))
                .SetValue(gm, new RunMapProgress(new RunMap(0, floors)));
        }

        /// <summary>패배 창의 재시작 단추를 누른다. 전투 지휘자가 치울 것을 치우고 같은 칸을 다시 연다.</summary>
        private static void Retry(string place, int attempt)
        {
            if (attempt >= MaxTries) { Finish($"{place}에서 {attempt}번 패배"); return; }

            UnityEngine.UI.Button button = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>()
                .FirstOrDefault(b => b.IsInteractable()
                                     && b.GetComponentInChildren<UnityEngine.UI.Text>() is UnityEngine.UI.Text t
                                     && t.text.Contains("재시작"));
            if (button == null) { CheckStuck("재시작 단추 없음"); return; }

            Note($"{place}에서 패배 ({attempt}번째) — 재시작");
            Shoot("defeat");
            skipped.Clear();
            lastNodeShot = null;
            button.onClick.Invoke();
        }

        /// <summary>
        /// 컷신은 보지 않고 바로 건너뛴다. 닫는 일은 창이 스스로 한다(다음 LateUpdate) — 멈춘 시간과 뒤따르는 보상이 거기서 풀린다.
        /// 지도에서 뜬 것을 두고 칸에 들어가면 전투 위에 컷신이 남으므로 무엇보다 먼저 본다.
        /// </summary>
        private static bool SkipCutscene()
        {
            if (!CutsceneScreen.IsOpen) return false;

            var ui = UnityEngine.Object.FindAnyObjectByType<CutsceneScreen>();
            if (ui == null) { CheckStuck("컷신"); return true; }

            System.Reflection.FieldInfo finished = typeof(CutsceneScreen)
                .GetField("finished", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (!(bool)finished.GetValue(ui)) Note("컷신 건너뜀");
            finished.SetValue(ui, true);
            CheckStuck("컷신");
            return true;
        }

        private static void PickNode(GameManager gm)
        {
            if (!SceneManager.GetSceneByName(SceneNames.RunMap).isLoaded) { CheckStuck("지도"); return; }

            if (gm.Progress.Visited.Count > cleared)
            {
                cleared = gm.Progress.Visited.Count;
                skipped.Clear();
            }
            if (cleared >= options.nodes) { Finish($"목표한 {options.nodes}칸을 끝냈다"); return; }

            // 싸우는 칸을 먼저 고른다. 없으면 아무 칸이나.
            MapNode next = gm.Map.Nodes.Where(n => gm.Progress.CanSelect(n.Id))
                .OrderByDescending(n => n.Kind == MapNodeKind.Battle ? 2 : RunMapRules.IsBattle(n.Kind) ? 1 : 0)
                .FirstOrDefault();
            if (next == null) { CheckStuck("고를 칸 없음"); return; }

            // 곡은 지도 화면(RunMapScreen.EnterNode)이 바꾼다. 그 화면을 건너뛰므로 여기서 똑같이 바꾼다.
            Action bgm = RunMapRules.IsBattle(next.Kind)
                ? (Action)(() => AudioManager.Instance?.PlayBattleBgm())
                : () => AudioManager.Instance?.PlayMenuBgm();
            if (gm.EnterNode(next.Id, SceneNames.RunMap, bgm)) Note($"{next.Floor + 1}층 {next.Kind} {next.Scene} 진입");
            CheckStuck("칸 고르기");
        }

        // ── 몸 몰기 ──────────────────────────────────────

        private static void Drive(GameManager gm, bool won)
        {
            var pilot = UnityEngine.Object.FindAnyObjectByType<PlayerPilot>();
            Entity body = pilot != null ? pilot.Body : null;
            if (body == null || !body.isActiveAndEnabled) { CheckStuck("몸 없음"); return; }

            pilot.enabled = false;
            body.ClearCommand();
            body.TickPilotTimers(TimeControl.DeltaTime);

            int enemies = BattleRegistry.AliveEnemyCount();
            float enemyHealth = BattleRegistry.Enemies.Where(e => e != null && e.Combat != null && !e.Combat.IsDead)
                                              .Sum(e => e.Combat.Health.CurValue);
            Vector3 at = body.transform.position;
            CheckStuck($"{gm.CurrentNode.Id}|{won}|{enemies}|{enemyHealth:0}|{Mathf.RoundToInt(at.x)}");

            if (HandleWindow(gm)) return;
            if (TimeControl.IsFrozen || GameplayModal.IsOpen || body.IsEntering || body.IsCommanded || body.IsBusy) return;
            if (CombatStateRules.IsStunned(body.Combat.CombatState)) return;

            Entity foe = enemies > 0 ? BattleRegistry.NearestEnemy(at) : null;
            if (foe != null) { Fight(body, foe); return; }

            if (won && PickUpLoot(body)) return;
            if (!RunMapRules.IsBattle(gm.CurrentNode.Kind) && TalkAround(body)) return;

            Walk(body, Vector3.right);   // 다음 방 · 출구는 늘 오른쪽이다
        }

        private static void Fight(Entity body, Entity foe)
        {
            Vector3 gap = foe.transform.position - body.transform.position;

            // 한 줄에 서야 맞는다(벨트스크롤). 깊이부터 맞추고 붙는다.
            bool close = Mathf.Abs(gap.x) <= 1.3f && Mathf.Abs(gap.z) <= 0.35f;
            if (!close)
            {
                Walk(body, new Vector3(Mathf.Abs(gap.x) > 1f ? gap.x : 0f, 0f, Mathf.Abs(gap.z) > 0.2f ? gap.z : 0f));
                return;
            }

            body.BufferAttack(body.AttackBufferWindow);
            body.Drive(Command.Attack, new Vector3(Mathf.Sign(gap.x), 0f, 0f));
        }

        /// <summary>
        /// 떠 있는 창을 사람 속도로 넘긴다. 대화는 첫 선택지를 고르고, 상점은 구경만 하고 닫는다.
        /// 창이 없으면 거짓.
        /// </summary>
        private static bool HandleWindow(GameManager gm)
        {
            if (!GameplayModal.IsOpen && !DialogueWindow.IsOpen) { windowSince = Time.unscaledTime; return false; }
            if (Time.unscaledTime - windowSince < 2f) return true;
            windowSince = Time.unscaledTime;
            Shoot("window");

            // 상점은 대화창을 조작 설명으로 같이 띄운다 — 상점부터 닫아야 둘 다 닫힌다.
            if (gm.CurrentNode.Kind == MapNodeKind.Shop && PlayLog.ShopOpen)
            {
                var shop = UnityEngine.Object.FindAnyObjectByType<NodeSceneController>();
                Note("상점 창 닫음");
                var flow = (ShopNodeFlow)typeof(NodeSceneController)
                    .GetField("shopFlow", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .GetValue(shop);
                flow.Close();
                return true;
            }

            UnityEngine.UI.Button button = null;
            var talk = UnityEngine.Object.FindAnyObjectByType<DialogueWindow>();
            if (talk != null)
                button = talk.GetComponentsInChildren<UnityEngine.UI.Button>().Where(b => b.IsInteractable())
                             .OrderByDescending(b => b.name.StartsWith("Choice_")).ThenBy(b => b.name).FirstOrDefault();
            if (button == null) { Note("넘길 줄 모르는 창이 떠 있다"); return true; }

            string text = string.Join(" / ", button.GetComponentsInChildren<UnityEngine.UI.Text>().Select(t => t.text));
            Note($"대화 — {text.Replace("\n", " ")}");
            button.onClick.Invoke();
            return true;
        }

        /// <summary>비전투 칸의 말 걸 곳을 한 번씩 들른다. 다 들렀으면 거짓.</summary>
        private static bool TalkAround(Entity body)
        {
            Interactable spot = UnityEngine.Object.FindObjectsByType<Interactable>()
                .Where(i => i.enabled && i.GetComponent<LootPickup>() == null && !skipped.Contains(i.GetHashCode()))
                .OrderBy(i => (i.transform.position - body.transform.position).sqrMagnitude)
                .FirstOrDefault();
            if (spot == null) return false;

            Vector3 gap = spot.transform.position - body.transform.position;
            gap.y = 0f;
            if (gap.magnitude > 1.2f) { Walk(body, gap); return true; }

            Note($"말 걸기 — {spot.Label}");
            skipped.Add(spot.GetHashCode());
            spot.Interact();
            return true;
        }

        /// <summary>바닥의 보상을 가까운 것부터 줍는다. 주울 것이 없으면 거짓.</summary>
        private static bool PickUpLoot(Entity body)
        {
            // 유물은 교체 창을 띄우므로 건드리지 않는다.
            LootPickup loot = UnityEngine.Object.FindObjectsByType<LootPickup>()
                .Where(l => l.name != "Loot_Relic" && !skipped.Contains(l.gameObject.GetHashCode()))
                .Where(l => l.TryGetComponent(out Interactable spot) && spot.enabled)
                .OrderBy(l => (l.transform.position - body.transform.position).sqrMagnitude)
                .FirstOrDefault();
            if (loot == null) return false;

            Vector3 gap = loot.transform.position - body.transform.position;
            gap.y = 0f;
            if (gap.magnitude > 0.6f) { Walk(body, gap); return true; }

            Interactable target = loot.GetComponent<Interactable>();
            Note($"주움 — {target.Label}");
            skipped.Add(loot.gameObject.GetHashCode());
            Shoot("loot");
            target.Interact();
            return true;
        }

        private static void Walk(Entity body, Vector3 direction)
        {
            direction.y = 0f;
            direction.Normalize();

            // 장애물에 걸리면 위아래로 비켜 간다.
            Vector3 at = body.transform.position;
            if ((at - lastSpot).sqrMagnitude > 0.04f) { lastSpot = at; lastMoved = Time.time; }
            float still = Time.time - lastMoved;
            if (still > 1f) direction = new Vector3(direction.x * 0.3f, 0f, ((int)(still / 1.5f) & 1) == 0 ? 1f : -1f).normalized;

            body.Drive(Command.Move, direction);
        }

        // ── 기록 ─────────────────────────────────────────

        /// <summary>같은 상태가 오래 이어지면 막힌 것이다.</summary>
        private static void CheckStuck(string key)
        {
            double now = EditorApplication.timeSinceStartup;
            if (key != progressKey) { progressKey = key; progressAt = now; }
            else if (now - progressAt > StuckSeconds) Finish($"{StuckSeconds:0}초 동안 진전이 없다 ({key})");
        }

        private static void Note(string text) => notes.Add($"{EditorApplication.timeSinceStartup - startedAt,6:0.0}s  {text}");

        private static void OnLog(string message, string stack, LogType type)
        {
            log.Add($"[{type}] {message}" + (type == LogType.Exception || type == LogType.Error ? "\n" + stack : ""));

            string first = message.Split('\n')[0];
            if (first.StartsWith("[Loot]") || first.StartsWith("[Battle]")) Note(first);
            if (type == LogType.Log) return;

            string id = $"{type}: {first}";
            problems[id] = problems.TryGetValue(id, out int n) ? n + 1 : 1;
        }

        private static void Shoot(string tag)
            => ScreenCapture.CaptureScreenshot(Path.Combine(options.folder, $"{++shots:000}_{tag}.png"));

        private static void Finish(string why, bool exit = true)
        {
            if (ending) return;
            ending = true;
            endAt = EditorApplication.timeSinceStartup + 1.0;
            if (exit) Shoot("end");

            GameManager gm = GameManager.Instance;
            var sb = new StringBuilder();
            sb.AppendLine($"# 자동 플레이 결과\n\n- 끝난 이유: {why}\n- 끝낸 칸: {cleared}{(gm != null && gm.Map != null ? $" / {gm.Map.FloorCount}" : "")}");
            sb.AppendLine($"- 걸린 시간: {EditorApplication.timeSinceStartup - startedAt:0}초 (빠르기 {options.speed}배)");
            sb.AppendLine($"\n## 오류 · 경고 {problems.Count}종\n");
            foreach (KeyValuePair<string, int> p in problems.OrderBy(p => p.Key.StartsWith("Warning")).ThenByDescending(p => p.Value))
                sb.AppendLine($"- {p.Value}회 {p.Key}");
            sb.AppendLine("\n## 진행\n");
            foreach (string n in notes) sb.AppendLine("- " + n);
            if (gm != null) sb.AppendLine($"\n## 마지막 상태\n\n```\n{DebugReport.Describe()}\n```");

            File.WriteAllText(Path.Combine(options.folder, "summary.md"), sb.ToString(), new UTF8Encoding(false));
            File.WriteAllLines(Path.Combine(options.folder, "log.txt"), log);
            Debug.Log($"[AutoPlay] {why} → {options.folder}");
        }
    }
}
