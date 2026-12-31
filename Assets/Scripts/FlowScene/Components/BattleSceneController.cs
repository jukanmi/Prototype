using UnityEngine;
using UnityEngine.SceneManagement;

namespace Prototype
{
    /// <summary>
    /// 배틀 씬의 지휘자. ESC 이탈, 씬 초기화, 그리고 <b>승패 판정</b>을 맡는다.
    /// 씬 자체가 통째로 언로드되므로 오브젝트 리셋 코드는 필요 없다.
    ///
    /// 판정은 여기서 하고 <b>전환은 <see cref="GameManager"/>가 한다.</b> 승패는 전투 상황을
    /// 봐야 알 수 있어서 씬 안에 있어야 하고, "다음이 어디인가"는 씬이 바뀌어도 남아야 해서
    /// Boot 씬에 있어야 한다.
    ///
    /// 그래서 <b>GameManager 없이 스테이지 씬만 단독으로 Play 하면 승패 기능이 아예 돌지 않는다.</b>
    /// 배치와 전투 감각만 확인하는 용도다.
    /// </summary>
    public class BattleSceneController : MonoBehaviour, IAssaultEditGate
    {
        [Tooltip("조우 목록도 StageRoom 도 없는 씬(훈련장)에서 쓸 출구선 X.\n\n" +
                 "있으면 스테이지가 끝나는 방(마지막 조우의 자리 · 방)의 오른쪽 벽에서 푼 값이 이긴다 — " +
                 "방 크기 보정이 벽을 옮기고, 방이 여럿이면 마지막 방이 저 멀리 있으므로 고정값은 맞지 않는다.")]
        [SerializeField] private float exitX = StageOutcomeRules.ExitLine(RoomRect.Default.MaxX);

        [Tooltip("튜토리얼 씬이면 이기고 출구를 넘었을 때 열 씬 이름. 비우면 일반 전투(지도로 돌아감).\n\n" +
                 "채우면 지도 · 보상을 거치지 않고 그 씬을 바로 열고, 지면 결과창 없이 같은 씬을 다시 연다.")]
        [SerializeField] private string tutorialNextScene = "";

        [Tooltip("파괴물 하나를 부쉈을 때 음식이 나올 확률. 회복량은 이 노드의 클리어 보상 표를 따른다. 0이면 안 나온다.")]
        [SerializeField, Range(0f, 1f)] private float breakableFoodChance = 0.25f;

        /// <summary>튜토리얼 씬인가. 지도 칸 없이 씬끼리 줄지어 이어진다.</summary>
        private bool IsTutorial => !string.IsNullOrWhiteSpace(tutorialNextScene);

        /// <summary>
        /// 이번 판이 끝나는 방의 바닥. 클리어 보상이 여기 떨어지고 출구선이 이 방의 오른쪽 벽에서 풀린다.
        /// <see cref="ResolveFinalArea"/>가 정한다.
        /// </summary>
        private RoomRect finalArea;

        /// <summary>이번 판의 출구선. 끝나는 방(<see cref="finalArea"/>)의 오른쪽 벽에서 푼다.</summary>
        private float exitLine;

        private bool isExiting;
        private bool isRestarting;

        /// <summary>
        /// 이긴 뒤 출구가 열렸는가. 이긴 순간 출구선 너머에 서 있었으면 한 번 안쪽으로 들어와야 열린다 —
        /// 바닥에 떨어진 보상(<see cref="ClearLoot"/>)을 보기도 전에 칸이 넘어가지 않게.
        /// </summary>
        private bool exitArmed;

        /// <summary>승패 기능이 도는가. GameManager 가 있어야 켜진다.</summary>
        private bool flowEnabled;

        /// <summary>양쪽이 등록을 마쳐 판정을 시작했는가. 한 번 켜지면 내려가지 않는다.</summary>
        private bool judging;

        private StageOutcome outcome = StageOutcome.Undecided;

        private StageResultScreen resultUI;

        /// <summary>
        /// 웨이브 · 라운드를 굴리는 쪽. <b>없어도 된다</b> — 씬에 적을 직접 놓은 방
        /// (Stage_Mini · 훈련장)은 지금까지처럼 그대로 돈다.
        /// 있으면 승리 판정이 이쪽에 "아직 나올 적이 남았는지"를 물어본다.
        /// </summary>
        private StageProgressSource progress;

