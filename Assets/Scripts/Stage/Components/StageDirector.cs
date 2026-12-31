using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 스테이지 한 판의 <b>조우 진행</b>. 씬의 <see cref="StageWaveBoard"/>가 든 목록을 읽어
    /// 때가 되면 적을 소환하고, 다 잡히면 다음 조우를 연다.
    ///
    /// <b>웨이브 방과 아레나가 같은 목록으로 돈다.</b> 갈리는 것은 조우 하나의 속성뿐이다 —
    /// 자리(<see cref="EncounterSite"/>)가 있으면 벽에서 나오고 카메라가 잠기며 문이 닫힌다.
    /// 숨 돌리는 틈도 조우마다 따로 들고 있다.
    ///
    /// <b>승패는 여기서 판정하지 않는다.</b> 그건 <see cref="Prototype.BattleSceneController"/>
    /// 몫이고, 그쪽은 <see cref="ThreatsRemaining"/>를 물어본다 — 남은 웨이브가 있는데
    /// 적이 0명인 순간(웨이브 사이 빈 구간)에 승리로 판정하면 첫 웨이브만 잡고 스테이지가 끝난다.
    ///
    /// <b>방이 여럿이면</b>(아레나 → 통로 → 아레나) 중간 방을 깨도 이기지 않는다 — 나가는 문만 열리고
    /// 다음 방으로 걸어간다. 이기는 것은 마지막 방의 마지막 조우뿐이고, 보상 · 출구가 그 방에 서도록
    /// 그 방의 바닥을 알려 준다(<see cref="TryGetFinalArea"/>). 방 구분은 <see cref="EncounterRoomRules"/>가 목록에서 읽는다.
    ///
    /// 디렉터가 없는 씬(SampleScene · Stage_Mini · 훈련장)은 지금까지처럼 씬에 놓인 적으로
    /// 그대로 돈다 — 이 컴포넌트는 있으면 웨이브가 생기고, 없으면 아무것도 바꾸지 않는다.
    /// </summary>
    public class StageDirector : StageProgressSource
    {
        /// <summary>웨이브 하나를 소탕했다. 전술층(CastDirector)이 남은 시전을 회수한다.</summary>
        public static event Action AnyWaveCleared;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticEvents() => AnyWaveCleared = null;

        [Tooltip("1~5. 로그와 주제 문구에만 쓴다. 어떤 웨이브가 도는지는 씬의 보드가 정한다.")]
        [SerializeField] private int stageNumber = 1;

        [Tooltip("이 방의 웨이브 목록과 스폰 지점 표. 비우면 씬에서 찾는다.")]
        [SerializeField] private StageWaveBoard board;

        [Tooltip("적을 실제로 내놓는 창구. 비우면 같은 오브젝트에서 찾는다.")]
        [SerializeField] private EnemySpawnService spawner;

        /// <summary>아직 나오지 않은 한 기. 웨이브가 열릴 때 통째로 예약된다.</summary>
        private struct Pending
        {
            public EnemyRole role;
            public bool elite;
            public SpawnMotion motion;
            public SpawnPlacement placement;
            public float dueAt;      // 웨이브 경과 시간 기준. 잠긴 동안은 문이 열린 순간 기준의 상대값

            /// <summary>이미 띄웠는가. 매 프레임 다시 띄우면 표식이 쌓인다.</summary>
            public bool telegraphed;

            /// <summary>남은 적이 <see cref="aliveAtMost"/> 이하가 되길 기다리는 중. 잠긴 동안은 예고도 몸도 안 나온다.</summary>
            public bool gated;
            public int aliveAtMost;

            public static Pending Of(in WaveSpawnEntry entry, bool elite, SpawnMotion motion, in SpawnPlacement place)
                => new Pending
                {
                    role = entry.role,
                    elite = elite,
                    motion = motion,
                    placement = place,
                    dueAt = place.appearAt,
                    gated = entry.IsGated,
                    aliveAtMost = entry.aliveAtMost,
                };
        }

        private readonly List<Pending> pending = new List<Pending>();

        /// <summary>이 웨이브가 낳은 적. 전멸 판정은 씬 전체가 아니라 이 목록으로 한다.</summary>
        private readonly List<Enemy> spawned = new List<Enemy>();

        private int waveIndex = -1;

        /// <summary>열리기를 기다리는 조우. <see cref="waveIndex"/>는 아직 앞 조우를 가리킨다.</summary>
        private int waitingIndex;

        /// <summary>진입선을 넘기를 기다리는 중인가.</summary>
        private bool waitingForLine;

        /// <summary>
        /// 지금 조우가 <b>실제로 돌고 있는가.</b> 조우 사이에는 거짓이다.
        ///
        /// 없으면 안 된다 — 끝난 조우도 <see cref="waveIndex"/>가 가리키고 있어서,
        /// 그것만 보면 카메라가 <b>깬 방에 잠긴 채 안 풀린다.</b> 그러면 플레이어가
        /// 다음 자리로 걸어갈 수가 없고, 증상은 "문은 열렸는데 못 나간다"가 된다.
        /// </summary>
        private bool running;

        private float waveClock;
        private float gapLeft;
        private int reinforcedSoFar;
        private float reinforceClock;

        /// <summary>
        /// 이번 웨이브에서 소환에 실패한 횟수(데이터 · 프리팹 미배선).
        ///
        /// 세어 두지 않으면 전멸 판정이 <c>spawned.Count > 0</c>에 걸려 <b>영원히 안 끝난다</b> —
        /// 화면에는 적이 하나도 없는데 스테이지가 클리어되지 않는, 원인이 전혀 안 보이는 상태가 된다.
        /// </summary>
        private int spawnFailures;
        private bool finished;
        private bool started;

        // ── 바깥에서 보는 상태 ───────────────────────────

        /// <summary>사람에게 보여줄 웨이브 번호. 시작 전이면 0.</summary>
        public int CurrentWaveNumber => waveIndex + 1;

        public int WaveCount => encounters != null ? encounters.Length : 0;

        /// <summary>지금 조우. 시작 전이거나 다 끝났으면 빈 칸이다.</summary>
        private StageEncounter Current
            => waveIndex >= 0 && waveIndex < WaveCount ? encounters[waveIndex] : default;

        /// <summary>지금 웨이브. 시작 전이거나 다 끝났으면 null.</summary>
        public WaveAsset CurrentWave => Current.content;

        /// <summary>
        /// 아직 나올 적이 남았는가. <b>승리 판정이 이 값을 본다</b> —
        /// 웨이브 사이의 빈 구간과 등장 대기 중인 적이 전부 여기 걸린다.
        /// </summary>
        public override bool ThreatsRemaining => !finished;

        public override bool HasSpawnedAny => spawnedAny;

        public override bool AwaitingEntry => started && !finished && waitingForLine;

        /// <summary>마지막 조우의 자리(아레나), 자리가 없으면 씬의 방. <see cref="Awake"/> 뒤에 읽는다.</summary>
        public override bool TryGetFinalArea(out RoomRect area)
            => EncounterRoomRules.TryFinalArea(encounters, stageRoom != null ? stageRoom.Room : (RoomRect?)null, out area);

        /// <summary>
        /// 지금 돌고 있는 조우의 자리. 카메라 락이 이 값을 읽는다.
        /// 자리 없는 조우(웨이브 방)와 조우 사이에는 <c>null</c>이다 — 그때는 카메라가 풀린다.
        /// </summary>
        public EncounterSite ActiveSite => running ? Current.site : null;

        private bool spawnedAny;

        /// <summary>
        /// 이번 판이 돌 <b>조우 목록</b>. 씬 보드가 주는 웨이브를 자리 없는 조우로 편 것이다.
        /// 아레나가 합류하면 자리 있는 조우가 여기 섞인다(6단계).
        ///
        /// 애셋은 디스크의 것을 그대로 참조하므로 여기서 값을 고치면 안 된다.
        /// </summary>
        private StageEncounter[] encounters = new StageEncounter[0];

        // ── 수명 ────────────────────────────────────────

        /// <summary>
        /// 지도 칸이 거는 보정(정예 칸이면 몇 기마다 강화). <see cref="Awake"/>에서 한 번 읽고 판 내내 안 바뀐다.
        ///
        /// <b>애셋은 안 건드린다.</b> 소환 예약을 만들 때 강화 여부 한 칸만
        /// <see cref="EncounterModifierRules.IsElite"/>로 정한다(계획서 1.1). 그 판단을 부르는 곳이
        /// 벽 · 방 · 증원 <b>세 군데</b>다 — 하나라도 빠지면 그 경로만 저작 그대로 돈다.
        /// </summary>
        private EncounterModifier modifier = EncounterModifier.None;

        /// <summary>
        /// 이 씬의 방. 크기 비율이 이미 적용돼 있다 — <see cref="StageRoom"/>은 실행 순서 -300이라 이 Awake보다 먼저 돈다.
        /// 아레나만 도는 씬에는 없어도 된다.
        /// </summary>
        private StageRoom stageRoom;

        /// <summary>
        /// 자리 없는 조우가 적을 세우는 방. 방 배치를 계산하는 <b>두 군데</b>(첫 등장 · 증원)가 여기 하나를 읽는다.
        /// 방 규칙이 필요한 씬인데 <see cref="stageRoom"/>이 없으면 <see cref="Awake"/>가 조우를 비워 두므로 여기까지 오지 않는다.
        /// </summary>
        private RoomRect Room => stageRoom.Room;

        /// <summary>증원이 방을 못 찾았다고 이미 알렸는가. 매 간격마다 같은 에러가 쌓이지 않게.</summary>
        private bool reportedNoRoomForReinforcements;

        private void Awake()
        {
            if (spawner == null) spawner = GetComponent<EnemySpawnService>();
            if (board == null) board = StageWaveBoard.Find();
            stageRoom = StageRoom.Find();

            // 씬 단독 실행(스테이지 문맥 없음)은 저작 그대로다. 다른 표로 도는 폴백이 아니라 "보정 없음"이다.
            IStageContext ctx = StageContext.Current;
            modifier = ctx != null ? ctx.NodeModifier : EncounterModifier.None;

            encounters = FromBoard();

            // 방을 모르고 방 배치를 돌리면 기준 방으로 조용히 돌게 된다 — 방 크기 보정이 그 씬만 빠진 채로.
            // 보드가 없을 때와 같이 조우를 하나도 안 돌린다. 원인은 보드 검사(NoStageRoom)가 이미 경고로 적었다.
            if (stageRoom == null && board != null && board.NeedsRoom)
            {
                Debug.LogError($"[StageDirector] {name}: 방에서 도는 조우가 있는데 씬에 StageRoom 이 없다. " +
                               "조우를 하나도 못 돌린다.", this);
                encounters = new StageEncounter[0];
            }

            // 지도 칸은 방 크기를 바꾸라는데 이 씬엔 바꿀 방이 없다(아레나 스테이지 등). 레시피 저작 실수다 —
            // 8단계 배선 테스트가 막는 경로라 정상적으로는 안 온다. 저작 크기로 돌되 조용히 넘기지 않는다.
            if (modifier.HasRoom && stageRoom == null)
                Debug.LogError($"[StageDirector] {name}: 지도 칸이 방 {modifier.RoomPercent}%를 요청했는데 씬에 StageRoom 이 없다 — " +
                               "저작 크기로 돈다. 레시피에서 이 씬이 든 층의 방 범위를 0으로 둘 것.", this);
        }

        /// <summary>
        /// 씬의 보드에서 목록을 받는다.
        ///
        /// <b>못 받으면 빈 목록이다. 번호로 몰래 폴백하지 않는다.</b>
        /// 3 · 4스테이지가 1번 표로 돌던 버그(<c>c325639f</c>)가 정확히 그 조용한 폴백에서 나왔다.
        /// 웨이브가 하나도 없는 스테이지는 <see cref="Start"/>가 경고를 내고 즉시 끝낸다.
        /// </summary>
        private StageEncounter[] FromBoard()
        {
            if (board == null)
            {
                Debug.LogError($"[StageDirector] {name}: 씬에 StageWaveBoard 가 없다. " +
                               "조우를 하나도 못 돌린다.", this);
                return new StageEncounter[0];
            }

            board.ReportIssues();

            var list = new List<StageEncounter>();

            for (int i = 0; i < board.WaveCount; i++)
            {
                StageEncounter e = board.EncounterAt(i);

                // 빈 칸은 건너뛰되 조용히는 아니다. 보드의 검증이 이미 경고를 냈다.
                if (e.content != null) list.Add(e);
            }

            // 층이 웨이브 수를 줄였으면 뒤를 자른다. 여기서 잘라야 승리 판정 · 마지막 방 · 웨이브 수 표시가 다 같은 목록을 본다.
            int count = EncounterModifierRules.WaveCount(list.Count, in modifier);
            list.RemoveRange(count, list.Count - count);

            return list.ToArray();
        }

        private void Start()
        {
            if (WaveCount == 0)
            {
                BattleLog.Warn(LogCategory.State, $"{name}: 웨이브가 하나도 없다. 이 스테이지는 즉시 끝난다.", this);
                finished = true;
                return;
            }

            Debug.Log($"[StageDirector] 스테이지 {stageNumber} — {StageWaveCatalog.ThemeOf(stageNumber)} " +
                      $"(웨이브 {WaveCount}개, {modifier})");

            started = true;
            OpenOrWait(0);
        }

        private void OnDestroy()
        {
            // 씬 경계를 넘어 살아남는 전역이다. BattleRegistry 와 같은 이유로 여기서 비운다.
            EnemyAttackTokens.ResetAll();
            EngagementSlots.ClearAll();
        }

        private void Update()
        {
            if (!started || finished) return;

            // 전면 UI(일시정지 · 덱 편집)가 떠 있는 동안은 웨이브 간격을 세지 않는다.
            // 안 세우면 카드를 고르는 사이에 다음 웨이브가 등 뒤에서 쏟아진다.
            if (GameplayModal.IsOpen) return;

            float dt = TimeControl.DeltaTime;
            if (dt <= 0f) return;

            if (waitingForLine)
            {
                // 진입선을 넘었는가. 넘기 전에는 이 조우가 아예 안 도므로 적도 안 나온다.
                StageEncounter next = encounters[waitingIndex];
                if (next.site != null && PlayerX() >= next.site.TriggerLine) BeginWave(waitingIndex);
                return;
            }

            if (gapLeft > 0f)
            {
                gapLeft -= dt;
                if (gapLeft <= 0f) BeginWave(waitingIndex);
                return;
            }

            waveClock += dt;

            OpenGates();

            // 예고가 먼저다. 같은 프레임에 표식과 몸이 같이 뜨면 예고가 아니다.
            ReleaseTelegraphs();
            ReleasePending();
            TickReinforcements(dt);

            if (WaveCleared()) CompleteWave();
        }

        // ── 웨이브 ──────────────────────────────────────

        private void BeginWave(int index)
        {
            if (index >= WaveCount)
            {
                finished = true;
                Debug.Log("[StageDirector] 모든 웨이브 소탕 완료");
                return;
            }

            waveIndex = index;
            waitingIndex = index;
            waitingForLine = false;
            running = true;
            waveClock = 0f;
            reinforcedSoFar = 0;
            reinforceClock = 0f;

            spawned.Clear();
            pending.Clear();
            spawnFailures = 0;

            StageEncounter encounter = encounters[index];
            WaveAsset wave = encounter.content;

            // 갇혔다는 걸 보여 준다. 조용히 벽만 세우면 조작이 씹힌 것으로 읽힌다.
            encounter.site?.CloseGates();

            // 웨이브마다 허용치가 다르다. 지난 웨이브의 임대가 남아 있으면 정원이 어긋나므로 비운다.
            EnemyAttackTokens.ClearAll();
            EngagementSlots.ClearAll();
            EnemyAttackTokens.SetCapacity(wave.AttackTokens, wave.SpecialTokens);

            QueueSpawns(in encounter);

            Debug.Log($"[StageDirector] 웨이브 {CurrentWaveNumber}/{WaveCount} — {wave.label} " +
                      $"(적 {pending.Count}기, 동시 공격 {wave.AttackTokens}기 · 그중 특수 {wave.SpecialTokens}기)");

            // 대기 0초짜리는 이번 프레임에 바로 나와야 한다. 안 그러면 웨이브 시작이 한 프레임 빈다.
            OpenGates();
            ReleaseTelegraphs();
            ReleasePending();
        }

        /// <summary>
        /// "남은 적 N 이하" 줄의 문을 연다. 열린 줄은 지금 시각부터 자기 <c>appearAt</c>을 센다.
        ///
        /// 남은 적 = 살아 있는 몸(진입 중 포함) + 이미 열려 아직 안 나온 예약. 예약을 안 세면
        /// 웨이브 첫 프레임(아직 아무도 안 나옴)에 남은 적이 0이라 문이 전부 열려 버린다.
        ///
        /// 전멸하면 남은 적이 0이라 어떤 문턱이든 열린다 — 잠긴 줄 때문에 웨이브가 안 끝나는 일은 없다.
        /// </summary>
        private void OpenGates()
        {
            var census = new EncounterCensus();
            SpawnCensus.CountBodies(spawned, ref census);

            int remaining = census.entering + census.fighting;
            for (int i = 0; i < pending.Count; i++)
                if (!pending[i].gated) remaining++;

            // ponytail: 한 프레임 스냅숏으로 판정한다. 문턱이 다른 두 묶음(≤1, ≤0)이 동시 처치로 같은 프레임에
            // 둘 다 열릴 수 있다. 기획서 표엔 한 웨이브에 문턱 묶음이 하나뿐이라 그대로 둔다.
            for (int i = 0; i < pending.Count; i++)
            {
                Pending p = pending[i];
                if (!p.gated || remaining > p.aliveAtMost) continue;

                p.gated = false;
                p.dueAt += waveClock;
                p.placement.telegraphAt += waveClock;
                pending[i] = p;
            }
        }

        /// <summary>
        /// 웨이브의 스폰 줄을 전부 예약으로 바꾼다. 한 줄이 한 기다.
        ///
        /// 자리는 두 갈래다. 씬 지점을 부르는 줄은 보드에 물어보고, 나머지는 역할별 규칙에 맡긴다.
        /// 순번(<see cref="WaveLayout.AutoLaneIndices"/>)은 <b>웨이브 전체를 한 번에 보고</b> 매긴다 —
        /// 줄마다 따로 세면 전사 다섯이 같은 깊이 줄에 겹쳐 선다.
        /// </summary>
        private void QueueSpawns(in StageEncounter encounter)
        {
            WaveSpawnEntry[] spawns = encounter.content.spawns;
            if (spawns == null || spawns.Length == 0) return;

            // 자리가 있으면 벽에서 나온다. 좌표가 구간 상대라 방 규칙을 쓰면 엉뚱한 데 선다.
            if (encounter.HasSite)
            {
                QueueFromWalls(in encounter, spawns);
                return;
            }

            QueueInRoom(encounter.content, spawns);
        }

        /// <summary>자리에 묶인 조우. 벽면 분산은 줄이 직접 들고 있다.</summary>
        private void QueueFromWalls(in StageEncounter encounter, WaveSpawnEntry[] spawns)
        {
            EncounterSite site = encounter.site;

            for (int i = 0; i < spawns.Length; i++)
            {
                if (spawns[i].motion != SpawnMotion.FromWall)
                    BattleLog.Warn(LogCategory.State,
                        $"{name}: '{encounter.content.label}'의 {i}번 줄이 {spawns[i].motion} 인데 " +
                        "자리에 묶인 조우다 — 벽에서 나오게 한다.", this);

                SpawnPlacement place = ArenaSpawnPlanner.PlanFromWall(in spawns[i], site.MinX, site.MaxX);

                pending.Add(Pending.Of(in spawns[i],
                                       EncounterModifierRules.IsElite(spawns[i].elite, spawns[i].role, i, in modifier),
                                       SpawnMotion.FromWall, in place));
            }
        }

        /// <summary>
        /// 방 하나가 통째로 자리인 조우. 씬 지점을 부르는 줄은 보드에 물어보고,
        /// 나머지는 역할별 규칙에 맡긴다.
        ///
        /// 순번(<see cref="WaveLayout.AutoLaneIndices"/>)은 <b>조우 전체를 한 번에 보고</b> 매긴다 —
        /// 줄마다 따로 세면 전사 다섯이 같은 깊이 줄에 겹쳐 선다.
        /// </summary>
        private void QueueInRoom(WaveAsset wave, WaveSpawnEntry[] spawns)
        {
            var points = new Vector3[spawns.Length];
            var atPoint = new bool[spawns.Length];

            // 순번을 매기기 <b>전에</b> 지점부터 다 풀어 둔다. 못 찾아 자동으로 떨어진 줄도
            // 순번을 받아야 하는데, 애셋만 보고는 그 줄이 떨어질지 알 수가 없다.
            for (int i = 0; i < spawns.Length; i++)
                atPoint[i] = ResolvePoint(in spawns[i], wave, out points[i]);

            int[] lanes = WaveLayout.AutoLaneIndices(spawns, atPoint);
            float playerZ = PlayerDepth();
            RoomRect room = Room;

            for (int i = 0; i < spawns.Length; i++)
            {
                WaveSpawnEntry entry = spawns[i];

                SpawnPlacement place = atPoint[i]
                    ? WaveSpawnPlanner.PlanAt(in entry, points[i], in room)
                    : WaveSpawnPlanner.PlanAuto(in entry, lanes[i], playerZ, in room);

                pending.Add(Pending.Of(in entry,
                                       EncounterModifierRules.IsElite(entry.elite, entry.role, i, in modifier),
                                       entry.motion, in place));
            }
        }

        /// <summary>
        /// 이 줄이 씬 지점에서 나오는가. 자동 배치 줄이면 그냥 거짓이다.
        ///
        /// 지점을 부르는데 못 찾으면 <b>자동 배치로 떨어뜨리고 경고한다.</b> 소환을 건너뛰면
        /// 그 웨이브는 영영 전멸하지 않고, 원점에 세우면 방 한가운데서 튀어나온다.
        /// 둘 다 화면에 단서가 없다 — 제자리는 아니어도 나오기는 하는 쪽이 낫다.
        /// </summary>
        private bool ResolvePoint(in WaveSpawnEntry entry, WaveAsset wave, out Vector3 ground)
        {
            ground = Vector3.zero;
            if (entry.origin != SpawnOrigin.Point) return false;

            if (!entry.UsesPoint)
            {
                BattleLog.Warn(LogCategory.State,
                    $"{name}: '{wave.label}'에 지점 이름이 빈 줄이 있다 — 자동 배치로 내보낸다.", this);
                return false;
            }

            if (board != null && board.TryResolve(entry.pointId, out ground)) return true;

            BattleLog.Warn(LogCategory.State,
                $"{name}: '{wave.label}'이(가) 부르는 스폰 지점 '{entry.pointId}'을(를) 못 찾았다 — " +
                "자동 배치로 내보낸다.", this);

            return false;
        }

        /// <summary>
        /// 때가 된 예고 표식을 띄운다. <b>몸보다 먼저 도는 단계라 따로 있다.</b>
        ///
        /// 발밑에서 솟는 적은 표식이 없으면 반응할 <i>정보</i>가 아예 없다.
        /// 그래서 예고는 저작 항목이 아니라 <b>배치가 정해서 들고 온다</b>
        /// (<see cref="WaveSpawnPlanner.TelegraphAtFor"/>) — 저작으로 켜고 끄게 두면
        /// 언젠가 꺼진 채로 나가는 웨이브가 생기고, 디렉터가 따로 계산하면
        /// 방과 아레나가 서로 다른 예고 규칙을 갖게 된다.
        /// </summary>
        private void ReleaseTelegraphs()
        {
            for (int i = 0; i < pending.Count; i++)
            {
                Pending p = pending[i];
                if (p.gated || p.telegraphed || !p.placement.HasTelegraph) continue;
                if (p.placement.telegraphAt > waveClock) continue;

                SpawnTelegraph.Show(p.placement.telegraphPoint,
                                    Mathf.Max(0.1f, p.dueAt - waveClock),
                                    MarkSize(p.placement.wall));

                p.telegraphed = true;
                pending[i] = p;   // 구조체라 다시 넣어야 표시가 남는다
            }
        }

        /// <summary>
        /// 예고 표식의 크기. 좌우 벽은 깊이 방향으로 길고, 앞뒤 벽은 가로로 길다 —
        /// 어느 벽인지가 모양만 봐도 읽혀야 한다. 벽이 아니면 발밑에 깔리는 납작한 자국이다.
        /// </summary>
        private static Vector2 MarkSize(SpawnWall wall)
        {
            if (wall == SpawnWall.None) return BurrowRules.TelegraphSize;

            return ArenaSpawnPlanner.IsHorizontal(wall) ? new Vector2(0.7f, 2.0f)
                                                        : new Vector2(2.2f, 0.7f);
        }

        /// <summary>때가 된 예약을 실제 적으로 바꾼다.</summary>
        private void ReleasePending()
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (pending[i].gated || pending[i].dueAt > waveClock) continue;

                Pending p = pending[i];
                pending.RemoveAt(i);

                Spawn(p.role, p.elite, p.motion, in p.placement);
            }
        }

        /// <summary>
        /// 지속 리젠. 최종 웨이브에서 "다 잡고 한숨 돌리는" 구간을 없앤다.
        /// <b>상한(<c>reinforceCap</c>)이 없으면 이길 수 없는 방이 된다</b> — 그래서 상한이 먼저다.
        /// </summary>
        private void TickReinforcements(float dt)
        {
            WaveAsset wave = CurrentWave;
            if (wave == null || !wave.HasReinforcements) return;
            if (reinforcedSoFar >= wave.reinforceCap) return;

            // 예약이 다 풀리기 전에는 세지 않는다. 첫 등장과 증원이 겹쳐 쏟아진다.
            if (pending.Count > 0) return;

            if (Current.HasSite)
            {
                TickWallReinforcement(wave, dt);
                return;
            }

            // 자리 없는 조우의 증원은 방 규칙으로 선다. 방 없는 씬이면 —
            // 증원을 다 쓴 것으로 접어 조우가 끝날 수 있게 하고, 한 번 크게 알린다.
            if (stageRoom == null)
            {
                if (!reportedNoRoomForReinforcements)
                    Debug.LogError($"[StageDirector] {name}: '{wave.label}'에 증원이 있는데 씬에 StageRoom 이 없다. " +
                                   "증원을 건너뛴다.", this);

                reportedNoRoomForReinforcements = true;
                reinforcedSoFar = wave.reinforceCap;
                return;
            }

            reinforceClock += dt;
            if (reinforceClock < wave.reinforceInterval) return;

            reinforceClock = 0f;
            reinforcedSoFar++;

            // 증원은 첫 등장과 순번을 나눠 쓰지 않는다. 예약이 전부 풀린 뒤에만 도는 구간이라
            // 겹칠 상대가 없고, 증원끼리는 자기 번호로 좌우 · 깊이가 갈린다.
            WaveSpawnEntry entry = WaveSpawnEntry.Auto(wave.reinforceRole, SpawnSide.Both);
            RoomRect room = Room;
            SpawnPlacement place = WaveSpawnPlanner.PlanAuto(in entry, reinforcedSoFar, PlayerDepth(), in room);

            // 증원은 증원 번호로 센다(1부터) — 정예 칸이면 3번째 · 6번째 … 증원이 강화다.
            // 첫 등장 줄 번호와 섞지 않는다. 증원은 예약이 다 풀린 뒤에만 돌아 겹칠 상대가 없다.
            bool elite = EncounterModifierRules.IsElite(false, wave.reinforceRole, reinforcedSoFar, in modifier);

            Debug.Log($"[StageDirector] 증원 {reinforcedSoFar}/{wave.reinforceCap}{(elite ? " (강화)" : "")}");
            Spawn(wave.reinforceRole, elite, SpawnMotion.FlyIn, in place);
        }

        /// <summary>
        /// 자리에 묶인 조우의 증원. 바로 세우지 않고 <b>예약에 넣는다</b> — 벽 예고 표식이 첫 등장과 같은 길로 뜬다.
        /// 예약이 남은 동안은 시계가 멈추므로, 예고 시간만큼 먼저 넣어야 몸이 저작한 간격에 맞춰 나온다.
        /// </summary>
        private void TickWallReinforcement(WaveAsset wave, float dt)
        {
            reinforceClock += dt;
            if (reinforceClock < wave.reinforceInterval - ArenaSpawnPlanner.TelegraphLead) return;

            reinforceClock = 0f;
            reinforcedSoFar++;

            EncounterSite site = Current.site;
            WaveSpawnEntry entry = ArenaSpawnPlanner.Reinforcement(wave.reinforceRole, reinforcedSoFar, waveClock);
            SpawnPlacement place = ArenaSpawnPlanner.PlanFromWall(in entry, site.MinX, site.MaxX);
            bool elite = EncounterModifierRules.IsElite(false, wave.reinforceRole, reinforcedSoFar, in modifier);

            Debug.Log($"[StageDirector] 증원 {reinforcedSoFar}/{wave.reinforceCap}{(elite ? " (강화)" : "")}");
            pending.Add(Pending.Of(in entry, elite, SpawnMotion.FromWall, in place));
        }

        /// <summary>
        /// 이 웨이브가 끝났는가. <b>판단은 <see cref="EncounterClearRules"/>가 한다</b> —
        /// 여기는 세기만 한다. 조건이 늘어날 자리가 그쪽 한 군데뿐이어야 테스트가 따라온다.
        /// </summary>
        private bool WaveCleared()
        {
            WaveAsset wave = CurrentWave;

            return EncounterClearRules.IsCleared(Census(wave),
                                                 wave != null ? wave.advance : WaveAdvance.AllCleared);
        }

        /// <summary>지금 이 웨이브의 인구조사. 몸을 세는 절반은 <see cref="SpawnCensus"/>가 한다.</summary>
        private EncounterCensus Census(WaveAsset wave)
        {
            var census = new EncounterCensus
            {
                pending = pending.Count,
                spawnFailures = spawnFailures,
                reinforcementsLeft = wave != null && wave.HasReinforcements
                    ? wave.reinforceCap - reinforcedSoFar
                    : 0,
            };

            SpawnCensus.CountBodies(spawned, ref census);

            return census;
        }

        private void CompleteWave()
        {
            AnyWaveCleared?.Invoke();
            Debug.Log($"[StageDirector] 웨이브 {CurrentWaveNumber} 소탕");

            // 나가는 문은 <b>방이 끝났을 때만</b> 연다. 같은 방에 라운드가 남았는데 열면 다음 라운드 전의 틈에
            // 걸어 나가, 문이 다시 닫힐 때 방 밖에 갇힌다. 입구는 열지 않는다 — 되돌아갈 수 있으면 자리를 나눈 의미가 없다.
            bool roomCleared = EncounterRoomRules.EndsRoom(encounters, waveIndex);
            if (roomCleared) Current.site?.OpenExit();

            // 카메라를 먼저 푼다. 안 풀면 문이 열려도 다음 자리로 못 걸어간다.
            running = false;

            if (waveIndex + 1 >= WaveCount)
            {
                // 마지막 방의 마지막 조우다. 승리 판정(BattleSceneController)이 이 값과 남은 적 수를 함께 보고
                // 그때 처음 보상을 떨어뜨린다 — 중간 방을 깼다고 이기면 다음 방이 남았는데 보상이 나온다.
                finished = true;
                Debug.Log("[StageDirector] 마지막 방 소탕 — 스테이지 끝");
                return;
            }

            // 중간 방이다. 보상은 없고 나가는 문만 열렸다 — 다음 방은 걸어 들어가면 열린다(진입선).
            if (roomCleared)
                Debug.Log($"[StageDirector] 방 {EncounterRoomRules.RoomIndexOf(encounters, waveIndex) + 1}/" +
                          $"{EncounterRoomRules.RoomCount(encounters)} 소탕 — 다음 방으로");

            // 간격은 <b>끝난 조우</b>가 들고 있다. 지금은 전부 같은 값이지만,
            // 아레나가 합류하면 정비 시간이 자리마다 달라진다.
            float gap = Mathf.Max(0.01f, Current.GapSeconds);

            OpenOrWait(waveIndex + 1, gap);
        }

        /// <summary>
        /// 다음 조우를 <b>열거나, 열릴 때까지 기다린다.</b>
        ///
        /// 무엇이 조우를 여는지는 조우가 들고 있다(<see cref="StageEncounter.Trigger"/>).
        /// 지금 웨이브 방은 첫 조우가 즉시, 나머지가 앞 조우 뒤라 예전과 똑같이 돈다.
        /// 진입선 갈래는 아레나가 합류하는 6단계에서 채운다.
        /// </summary>
        private void OpenOrWait(int index, float gap = 0f)
        {
            if (index >= WaveCount)
            {
                finished = true;
                running = false;
                Debug.Log("[StageDirector] 모든 웨이브 소탕 완료");
                return;
            }

            waitingIndex = index;

            EncounterTrigger trigger = encounters[index].Trigger;

            // 앞 조우와 같은 방(같은 자리)이면 진입선을 기다리지 않고 시간만 센다 — 이미 그 방 안에 서 있다.
            if (trigger == EncounterTrigger.CrossLine && index > 0
                && EncounterRoomRules.SameRoom(encounters[index], encounters[index - 1]))
                trigger = EncounterTrigger.AfterPrevious;

            switch (trigger)
            {
                case EncounterTrigger.Immediate:
                    BeginWave(index);
                    return;

                case EncounterTrigger.CrossLine:
                    // 플레이어가 자리의 진입선을 넘을 때까지 기다린다.
                    // 자리 없는 조우의 진입선 조건은 Trigger 가 이미 접어서 여기 안 온다.
                    gapLeft = 0f;
                    waitingForLine = true;
                    return;

                default:
                    waitingForLine = false;
                    gapLeft = Mathf.Max(0.01f, gap);
                    return;
            }
        }

        // ── 소환 ────────────────────────────────────────

        private void Spawn(EnemyRole role, bool elite, SpawnMotion motion, in SpawnPlacement place)
        {
            if (spawner == null)
            {
                spawnFailures++;
                BattleLog.Warn(LogCategory.State, $"{name}: EnemySpawnService가 없다. 소환을 건너뛴다.", this);
                return;
            }

            Enemy enemy = spawner.Spawn(role, elite, motion, in place);

            if (enemy == null) { spawnFailures++; return; }

            spawned.Add(enemy);
            spawnedAny = true;
        }

        /// <summary>
        /// 조작 중인 몸의 X. 진입선 판정이 읽는다.
        /// 깊이와 같은 자리에서 같은 몸을 집어야 한다 — 두 값이 다른 몸에서 오면
        /// "카메라는 잠겼는데 적이 엉뚱한 줄에 선다"가 된다.
        /// </summary>
        private float PlayerX()
        {
            Entity body = BattleRegistry.Controlled;
            return body != null ? body.Physics.GroundPosition.x : 0f;
        }

        /// <summary>
        /// 지금 조작 중인 몸의 깊이. 돌진전사와 마법사가 이 값을 기준으로 줄을 고른다.
        /// 아무도 없으면 0이다.
        ///
        /// <see cref="BattleRegistry.Controlled"/> — 조종사가 물고 있는 몸이다.
        ///
        /// 등록 목록의 첫 활성 아군을 집으면 안 된다. 어시스트 동료가 오가는 동안 <b>여러 몸이 동시에 활성</b>이라
        /// 화면 밖으로 나가는 동료의 깊이를 집을 수 있다. 그러면 그때 뜬
        /// 웨이브의 돌진전사가 엉뚱한 줄에 정렬되고, 증상은 "가끔 돌진이 안 맞는다"로만 보인다.
        /// </summary>
        private float PlayerDepth()
        {
            Entity body = BattleRegistry.Controlled;
            return body != null ? body.Physics.GroundPosition.z : 0f;
        }
    }
}
