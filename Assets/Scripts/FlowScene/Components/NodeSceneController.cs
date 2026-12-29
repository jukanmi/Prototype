using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Prototype
{
    /// <summary>비전투 칸의 종류. 씬 하나에 하나를 고른다.</summary>
    public enum NodeSceneKind
    {
        /// <summary>카드 상점. 상인 NPC가 <see cref="NodeSceneController.OpenShop"/>을 부르면 창을 연다.</summary>
        Shop = 1,

        /// <summary>
        /// 이벤트. 내용물은 씬마다 다르다 — 선택지(<see cref="NodeSceneController.OpenEvent"/>) ·
        /// NPC와 싸움(선택지의 <see cref="RunEventChoice.fight"/>) · 모닥불(<see cref="NodeSceneController.Rest"/>).
        /// </summary>
        Event = 2,
    }

    /// <summary>
    /// 상점 · 이벤트 씬의 진입 지휘자. <see cref="BattleSceneController"/>의 비전투판이다.
    ///
    /// 씬의 상호작용 지점(<see cref="Interactable"/>)이 인스펙터에서 <see cref="OpenShop"/> · <see cref="OpenEvent"/> · <see cref="Rest"/>을 부르고,
    /// 각 흐름은 <see cref="ShopNodeFlow"/> · <see cref="EventNodeFlow"/> · <see cref="RestNodeFlow"/> · <see cref="NodeFightFlow"/>에 위임한다.
    /// 이 클래스는 씬 배선 · 출구 · 전환 · 총공격 편집 관문만 담당한다.
    /// </summary>
    public class NodeSceneController : MonoBehaviour, IAssaultEditGate
    {
        [Tooltip("이 씬이 어떤 노드인가.")]
        [SerializeField] private NodeSceneKind kind = NodeSceneKind.Event;

        [Tooltip("OpenEvent가 뽑을 후보. 창을 처음 열 때 하나를 무작위로 고른다.")]
        [SerializeField] private RunEventData[] events = new RunEventData[0];

        [Tooltip("방(StageRoom)이 없는 씬에서만 쓰는 출구선 X. 방이 있으면 그 오른쪽 벽에서 1 안쪽(StageOutcomeRules.ExitLine)이 이긴다 " +
                 "— 방 크기를 바꿔도 출구가 따라간다.")]
        [SerializeField] private float exitX = 7f;

        /// <summary>이번 칸의 출구선. <see cref="ResolveExitLine"/>이 방에서 푼다.</summary>
        private float exitLine;

        [Header("싸움 (선택지의 fight)")]
        [Tooltip("적으로 돌아설 NPC. 싸움이 시작되면 사라지고 그 자리에 적이 선다.")]
        [SerializeField] private GameObject fightNpc;

        [Tooltip("NPC 대신 설 적.")]
        [SerializeField] private EnemyData fightEnemy;

        [Tooltip("적이 선 뒤 AI가 깨어나기까지 서 있는 시간.")]
        [SerializeField] private float fightHoldSeconds = 0.6f;

        [Tooltip("정예로 세운다 — 체력 · 공격 배율과 정예 표식은 전투 노드의 정예와 같다(EnemySpawnService).\n" +
                 "어떤 패턴을 쓰는지는 적 프리팹의 EnemyPatternAction이 정한다(검객: Enemy_Duelist).")]
        [SerializeField] private bool fightElite = true;

        private readonly ShopNodeFlow shopFlow = new ShopNodeFlow();
        private readonly EventNodeFlow eventFlow = new EventNodeFlow();
        private readonly RestNodeFlow restFlow = new RestNodeFlow();
        private readonly NodeFightFlow fightFlow = new NodeFightFlow();

        private bool leaving;
        private StageResultScreen resultUI;
        private PartyRoster party;

        public NodeSceneKind Kind => kind;
        public IReadOnlyList<RunEventData> Events => events;
        public GameObject FightNpc => fightNpc;
        public EnemyData FightEnemy => fightEnemy;

        private string SceneName => gameObject.scene.name;

        /// <summary>
        /// 총공격 편성을 바꿔도 되는가(<see cref="IAssaultEditGate"/>). 싸움이 안 벌어졌거나 이겼고 · 지지 않았고 ·
        /// 노드를 떠나는 중이 아니면 — 규칙은 <see cref="AssaultRules.PeacefulNodeAllowsEdit"/>.
        /// </summary>
        public bool AssaultEditable
            => AssaultRules.PeacefulNodeAllowsEdit(fightFlow.IsFighting || eventFlow.HasPendingFight, fightFlow.IsDefeated, leaving);

        private void OnEnable() => AssaultEditGate.Register(this);

        private void OnDisable() => AssaultEditGate.Unregister(this);

        private static IReadOnlyList<PartyMemberData> Roster
            => GameManager.Instance != null && GameManager.Instance.Loadout != null
                ? GameManager.Instance.Loadout.Members
                : null;

        private static RunStageData Stage => GameManager.Instance != null ? GameManager.Instance.RunStage : null;

        private static ShopData Shop => Stage != null ? Stage.shop : new ShopData();
        private static RestData RestNumbers => Stage != null ? Stage.rest : new RestData();

        private void Start()
        {
            UiKit.EnsureEventSystem();

            if (GameManager.Instance == null)
                Debug.LogWarning("[Node] GameManager 없음. 씬 단독 실행 — 나가면 이 씬을 다시 연다.");

            RunBarHUD.Create(this, RunBarHUD.Mode.Overlay);

            party = FindAnyObjectByType<PartyRoster>();
            resultUI = StageResultScreen.Create(this);
            exitLine = ResolveExitLine();
            ShowExit();

            Debug.Log($"[Node] {kind} 노드 진입 ({SceneName}) — 골드 {RunProgression.Current.Gold}");
            if (GameManager.Instance != null) Cutscenes.Play(CutsceneMoment.NodeEnter, GameManager.Instance.CurrentNode);
        }

        private void OnDestroy() => shopFlow.ReleaseIfOpen();

        private void Update()
        {
            if (leaving || fightFlow.IsDefeated) return;
            if (SkillRemoveWindow.IsOpen) return;   // 상점 위에 겹쳐 뜬다 — ESC는 그 창 것이다

            if (shopFlow.IsOpen)
            {
                shopFlow.TickCancel();
                return;
            }

            if (eventFlow.TryTakePendingFight(out RunEventChoice fightChoice))
                fightFlow.Start(gameObject, fightNpc, fightEnemy, fightHoldSeconds, fightElite, fightChoice, resultUI);

            if (fightFlow.IsFighting) fightFlow.Tick(party, Roster, resultUI, Retry, ExitToLobby, this);
            else if (ExitReached()) Leave();
        }

        // ── 상호작용 지점이 부르는 것 (Interactable.onInteract) ──

        /// <summary>카드 상점 창. 처음 열 때 한 번 뽑고, 닫았다 다시 열어도 같은 물건이다.</summary>
        public void OpenShop()
        {
            if (leaving || fightFlow.IsDefeated || fightFlow.IsFighting) return;
            shopFlow.Open(transform, Roster, Shop);
        }

        /// <summary>이벤트 대화창. 처음 한 번 이벤트를 뽑아 두고, 고른 뒤 다시 말을 걸면 결과만 보인다.</summary>
        public void OpenEvent()
        {
            if (!CanTalk()) return;
            eventFlow.Open(events, Roster, this);
        }

        /// <summary>모닥불 휴식. 처음 한 번 파티 전원을 회복하고 대화창에 결과를 띄운다.</summary>
        public void Rest()
        {
            if (!CanTalk()) return;
            restFlow.Rest(RestNumbers, Roster);
        }

        private bool CanTalk()
            => !leaving && !fightFlow.IsDefeated && !fightFlow.IsFighting && !shopFlow.IsOpen && !DialogueWindow.IsOpen;

        // ── 출구 · 전환 ─────────────────────────────────

        private void ShowExit() => resultUI?.ShowExitArrow("지도로", "");

        private float ResolveExitLine()
        {
            StageRoom room = StageRoom.Find();
            return room != null ? StageOutcomeRules.ExitLine(room.Room.MaxX) : exitX;
        }

        private bool ExitReached()
        {
            Entity body = BattleRegistry.Controlled;
            return body != null && body.isActiveAndEnabled && !body.Combat.IsDead
                   && StageOutcomeRules.ReachedExit(body.transform.position.x, exitLine);
        }

        /// <summary>이 노드를 끝내고 지도로 돌아간다. 몸이 아직 씬에 있을 때 체력을 찍는다.</summary>
        public void Leave()
        {
            if (leaving) return;

            PartyBodies.Capture();
            Transition(gm =>
            {
                if (gm.CompleteNodeAndReturnToMap(SceneName, PlayMenuBgm)) return true;

                // 들어가 있는 노드가 없다 — 지도를 안 거치고 이 씬이 떴다. 갇히지 않게 마을로 보낸다.
                if (gm.CurrentNode != null || !gm.ReturnToLobby(SceneName, PlayMenuBgm)) return false;

                Debug.LogWarning($"[Node] 들어가 있는 지도 노드가 없다({SceneName}) — 마을로 돌아간다.");
                return true;
            });
        }

        private void Retry() => Transition(gm => gm.RestartCurrentStage(SceneName, PlayMenuBgm));

        private void ExitToLobby() => Transition(gm => gm.ReturnToLobby(SceneName, PlayMenuBgm));

        private void Transition(Func<GameManager, bool> go)
        {
            if (leaving) return;

            GameManager gm = GameManager.Instance;
            if (gm == null || SceneLoader.Instance == null)
            {
                leaving = true;
                BattleSceneController.ClearSceneStatics();
                SceneManager.LoadScene(SceneName);
                return;
            }

            if (!go(gm)) return;

            leaving = true;
            BattleSceneController.ClearSceneStatics();
        }

        private static void PlayMenuBgm() => AudioManager.Instance?.PlayMenuBgm();
    }
}