        /// <summary>
        /// 파티 명부. <b>패배 판정이 보는 곳</b>이고, 파티 체력바가 보는 것과 같은 목록이다.
        ///
        /// <see cref="BattleRegistry"/>로 전멸을 판정하면 안 된다 — 거기에는 필드에 선 몸만
        /// 들어 있어서(꺼진 동료는 <c>OnDisable</c>에서 빠진다) 시전자가 바뀌는 사이에
        /// 아무도 등록돼 있지 않은 프레임이 생기고, 그 한 프레임이 전멸로 읽혔다.
        ///
        /// <b>없어도 된다</b> — 파티 없이 도는 훈련장은 등록 목록으로 떨어진다.
        /// </summary>
        private PartyRoster party;

        /// <summary>지금 떠 있는 이 씬의 이름. 전환할 때 "무엇을 내릴지"가 된다.</summary>
        private string SceneName => gameObject.scene.name;

        // ── 총공격 편성 문 ───────────────────────────────

        /// <summary>
        /// 총공격 편성을 바꿔도 되는가(<see cref="IAssaultEditGate"/>). <b>싸움 밖에서만</b> — 이긴 뒤, 또는 방 사이 통로.
        /// 규칙은 <see cref="AssaultRules.BattleNodeAllowsEdit"/>, 여기는 지금 상태를 넣기만 한다.
        ///
        /// 런이 여기서 끝나는 칸(보스)은 이겨도 "모든 스테이지 클리어" 창만 남으므로 열지 않는다.
        /// </summary>
        public bool AssaultEditable
            => AssaultRules.BattleNodeAllowsEdit(FightOutcome, betweenRooms: progress != null && progress.AwaitingEntry,
                                                 leaving: isExiting || isRestarting || RunEndsHere);

        /// <summary>
        /// 이 칸의 승패. 판정이 도는 런에서는 판정 결과 그대로다.
        /// 판정이 안 도는 씬 단독 실행은 같은 규칙(<see cref="StageOutcomeRules.Evaluate(int, bool, bool)"/>)을 지금 필드에 대어 본다 —
        /// 적을 다 잡고 더 나올 적이 없으면 이긴 것으로 친다.
        /// </summary>
        private StageOutcome FightOutcome
            => flowEnabled
                ? outcome
                : StageOutcomeRules.Evaluate(BattleRegistry.AliveEnemyCount(), PartyWiped(),
                                             progress != null && progress.ThreatsRemaining);

        /// <summary>이 칸이 런의 마지막이다 — 이기면 다음 칸이 없다.</summary>
        private bool RunEndsHere => flowEnabled && !IsTutorial && GameManager.Instance != null && !GameManager.Instance.HasNextNode;

        private void OnEnable()
        {
            AssaultEditGate.Register(this);
            BreakableProp.Broken += HandlePropBroken;
        }

        private void OnDisable()
        {
            AssaultEditGate.Unregister(this);
            BreakableProp.Broken -= HandlePropBroken;
        }

        private void HandlePropBroken(BreakableProp prop)
        {
            if (UnityEngine.Random.value < breakableFoodChance)
                ClearLoot.DropFoodAt(prop.transform.position, FoodHealRatio());
        }

        /// <summary>이 노드의 음식 하나가 회복하는 비율. 지도를 안 거친 씬이면 표의 기본값이다.</summary>
        private static float FoodHealRatio()
        {
            GameManager gm = GameManager.Instance;
            NodeReward reward = gm != null && gm.RunStage != null && gm.CurrentNode != null
                ? gm.RunStage.RewardOf(gm.CurrentNode.Kind)
                : null;
            return (reward?.food ?? new FoodDropTable()).healRatio;
        }

