// 플레이 테스트 기록 — 설문 답과 짝지어 볼 수치를 플레이한 PC에만 남긴다. 밖으로 보내지 않는다.
// 데이터(PlaySession → PlayRun → PlayNode → PlayStats)와 저장(PlayLog)이 여기 있고,
// 수집은 PlayLogRecorder, 글 · 표로 바꾸기는 PlayLogReport, 화면은 PlayLogWindow가 맡는다.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Prototype
{
    /// <summary>이름별 횟수 한 줄. JsonUtility가 Dictionary를 못 써서 목록으로 든다.</summary>
    [Serializable]
    public class NamedCount
    {
        public string name;
        public int count;

        public static void Add(List<NamedCount> list, string name, int count = 1)
        {
            NamedCount found = list.Find(n => n.name == name);
            if (found != null) found.count += count;
            else list.Add(new NamedCount { name = name, count = count });
        }
    }

    /// <summary>세는 값 전부. 칸마다 하나씩 들고, 볼 때 더한다(<see cref="Add"/>).</summary>
    [Serializable]
    public class PlayStats
    {
        // ── 1. 자동 스킬 · 총공격 ──
        public int swings;                 // 주인공 평타 수
        public int autoSkills;             // 평타로 나간 동료 스킬
        public float autoSkillDamage;
        public List<NamedCount> autoSkillNames = new List<NamedCount>();
        public int assaults;
        public float assaultDamage;
        public float partyDamage;          // 파티가 준 피해 전부
        public float gaugeIdleSeconds;     // 총공격이 준비됐는데 안 쓴 시간(적이 있을 때)
        public int assaultEdits;           // 편성 창을 연 횟수
        public int assaultChanges;         // 그중 편성이 실제로 바뀐 횟수
        public float assaultEditSeconds;

        // ── 2. 조작 · 전조 · 그로기 ──
        public int attackPresses;
        public int attackMissed;           // 눌렀는데 정해진 시간 안에 평타가 안 나감
        public float attackDelaySum;       // 누름 → 평타 시작
        public int attackDelayCount;
        public int dashes;
        public int jumps;
        public int parries;
        public int enemyAttacks;           // 전조가 끝나고 실제로 나온 적 공격
        public int enemyAttacksHit;        // 그중 주인공이 맞은 것
        public float telegraphSum;
        public int shortTelegraphs;        // 전조가 기준보다 짧았던 공격
        public int hitsTaken;
        public float damageTaken;
        public int guardTargets;           // 강인도를 깎아 본 적
        public int guardBreaks;            // 그로기로 만든 횟수
        public int frames;
        public int slowFrames;

        // ── 3. 스크롤 · 상점 · 이벤트 ──
        public List<NamedCount> scrolls = new List<NamedCount>();
        public List<NamedCount> scrollsGained = new List<NamedCount>();
        public int relicSwapOpens;         // 유물 교체 창을 연 횟수
        public int relicSwaps;             // 그중 실제로 바꾼 횟수
        public float relicSwapSeconds;
        public int shopVisits;
        public float shopSeconds;
        public int shopGold;
        public List<NamedCount> shopItems = new List<NamedCount>();
        public List<NamedCount> eventChoices = new List<NamedCount>();

        // ── 4. 난이도 ──
        public int waves;

        public void Add(PlayStats o)
        {
            swings += o.swings;
            autoSkills += o.autoSkills;
            autoSkillDamage += o.autoSkillDamage;
            assaults += o.assaults;
            assaultDamage += o.assaultDamage;
            partyDamage += o.partyDamage;
            gaugeIdleSeconds += o.gaugeIdleSeconds;
            assaultEdits += o.assaultEdits;
            assaultChanges += o.assaultChanges;
            assaultEditSeconds += o.assaultEditSeconds;
            attackPresses += o.attackPresses;
            attackMissed += o.attackMissed;
            attackDelaySum += o.attackDelaySum;
            attackDelayCount += o.attackDelayCount;
            dashes += o.dashes;
            jumps += o.jumps;
            parries += o.parries;
            enemyAttacks += o.enemyAttacks;
            enemyAttacksHit += o.enemyAttacksHit;
            telegraphSum += o.telegraphSum;
            shortTelegraphs += o.shortTelegraphs;
            hitsTaken += o.hitsTaken;
            damageTaken += o.damageTaken;
            guardTargets += o.guardTargets;
            guardBreaks += o.guardBreaks;
            frames += o.frames;
            slowFrames += o.slowFrames;
            relicSwapOpens += o.relicSwapOpens;
            relicSwaps += o.relicSwaps;
            relicSwapSeconds += o.relicSwapSeconds;
            shopVisits += o.shopVisits;
            shopSeconds += o.shopSeconds;
            shopGold += o.shopGold;
            waves += o.waves;

            Merge(autoSkillNames, o.autoSkillNames);
            Merge(scrolls, o.scrolls);
            Merge(scrollsGained, o.scrollsGained);
            Merge(shopItems, o.shopItems);
            Merge(eventChoices, o.eventChoices);
        }

        private static void Merge(List<NamedCount> into, List<NamedCount> from)
        {
            foreach (NamedCount n in from) NamedCount.Add(into, n.name, n.count);
        }
    }

    /// <summary>지도 칸 하나에 한 번 들어간 기록. 지고 다시 하면 <see cref="attempt"/>가 오른 새 기록이 된다.</summary>
    [Serializable]
    public class PlayNode
    {
        public const string Playing = "진행 중";
        public const string Cleared = "클리어";
        public const string Defeated = "패배";
        public const string Left = "중단";

        public int floor;
        public string kind;
        public string scene;
        public int attempt = 1;
        public string result = Playing;

        /// <summary>결과가 날 때까지 걸린 시간(멈춘 시간 제외).</summary>
        public float seconds;

        public float heroHpAtEnd;
        public PlayStats stats = new PlayStats();

        public bool IsFight => kind == nameof(MapNodeKind.Battle) || kind == nameof(MapNodeKind.Elite)
                               || kind == nameof(MapNodeKind.Boss);
    }

    [Serializable]
    public class PlayRun
    {
        public const string Quit = "도중 그만둠";
        public const string Restarted = "처음부터 다시";

        public int seed;
        public int floorCount;
        public string startedAt;
        public string party;
        public string result = PlayNode.Playing;

        /// <summary>지도까지 포함한 시간(멈춘 시간 제외).</summary>
        public float seconds;

        public List<string> assaultSlots = new List<string>();
        public List<PlayNode> nodes = new List<PlayNode>();

        /// <summary>칸 밖(지도)에서 한 일 — 총공격 편성이 대부분이다.</summary>
        public PlayStats outside = new PlayStats();

        public int ReachedFloor
        {
            get
            {
                int max = 0;
                foreach (PlayNode n in nodes) max = Mathf.Max(max, n.floor);
                return max;
            }
        }
    }

    /// <summary>참가자 한 명. <see cref="code"/>를 설문지에 적게 해서 답과 기록을 짝짓는다.</summary>
    [Serializable]
    public class PlaySession
    {
        public string code;
        public string startedAt;
        public string version;
        public List<PlayRun> runs = new List<PlayRun>();

        public PlayStats Total()
        {
            var sum = new PlayStats();
            foreach (PlayRun r in runs)
            {
                sum.Add(r.outside);
                foreach (PlayNode n in r.nodes) sum.Add(n.stats);
            }
            return sum;
        }
    }

    /// <summary>
    /// 지금 기록 중인 참가자와 파일. 씬 지휘자들은 여기의 한 줄짜리 함수만 부른다.
    /// <b>기록기가 없으면(<see cref="Session"/>이 null — 에디트 모드 테스트) 전부 아무 일도 안 한다.</b>
    /// </summary>
    public static class PlayLog
    {
        /// <summary>헷갈리는 글자(0 · O · 1 · I)를 뺀다 — 사람이 보고 설문지에 옮겨 적는다.</summary>
        private const string CodeLetters = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        public const int CodeLength = 4;

        public static PlaySession Session { get; private set; }
        public static PlayRun Run { get; private set; }
        public static PlayNode Node { get; private set; }

        /// <summary>지금 세는 곳. 칸 안이면 그 칸, 지도면 런. 런이 없으면 null.</summary>
        public static PlayStats Stats => Node != null ? Node.stats : Run?.outside;

        /// <summary>상점 창이 떠 있는가.</summary>
        public static bool ShopOpen { get; private set; }

        public static string Folder => Path.Combine(Application.persistentDataPath, "PlayLogs");

        private static string path;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Stop()
        {
            Session = null;
            Run = null;
            Node = null;
            ShopOpen = false;
            path = null;
        }

        /// <summary>새 참가자. 런 도중에는 부르지 않는다 — 그 런의 앞부분이 빠진다.</summary>
        public static void StartSession(string filePath = null)
        {
            Stop();

            DateTime now = DateTime.Now;
            var code = new char[CodeLength];
            var random = new System.Random(Guid.NewGuid().GetHashCode());
            for (int i = 0; i < code.Length; i++) code[i] = CodeLetters[random.Next(CodeLetters.Length)];

            Session = new PlaySession
            {
                code = new string(code),
                startedAt = now.ToString("yyyy-MM-dd HH:mm:ss"),
                version = Application.version,
            };
            path = filePath ?? Path.Combine(Folder, $"playlog_{now:yyyyMMdd_HHmmss}_{Session.code}.json");
        }

        // ── 런 · 칸 ─────────────────────────────────────

        public static void BeginRun(int seed, int floorCount, string party)
        {
            if (Session == null) return;

            EndRun(PlayRun.Restarted);
            Run = new PlayRun
            {
                seed = seed,
                floorCount = floorCount,
                party = party,
                startedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            };
            Session.runs.Add(Run);
        }

        /// <summary>런이 끝났다. 마지막 칸의 결과가 보스 클리어 · 패배면 그것이 런의 결과이고, 아니면 <paramref name="otherwise"/>다.</summary>
        public static void EndRun(string otherwise = PlayRun.Quit)
        {
            if (Run == null) return;

            PlayNode last = Run.nodes.Count > 0 ? Run.nodes[Run.nodes.Count - 1] : null;
            LeaveNode(PlayNode.Left);

            if (last != null && last.result == PlayNode.Cleared && last.kind == nameof(MapNodeKind.Boss))
                Run.result = PlayNode.Cleared;
            else if (last != null && last.result == PlayNode.Defeated)
                Run.result = PlayNode.Defeated;
            else
                Run.result = otherwise;

            KeepAssaultSlots();
            Run = null;
            Save();
        }

        public static void EnterNode(MapNode node)
        {
            if (Run == null || node == null) return;

            LeaveNode(PlayNode.Left);

            int floor = node.Floor + 1;
            int before = Run.nodes.FindAll(n => n.floor == floor).Count;
            Node = new PlayNode
            {
                floor = floor,
                kind = node.Kind.ToString(),
                scene = node.Scene,
                attempt = before + 1,
            };
            Run.nodes.Add(Node);
            KeepAssaultSlots();
        }

        /// <summary>승패가 났다. 칸은 아직 안 떠났다 — 시계만 멈춘다.</summary>
        public static void NodeResult(string result)
        {
            if (Node == null || Node.result != PlayNode.Playing) return;
            Node.result = result;
            Save();
        }

        /// <summary>칸을 떠난다. 결과가 이미 났으면 그대로 둔다.</summary>
        public static void LeaveNode(string result)
        {
            if (Node == null) return;

            if (Node.result == PlayNode.Playing) Node.result = result;
            Node.heroHpAtEnd = RunProgression.Current.Party.HeroHpRatio;
            Node = null;
            ShopOpen = false;
            Save();
        }

        /// <summary>마지막으로 쓴 편성을 남긴다.</summary>
        private static void KeepAssaultSlots()
        {
            Run.assaultSlots.Clear();
            foreach (string s in RunProgression.Current.AssaultSlots) Run.assaultSlots.Add(s ?? "");
        }

        // ── 상점 · 이벤트 ────────────────────────────────

        public static void ShopOpened()
        {
            if (Stats == null) return;
            Stats.shopVisits++;
            ShopOpen = true;
        }

        public static void ShopClosed() => ShopOpen = false;

        public static void Bought(string item, int gold)
        {
            if (Stats == null) return;
            Stats.shopGold += gold;
            NamedCount.Add(Stats.shopItems, item);
        }

        public static void ScrollGained(string scroll)
        {
            if (Stats != null) NamedCount.Add(Stats.scrollsGained, scroll);
        }

        public static void RelicSwapOpened()
        {
            if (Stats != null) Stats.relicSwapOpens++;
        }

        public static void RelicSwapped()
        {
            if (Stats != null) Stats.relicSwaps++;
        }

        public static void EventPicked(string choice)
        {
            if (Stats != null) NamedCount.Add(Stats.eventChoices, choice);
        }

        // ── 파일 ────────────────────────────────────────

        /// <summary>런을 한 번도 안 했으면 안 쓴다 — 켰다 끈 것까지 파일로 남으면 모을 때 섞인다.</summary>
        public static void Save()
        {
            if (Session == null || Session.runs.Count == 0) return;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                SafeFile.WriteAllText(path, JsonUtility.ToJson(Session, true));
            }
            catch (Exception e)
            {
                // 기록 때문에 게임이 멈추면 안 된다.
                Debug.LogWarning($"[PlayLog] 기록을 못 썼다 — {path}\n{e.Message}");
            }
        }

        /// <summary>폴더의 기록 전부. 다른 PC에서 가져온 파일도 같은 폴더에 넣으면 같이 읽는다.</summary>
        public static List<PlaySession> LoadAll(string folder)
        {
            var list = new List<PlaySession>();
            if (!Directory.Exists(folder)) return list;

            string[] files = Directory.GetFiles(folder, "playlog_*.json");
            Array.Sort(files, StringComparer.Ordinal);

            foreach (string file in files)
            {
                try
                {
                    PlaySession s = JsonUtility.FromJson<PlaySession>(File.ReadAllText(file));
                    if (s != null) list.Add(s);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[PlayLog] 못 읽는 기록은 건너뛴다 — {file}\n{e.Message}");
                }
            }

            return list;
        }
    }
}