        private void Start()
        {
            // 일시정지 창은 씬 단독 실행에서도 필요하다(그 안의 [처음부터]도). GameManager 체크보다 먼저 띄운다.
            // 런 재시작([처음부터])은 창 안에 있다. 우측 상단 [ESC 일시정지] 안내는 런 바의 [ESC] 설정이 흡수했다.
            PauseMenu.Create(this, "마을로", ExitToLobby, onRestart: RestartStage);
            // 런 바 — 지도 · 칸과 같은 상단 띠. 일시정지 창보다 뒤에 지어야 [ESC] 설정이 붙는다.
            RunBarHUD.Create(this, RunBarHUD.Mode.Battle);

            progress = FindAnyObjectByType<StageProgressSource>();

            // 로스터는 그쪽 Start 에서 만들어지므로 여기서는 참조만 잡는다 —
            // 실행 순서가 정해져 있지 않아 지금 Roster 를 읽으면 비어 있을 수 있다.
            party = FindAnyObjectByType<PartyRoster>();

            // 판정이 안 도는 씬 단독 실행에서도 풀어 둔다 — 로그로 끝나는 방과 문턱을 같이 확인할 수 있다.
            ResolveFinalArea();

            // 씬 단독 실행 대응 — Boot 씬 없이 배틀 씬만 Play 했을 때
            if (GameManager.Instance == null)
            {
                Debug.LogWarning(
                    "[Battle] GameManager 없음. 씬 단독 실행 모드로 진행합니다 — 승리·패배 판정이 돌지 않습니다.");
                return;
            }

            flowEnabled = true;
            resultUI = StageResultScreen.Create(this);

            BeginStage();
        }

        private void BeginStage()
        {
            TimeControl.Reset();

            // 총공격 칸이 비어 있으면 보유 스킬로 채운다 — 빈 채로 들어가면 총공격키가 헛돈다.
            RunProgression.Current.FillEmptyAssaultSlots();
            BattleStartEffects.Fire();

            GameManager gm = GameManager.Instance;

            // 지도를 거치지 않고 이 씬이 떴다. 승리하면 갈 칸이 없어 전체 클리어로 보인다 —
            // Boot 에서 시작하면 생길 수 없는 상태라, 보이면 흐름이 어딘가 새고 있다는 뜻이다.
            if (gm.CurrentNode == null && !IsTutorial)
                Debug.LogWarning($"[Battle] 들어가 있는 지도 노드가 없다({SceneName}). 이기면 전체 클리어로 처리된다.");

            Debug.Log($"[Battle] 전투 시작 {gm.FloorNumber}층 / {gm.FloorCount}층 ({SceneName}) — {gm.CurrentNodeModifier}");

            Cutscenes.Play(CutsceneMoment.NodeEnter, gm.CurrentNode);
        }

        private void Update()
        {
            if (isExiting || isRestarting) return;

            // ESC는 일시정지 창이 맡는다(PauseMenu) — 거기 [마을로]가 ExitToLobby 다.

            if (flowEnabled) TickOutcome();
        }

        // ── 승패 판정 ────────────────────────────────────

        private void TickOutcome()
        {
            // 전면 UI(일시정지 · 총공격 편집)가 떠 있는 동안은 판정을 멈춘다 —
            // 그 위로 클리어 화면이 겹쳐 뜨거나, 창을 보는 사이 칸이 넘어가면 안 된다.
            if (GameplayModal.IsOpen) return;

            if (outcome == StageOutcome.Undecided)
            {
                Judge();
                return;
            }

            // 이긴 뒤에는 출구만 본다. 진 뒤에는 버튼이 다음 행동을 정한다.
            if (outcome != StageOutcome.Victory || !(IsTutorial || GameManager.Instance.HasNextNode)) return;

            bool atExit = ExitReached();
            if (!exitArmed)
            {
                exitArmed = !atExit;
                return;
            }

            if (!atExit) return;

            if (IsTutorial) GoToNextTutorial();
            else ReturnToMap();
        }

        private void Judge()
        {
            // Entity 는 Start 에서 스스로 등록한다. 그 전에 판정하면 적 0명 = 승리라,
            // 씬이 뜨자마자 결과 화면이 나온다.
            if (!judging)
            {
                // 웨이브·라운드 방은 첫 적이 나오기 전까지 적이 0명이다. 등록 수만 보고 열면
                // 그 사이에 "적 0명 = 승리"가 나온다 — 한 기라도 나올 때까지 기다린다.
                if (progress != null && !progress.HasSpawnedAny) return;

                if (!StageOutcomeRules.CanJudge(BattleRegistry.Enemies.Count, BattleRegistry.Allies.Count))
                    return;

                judging = true;
            }

            StageOutcome next = StageOutcomeRules.Evaluate(
                BattleRegistry.AliveEnemyCount(),
                PartyWiped(),
                progress != null && progress.ThreatsRemaining);

            if (next == StageOutcome.Undecided) return;

            outcome = next;

            if (next == StageOutcome.Victory) HandleVictory();
            else HandleDefeat();
        }

        private bool PartyWiped() => PartyBodies.Wiped(party);

        /// <summary>
        /// 조작 중인 몸이 출구선을 넘었는가.
        ///
        /// 꺼진 동료는 <c>SetActive(false)</c> 상태라 좌표가 마지막에 있던 자리 그대로다.
        /// 활성 여부를 같이 보지 않으면 꺼진 동료의 옛 좌표로 스테이지가 넘어간다.
        /// </summary>
        private bool ExitReached()
        {
            foreach (Entity e in BattleRegistry.Allies)
            {
                if (e == null || !e.isActiveAndEnabled || e.Combat.IsDead) continue;
                if (StageOutcomeRules.ReachedExit(e.transform.position.x, exitLine)) return true;
            }

            return false;
        }

        /// <summary>
        /// 이번 판이 끝나는 방과 그 출구선을 정한다. 묻는 순서는 셋이다.
        /// <list type="number">
        /// <item>조우 목록(<see cref="StageProgressSource.TryGetFinalArea"/>) — 방이 여럿이면 <b>마지막 방</b>.
        /// 아레나 · 통로 스테이지와 웨이브 방이 전부 이 길로 온다.</item>
        /// <item>씬의 방(<see cref="StageRoom"/>) — 조우 목록 없이 방만 있는 씬.</item>
        /// <item>저작값(<see cref="exitX"/>) — 둘 다 없는 씬(훈련장).</item>
        /// </list>
        ///
        /// <b>"씬의 방 하나"를 가정하면 안 된다.</b> 통로로 이어진 아레나 스테이지는 방이 없어 기준 방(x −6~6)으로
        /// 떨어지는데, 그러면 보상이 첫 방 좌표에 떨어지고 출구선(x 5)이 첫 방 안이라 마지막 방에서는 이미 넘은 것으로
        /// 쳐져 <b>출구가 영영 안 열린다.</b> 방 크기 보정도 벽을 옮기므로 고정값은 100% 방에서만 맞는다.
        ///
        /// <see cref="StageRoom"/>(-300)과 디렉터의 Awake가 이 Start보다 먼저 돌아 방 · 목록이 준비돼 있다.
        /// </summary>
        private void ResolveFinalArea()
        {
            string source;
            StageRoom room = StageRoom.Find();

            if (progress != null && progress.TryGetFinalArea(out finalArea))
            {
                source = "마지막 조우";
            }
            else if (room != null)
            {
                finalArea = room.Room;
                source = $"방 {room.Percent}%";
            }
            else
            {
                finalArea = StageOutcomeRules.AuthoredArea(exitX);
                source = "저작값";
            }

            exitLine = StageOutcomeRules.ExitLine(finalArea.MaxX);
            Debug.Log($"[Battle] 끝나는 방 {finalArea} ({source}) — 출구선 x = {exitLine}", this);
        }

        private void HandleVictory()
        {
            // 시간이 멈춘 채(튜토리얼 대사 등) 마지막 적이 죽으면 Scale 이 0 인 채로 남아 출구까지 걸어갈 수가 없다.
            TimeControl.Reset();

            // 튜토리얼은 보상도 지도도 없다. 걸어 나가면 다음 튜토리얼 씬이다.
            if (IsTutorial)
            {
                Debug.Log($"[Battle] 튜토리얼 클리어 ({SceneName}) → {tutorialNextScene}");
                resultUI?.ShowExitArrow("다음으로", "튜토리얼 클리어");
                return;
            }

            PlayLog.NodeResult(PlayNode.Cleared);

            // 컷신이 있으면 다 보고 나서 보상 · 전체 클리어 창이 나온다. 없으면 바로 이어진다.
            Cutscenes.Play(CutsceneMoment.NodeClear, GameManager.Instance.CurrentNode, FinishVictory);
        }

        /// <summary>이긴 뒤의 보상과 안내. 보스 칸이면 런 종료 창.</summary>
        private void FinishVictory()
        {
            GameManager gm = GameManager.Instance;

            // 들어가 있는 칸이 없으면(지도를 안 거친 씬 — BeginStage가 이미 경고했다) 일반 전투로 친다.
            MapNodeKind kind = gm.CurrentNode != null ? gm.CurrentNode.Kind : MapNodeKind.Battle;

            Debug.Log($"[Battle] {gm.FloorNumber}층 {kind} 클리어");

            if (gm.HasNextNode)
            {
                NodeReward reward = gm.RunStage != null ? gm.RunStage.RewardOf(kind) : null;
                RelicData gained = DropLoot(reward, kind);

                // 안내만 띄우고 조작은 막지 않는다. 걸어가야 넘어가는 방식이다. 안내 칸은 폭 260이라 짧게 쓴다.
                // 정예는 금화 · 유물을 보여 준다 — 정예를 고른 값을 받았다는 것이 화면에서 확인돼야 다음에도 고른다.
                bool elite = kind == MapNodeKind.Elite;
                string relic = gained != null ? " · 유물 1개" : "";
                string label = elite && reward != null
                    ? $"금화 {reward.gold}{relic} · 지도로"
                    : "보상을 줍고 지도로";

                resultUI?.ShowExitArrow(label, elite ? "정예 클리어" : "스테이지 클리어");
                return;
            }

            // 마지막 칸(보스)은 런이 끝난다 — 주워 갈 다음이 없으니 보상도 안 떨어진다.
            resultUI?.ShowAllClear(ExitToLobby);
        }

        /// <summary>
        /// 클리어 보상을 바닥에 놓는다 — 금화 하나(그 칸의 클리어 골드)와 상자 하나(<see cref="ClearLoot"/>).
        /// 적을 잡을 때는 아무것도 안 들어온다. 판정은 결과가 정해질 때 한 번만 부르므로 한 칸에 한 번만 떨어지고,
        /// 진 판에서 재시작해 이기면 그때 처음 떨어진다.
        ///
        /// <b>끝나는 방(<see cref="finalArea"/>) 안에 떨어진다.</b> 방이 여럿이면 마지막 방이다 — 중간 방을 깰 때는
        /// 이기지 않으므로(<see cref="StageProgressSource.ThreatsRemaining"/>) 여기까지 안 온다.
        ///
        /// 무엇을 얼마나 주는지는 스테이지 에셋의 보상표(<see cref="NodeReward"/>)가 정한다. 정예 노드면 상자가 빨갛다. 유물은 줍지 않고 바로 들어온다 —
        /// 보유 한도가 찼을 때만 바닥에 놓이고, 주우면 교체 창이 뜬다.
        /// </summary>
        /// <returns>나온 유물. 없으면 null.</returns>
        private RelicData DropLoot(NodeReward reward, MapNodeKind kind)
        {
            if (reward == null)
            {
                Debug.LogWarning($"[Battle] 이 스테이지의 보상표에 {kind} 노드가 없다. 보상 없이 넘어간다.");
                return null;
            }

            // 끝나는 방 한가운데 — 마지막으로 서 있던 자리에 떨어지면 벽 · 출구 쪽에 몰려 글이 겹치거나 가린다.
            Vector3 at = new Vector3(finalArea.CenterX, 0f, finalArea.CenterZ);

            RunProgression run = RunProgression.Current;
            RelicCatalog relics = RelicCatalog.Get();
            int maxRelics = relics != null ? relics.MaxHeld : 0;

            ClearRewardResult result = ClearReward.Resolve(
                reward, kind, run, ScrollCatalog.All(),
                run.RollRelic, maxRelics, () => UnityEngine.Random.value);

            ClearLoot.Drop(at, finalArea, exitLine, in result);

            if (result.RelicAutoTaken)
            {
                Sfx.Play(SfxId.Pickup);
                LootPickup.Popup(at, $"유물 — {result.Relic.Label}", UiTheme.Gold);
                Debug.Log($"[Battle] 클리어 보상 유물 — {result.Relic.Label} ({result.Relic.rarity})");
            }

            return result.Relic;
        }

        private void HandleDefeat()
        {
            CastDirector.RecallScene();
            TimeControl.Reset();
            StopAllEnemies();

            // 튜토리얼은 결과창 없이 같은 씬을 바로 다시 연다.
            if (IsTutorial)
            {
                Debug.Log($"[Battle] 튜토리얼 패배 ({SceneName}) — 같은 씬 재시작");
                ReloadTutorial();
                return;
            }

            PlayLog.NodeResult(PlayNode.Defeated);
            Debug.Log($"[Battle] {GameManager.Instance.FloorNumber}층 패배");

            resultUI?.ShowDefeat(RetryStage, ExitToLobby);
        }

        /// <summary>진 뒤에도 적이 시체를 계속 두들기지 않게 한다.</summary>
        private static void StopAllEnemies()
        {
            foreach (Entity e in BattleRegistry.Enemies)
                if (e is Enemy enemy) enemy.StopAI();
        }

        // ── 전환 ────────────────────────────────────────

        /// <summary>
        /// 전환은 <b>먼저 접수시키고 그다음에 치운다.</b>
        ///
        /// 순서를 뒤집으면 안 된다 — SceneLoader 가 다른 전환 중이라 요청을 거절했을 때
        /// <see cref="BattleRegistry"/>만 비워진 채로 이 씬이 계속 돌아, 아무도 서로를 못 찾는
        /// 유령 전투가 된다. 접수된 뒤에 비우는 것은 안전하다: SwapTo 는 페이드부터 시작하므로
        /// 실제 언로드는 몇 프레임 뒤다.
        /// </summary>
        private void ReturnToMap()
        {
            if (isExiting || isRestarting) return;

            // 몸이 아직 씬에 있을 때 찍는다. 전환이 시작되면 물어볼 곳이 없다.
            CapturePartyState();

            if (!GameManager.Instance.CompleteNodeAndReturnToMap(SceneName)) return;

            isExiting = true;   // 전환이 끝날 때까지 이 씬의 판정을 멈춘다
            CleanupStage();
            ClearSceneStatics();
        }

        /// <summary>
        /// 파티의 잔여 체력을 런 데이터에 찍는다. <b>스테이지를 클리어하고 넘어갈 때만</b> 부른다.
        ///
        /// 그 시점 선택이 곧 재시작 규칙이다 — 패배 후 같은 스테이지를 다시 하면
        /// <b>그 스테이지를 시작할 때의 기록</b>이 그대로 다시 읽힌다. 되돌리는 코드가 필요 없다.
        /// </summary>
        private static void CapturePartyState() => PartyBodies.Capture();

        /// <summary>
        /// 튜토리얼 출구. 지도 · 파티 기록을 거치지 않는다 — 튜토리얼은 런이 아니라서 남길 진행이 없다.
        /// 마지막 씬은 <c>tutorialNextScene</c>이 MainMenu 라 그대로 타이틀로 돌아간다.
        /// </summary>
        private void GoToNextTutorial()
        {
            if (isExiting || isRestarting) return;

            bool toMenu = tutorialNextScene == SceneNames.MainMenu;
            if (!GameManager.Instance.GoToScene(tutorialNextScene, SceneName,
                                                toMenu ? OnReturnedToLobby : OnBattleReloaded)) return;

            isExiting = true;
            CleanupStage();
            ClearSceneStatics();
        }

        /// <summary>튜토리얼 같은 씬 재시작. 패배와 일시정지 창 [처음부터]가 부른다.</summary>
        private void ReloadTutorial()
        {
            if (isExiting || isRestarting) return;
            if (!GameManager.Instance.GoToScene(SceneName, SceneName, OnBattleReloaded)) return;

            isRestarting = true;
            CleanupStage();
            ClearSceneStatics();
        }

        /// <summary>패배 후 [이 스테이지 재시작]. 스테이지 번호는 유지된다.</summary>
        private void RetryStage()
        {
            if (isExiting || isRestarting) return;
            if (!GameManager.Instance.RestartCurrentStage(SceneName, OnBattleReloaded)) return;

            isRestarting = true;
            CleanupStage();
            ClearSceneStatics();
        }

        /// <summary>
        /// 런을 처음부터 다시 시작한다. 일시정지 창(<see cref="PauseMenu"/>)의 [처음부터] 확인이 부른다.
        ///
        /// 오브젝트를 하나씩 초기값으로 되돌리는 대신 씬을 통째로 내렸다 다시 올린다 —
        /// 리셋 누락이 원천적으로 생길 수 없는 방식이고, 이 프로젝트는 이미 ESC 이탈에서
        /// 같은 구조를 쓰고 있다.
        /// </summary>
        public void RestartStage()
        {
            if (isExiting || isRestarting) return;
            if (SceneLoader.Instance != null && SceneLoader.Instance.IsBusy) return;

            // ── 씬 단독 실행 모드: SceneLoader 가 없으니 현재 씬을 직접 다시 로드한다.
            if (SceneLoader.Instance == null || GameManager.Instance == null)
            {
                Debug.Log("[Battle] 씬 단독 실행 모드 — 현재 씬을 다시 로드한다.");

                isRestarting = true;
                CleanupStage();
                ClearSceneStatics();

                SceneManager.LoadScene(SceneName);
                return;
            }

            // 튜토리얼에는 버릴 런이 없다 — [처음부터]는 이 씬을 처음부터다.
            if (IsTutorial)
            {
                ReloadTutorial();
                return;
            }

            if (!GameManager.Instance.RestartRun(SceneName, OnReturnedToMap)) return;

            Debug.Log("[Battle] 런 초기화 — 새 지도를 올린다.");

            isRestarting = true;
            CleanupStage();
            ClearSceneStatics();
        }

        private void ExitToLobby()
        {
            if (isExiting || isRestarting) return;
            if (GameManager.Instance == null) return;
            if (!GameManager.Instance.ReturnToLobby(SceneName, OnReturnedToLobby)) return;

            isExiting = true;
            CleanupStage();
            ClearSceneStatics();
        }

        /// <summary>
        /// 씬 경계를 넘어 살아남는 static 은 반드시 <b>지금</b> 비운다.
        ///
        /// 새 씬의 Entity 는 Start 에서 스스로 등록하므로, 로드가 끝난 뒤에 비우면
        /// 갓 등록된 새 Entity 까지 날아가 타게팅이 통째로 죽는다. 지금 비워도 곧 파괴될
        /// 옛 Entity 의 OnDestroy → Unregister 는 빈 목록에 대한 no-op 이라 안전하다.
        /// </summary>
        public static void ClearSceneStatics()
        {
            CastDirector.RecallScene();
            TimeControl.Reset();
            BattleRegistry.Clear();

            // 공격권도 씬을 넘어 살아남는다. 두고 가면 새 스테이지 첫 몇 초 동안
            // 지난 판의 임대가 정원을 차지해 아무도 공격하지 않는다.
            EnemyAttackTokens.ResetAll();
            EngagementSlots.ClearAll();
        }

        /// <summary>
        /// 새 배틀 씬이 올라온 뒤 도는 콜백. 이 시점에 this 는 이미 파괴돼 있다.
        /// <see cref="BattleRegistry"/> 를 여기서 비우면 안 된다 — 새 씬의 Entity 가
        /// 이미 등록을 마친 뒤이기 때문이다.
        /// </summary>
        private static void OnBattleReloaded()
        {
            AudioManager.Instance?.PlayBattleBgm();
        }

        /// <summary>
        /// 런을 처음부터 다시 열어 지도 씬이 올라온 뒤 도는 콜백. 이 시점에 this 는 이미 파괴돼 있다.
        /// 칸을 깨고 지도로 갈 때는 부르지 않는다 — 전투 곡이 끊기지 않고 다음 칸을 고를 때까지 이어진다.
        /// </summary>
        private static void OnReturnedToMap()
        {
            AudioManager.Instance?.PlayMenuBgm();
        }

        /// <summary>
        /// 씬이 통째로 언로드되므로 오브젝트 파괴는 불필요.
        /// 씬 경계를 넘어 살아남는 것들만 정리한다.
        /// </summary>
        private void CleanupStage()
        {
            CastDirector.RecallScene();
            StopAllCoroutines();

            // TODO: DOTween 등을 도입했다면 여기서 전역 트윈 Kill
        }

        /// <summary>
        /// 배틀 씬이 완전히 내려간 뒤 도는 콜백. 이 시점에 this 는 이미 파괴돼 있으므로
        /// 인스턴스 필드를 만지면 안 된다 — static 만 정리한다.
        /// </summary>
        private static void OnReturnedToLobby()
        {
            // CombatCoordinator 가 Scale = 0 인 채로 파괴됐을 수 있다.
            // Domain Reload 가 꺼져 있으면 static 이 그대로 살아남아 다음 런이 멈춘 채 시작한다.
            TimeControl.Reset();

            // BattleRegistry 는 여기서 비우지 않는다 — 로비에는 주인공과 허수아비가 있어서
            // 로드가 끝난 뒤에 비우면 갓 등록된 그 둘이 날아간다. 떠나기 전에 ClearSceneStatics 가 이미 비웠다.

            AudioManager.Instance?.PlayMenuBgm();
        }

        private void OnDestroy()
        {
            Debug.Log("[Battle] 씬 정리 완료");
        }
    }
}
