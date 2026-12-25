// 런 지도 화면 — 칸 · 선 · 상태 색 · 키보드 이동.
//
// 그리기(RunMapScreen)와 판단(RunMapViewRules · RunMapLayout)을 나눴다. 칸이 어떤 상태인지,
// 선이 지나온 길인지, 방향키가 어디로 가는지는 씬 없이 테스트가 본다.
// 그림이 없어서 전부 코드로 짓는다(NodeWindows와 같은 방침). 아이콘이 생기면 칸 버튼만 바꾼다.
//
// 계획서: docs/Run_Map_Plan.md (2.6 · 2단계)

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Prototype
{
    // ══ RunMapScreen ═══════════════════════════════════════════

    /// <summary>
    /// 지도 씬의 화면. 진행(<see cref="RunMapProgress"/>)을 받아 그리고, 칸을 누르면 넘겨받은 콜백을 부른다.
    /// <b>무엇을 할지는 부르는 쪽이 정한다</b> — 3단계에서 <c>GameManager</c>가 "그 칸으로 씬 전환"을 넘긴다.
    ///
    /// <c>GameManager</c>가 런을 들고 있으면 그 진행을 그리고, 칸을 누르면 그 칸의 씬으로 간다.
    /// 없으면(지도 씬 단독 실행) <b>미리보기</b>다 — 레시피를 고를 때 게임을 처음부터 안 켜도 되게,
    /// 누르면 그 칸을 끝낸 것으로 치고 다음 층으로 걸어간다. [다시 굴리기]가 새 시드로 바꾼다.
    ///
    /// 콜백 안에서 이 컴포넌트를 만지지 않는다 — 실제 흐름에서는 전환이 끝날 때 이미 파괴돼 있다
    /// (<c>MainMenuController</c> 주석과 같은 함정). 미리보기만 같은 씬에서 다시 그린다.
    /// </summary>
    public class RunMapScreen : MonoBehaviour, IAssaultEditGate
    {
        /// <summary>지도는 싸움이 없는 곳이라 총공격 편성이 늘 열린다 — 런 바의 총공격 칸을 누르면 편집창이 뜬다.</summary>
        public bool AssaultEditable => true;

        private void OnEnable() => AssaultEditGate.Register(this);

        private void OnDisable() => AssaultEditGate.Unregister(this);

        [Header("미리보기 (GameManager 가 지도를 안 줄 때)")]
        [Tooltip("미리보기로 굴릴 레시피.")]
        [SerializeField] private RunMapRecipe previewRecipe;

        [Tooltip("0이면 켤 때마다 새 시드. 숫자를 넣으면 그 지도를 다시 본다.")]
        [SerializeField] private int previewSeed;

        [Header("입력")]
        [Tooltip("칸 고르기에 쓸 상호작용 키(Gameplay/Interact)를 읽는 액션 자산. 이 씬에는 PlayerInput이 없어 직접 받는다.")]
        [SerializeField] private InputActionAsset actions;

        private InputAction interact;

        private static readonly Color BackdropColor = UiTheme.Ink.WithAlpha(1f);
        private static readonly Color FocusColor = UiTheme.Focus;
        private static readonly Color HeaderColor = UiTheme.Gold;
        private static readonly Color InfoColor = UiTheme.TextMain;
        private static readonly Color FloorLabelColor = UiTheme.TextSub;

        private const float EdgeThickness = 6f;
        private const float FocusPad = 8f;

        private RectTransform frame;
        private RectTransform mapRoot;
        private RectTransform focus;
        private Text header;
        private Text info;

        private RunMapProgress progress;
        private Action<MapNode> onPick;
        private bool preview;

        private readonly Dictionary<GameObject, MapNode> nodeOf = new Dictionary<GameObject, MapNode>();
        private readonly Dictionary<int, Button> buttonOf = new Dictionary<int, Button>();
        private readonly List<Selectable> selectables = new List<Selectable>();
        private GameObject lastSelected;
        private Button cornerButton;

        public RunMapProgress Progress => progress;
        public RunMapRecipe PreviewRecipe => previewRecipe;

        private void Start()
        {
            UiKit.EnsureEventSystem();
            BuildFrame();
            SetUpInteractKey();

            // 런 바 — 골드 · 층 · 덱은 이 띠가 보인다. 지도 머리글은 미리보기 표시만 남는다.
            RunBarUI.Create(this, RunBarUI.Mode.Overlay);

            GameManager gm = GameManager.Instance;

            if (gm != null && gm.Progress != null)
            {
                preview = false;
                Show(gm.Progress, EnterNode);
                if (gm.Progress.Visited.Count == 0) Cutscenes.Play(CutsceneMoment.RunStart);

                // [처음부터]로 버린 런의 정산. 지우지 않는다 — 마을에 들어갈 때 합쳐서 다시 띄운다.
                if (gm.Meta.LastSettlement > 0 && gm.Progress.Visited.Count == 0)
                    SetInfo($"버린 런 정산 — 기억 조각 +{gm.Meta.LastSettlement} (보유 {gm.Meta.Currency})");
                return;
            }

            if (gm != null)
                Debug.LogWarning("[RunMap] GameManager 는 있는데 런이 없다 — 미리보기로 띄운다. 칸을 골라도 전투로 안 간다.");

            StartPreview(previewSeed != 0 ? previewSeed : Environment.TickCount);
        }

        /// <summary>
        /// 실제 런에서 칸을 골랐다. 전환은 <see cref="GameManager.EnterNode"/>가 하고,
        /// 콜백은 전부 static 만 만진다 — 전환이 끝날 때 이 화면은 이미 파괴돼 있다.
        ///
        /// 씬 없는 칸(지도에서 바로 회복)만 전환이 없어서 같은 화면을 다시 그린다.
        /// 페이드 도중 다시 눌러도 진행이 이미 "들어가 있음"이라 <c>EnterNode</c>가 거절한다.
        /// </summary>
        private void EnterNode(MapNode node)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            Action bgm = RunMapRules.IsBattle(node.Kind)
                ? (Action)(() => AudioManager.Instance?.PlayBattleBgm())
                : () => AudioManager.Instance?.PlayMenuBgm();

            if (!gm.EnterNode(node.Id, gameObject.scene.name, bgm)) return;

            if (!node.HasScene) Redraw();
        }

        private void ReturnToLobby()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            gm.ReturnToLobby(gameObject.scene.name, () => AudioManager.Instance?.PlayMenuBgm());
        }

        /// <summary>진행을 그린다. <paramref name="pick"/>은 고를 수 있는 칸을 눌렀을 때만 불린다.</summary>
        public void Show(RunMapProgress runProgress, Action<MapNode> pick)
        {
            progress = runProgress;
            onPick = pick;
            Redraw();
        }

        // ── 미리보기 ────────────────────────────────────

        private void StartPreview(int seed)
        {
            preview = true;

            if (previewRecipe == null)
            {
                Debug.LogError("[RunMap] 미리보기 레시피가 비어 있다.", this);
                SetInfo("미리보기 레시피가 비어 있다.");
                return;
            }

            if (!previewRecipe.TryGenerate(seed, out RunMap map, out List<RunMapIssue> issues))
            {
                string why = issues.Count > 0 ? issues[0].Describe() : "";
                Debug.LogError($"[RunMap] 시드 {seed} 로 지도를 못 굴렸다 — {why}", this);
                SetInfo("지도를 못 굴렸다: " + why);
                return;
            }

            string rooms = map.DescribeRooms();
            Debug.Log($"[RunMap] 미리보기 — 시드 {seed}\n{map.Describe()}" + (rooms.Length > 0 ? "\n" + rooms : ""));
            Show(new RunMapProgress(map), PreviewPick);
        }

        /// <summary>미리보기에서는 들어갔다 바로 끝낸 것으로 친다.</summary>
        private void PreviewPick(MapNode node)
        {
            progress.TrySelect(node.Id);
            progress.CompletePending();
            Redraw();

            if (progress.IsFinished) SetInfo("보스까지 왔다 — 미리보기 끝. [다시 굴리기]로 새 지도.");
        }

        // ── 틀 ─────────────────────────────────────────

        private void BuildFrame()
        {
            var canvasGo = new GameObject("RunMapCanvas");
            canvasGo.transform.SetParent(transform, false);
            UiKit.BuildCanvas(canvasGo, UiLayer.NodeWindow);

            Image backdrop = UiKit.NewImage(canvasGo.transform, "Backdrop", BackdropColor, raycast: true);
            UiKit.Stretch(backdrop.rectTransform);
            frame = backdrop.rectTransform;

            // 런 바(RunBarUI.Height) 밑으로 내린다.
            header = UiKit.NewText(frame, "Header", UiTheme.Size.Heading, HeaderColor, FontStyle.Bold);
            UiKit.Place(header, new Vector2(0.5f, 1f), new Vector2(0f, -(RunBarUI.Height + 36f)), new Vector2(1200f, 44f));

            info = UiKit.NewText(frame, "Info", UiTheme.Size.Heading, InfoColor, FontStyle.Normal);
            UiKit.Place(info, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1500f, 44f));
        }

        /// <summary>
        /// 저장해 둔 키를 얹고 Interact 액션을 켠다. 자산이 비어 있으면 Enter · 클릭만 먹는다.
        /// 다른 씬의 PlayerInput과 같은 액션 맵을 쓰지만 끄지는 않는다 — 끄면 그쪽 키까지 같이 죽을 수 있다.
        /// </summary>
        private void SetUpInteractKey()
        {
            if (actions == null)
            {
                Debug.LogWarning("[RunMap] 입력 액션 자산이 비어 있다 — 상호작용 키로 칸을 못 고른다(Enter · 클릭은 된다).", this);
                return;
            }

            RebindManager.Load(actions);

            interact = InputBindingUtility.FindAction(actions, InputActionNames.Gameplay.Map, InputActionNames.Gameplay.Interact);
            if (interact != null && !interact.enabled) interact.Enable();
        }

        private string InteractKeyName()
            => InputHints.Key(actions, InputActionNames.Gameplay.Map, InputActionNames.Gameplay.Interact);

        private void SetInfo(string text)
        {
            if (info != null) info.text = text;
        }

        // ── 그리기 ──────────────────────────────────────

        private void Redraw()
        {
            if (progress == null || frame == null) return;

            if (mapRoot != null) Destroy(mapRoot.gameObject);
            nodeOf.Clear();
            buttonOf.Clear();
            selectables.Clear();
            lastSelected = null;

            mapRoot = UiKit.NewRect(frame, "Map");
            UiKit.Stretch(mapRoot);

            RunMap map = progress.Map;
            HashSet<int> reach = RunMapViewRules.Reachable(progress);


            DrawEdges(map, reach);

            // 칸보다 먼저 깔아야 테두리가 칸 뒤에 선다.
            Image f = UiKit.NewImage(mapRoot, "Focus", FocusColor);
            focus = UiKit.Place(f, new Vector2(0.5f, 0.5f), Vector2.zero, RunMapLayout.NodeSize + Vector2.one * FocusPad * 2f);
            focus.gameObject.SetActive(false);

            foreach (MapNode n in map.Nodes) DrawNode(map, n, RunMapViewRules.StateOf(progress, n, reach));

            WireNavigation();
            DrawHeader(map);
            DrawCornerButton();

            SetInfo(selectables.Count > 0 ? $"칸을 고른다 — {(ActiveInput.UsingGamepad ? InputHints.MenuMove : "방향키")} · {InteractKeyName()} 또는 클릭" : "");
            if (selectables.Count > 0) Select(selectables[0].gameObject);
        }

        private void DrawHeader(RunMap map)
        {
            // 골드는 런 바가 보인다. 여기는 미리보기일 때만 쓴다.
            header.text = preview ? $"미리보기 · 시드 {map.Seed}" : "";
        }


        private void DrawEdges(RunMap map, HashSet<int> reach)
        {
            foreach (MapNode from in map.Nodes)
                foreach (int id in from.Next)
                {
                    MapNode to = map.Get(id);
                    if (to == null) continue;

                    MapEdgeState state = RunMapViewRules.EdgeOf(progress, from, to, reach);
                    Line(RunMapLayout.PositionOf(map, from), RunMapLayout.PositionOf(map, to), EdgeColor(state),
                         state == MapEdgeState.Open || state == MapEdgeState.Taken ? EdgeThickness : EdgeThickness * 0.6f);
                }
        }

        /// <summary>늘인 이미지 한 장으로 선을 긋는다. 중점에 놓고 길이만큼 늘여 기울인다.</summary>
        private void Line(Vector2 a, Vector2 b, Color color, float thickness)
        {
            Image img = UiKit.NewImage(mapRoot, "Edge", color);
            Vector2 d = b - a;

            RectTransform rect = UiKit.Place(img, new Vector2(0.5f, 0.5f), (a + b) * 0.5f, new Vector2(d.magnitude, thickness));
            rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        private void DrawNode(RunMap map, MapNode node, MapNodeState state)
        {
            // 아이콘이 있는 칸은 그림 + 이름만. 씬 이름까지 얹으면 110 높이에 안 들어간다.
            Sprite icon = IconOf(node.Kind);
            string sub = node.HasScene && icon == null ? $"\n<size=15>{node.Scene}</size>" : "";
            Button b = UiKit.CreateButton(mapRoot, $"Node_{node.Id}", RunMapViewRules.KindLabel(node.Kind) + sub,
                                          NodeColor(node.Kind, state), RunMapLayout.NodeSize, UiTheme.Size.Heading);
            UiKit.Place(b, new Vector2(0.5f, 0.5f), RunMapLayout.PositionOf(map, node), RunMapLayout.NodeSize);

            // 테두리가 상태를 말한다 — 갈 수 있는 칸은 청록, 지나온 칸은 금(기획서 5.4).
            UiFocusRim rim = b.GetComponent<UiFocusRim>();
            if (rim != null) rim.Rest = RimColor(state);
            UiKit.AddRim(b.GetComponent<Image>(), RimColor(state));

            // 색은 상태가 이미 정했다. 버튼 틴트가 한 번 더 어둡게 하면 잠긴 칸과 먼 칸이 구분이 안 된다.
            ColorBlock colors = b.colors;
            colors.disabledColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            b.colors = colors;

            Text label = b.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.supportRichText = true;
                label.color = state == MapNodeState.Closed ? UiTheme.TextOff : UiTheme.TextMain;

                if (icon != null)
                {
                    // 글자는 아래 띠로 내리고, 위 칸에 아이콘을 앉힌다.
                    var labelRect = (RectTransform)label.transform;
                    labelRect.anchorMin = Vector2.zero;
                    labelRect.anchorMax = new Vector2(1f, 0.3f);
                    labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
                    label.fontSize = UiTheme.Size.Body;

                    Color tint = state == MapNodeState.Closed ? Color.white.WithAlpha(0.35f) : Color.white;
                    Image img = UiKit.NewImage(b.transform, "Icon", tint);
                    img.sprite = icon;
                    img.preserveAspect = true;
                    UiKit.Place(img, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(IconSize, IconSize));
                }
            }

            bool selectable = state == MapNodeState.Selectable;
            b.interactable = selectable;
            b.navigation = new Navigation { mode = Navigation.Mode.None };

            if (selectable)
            {
                MapNode captured = node;
                b.onClick.AddListener(() => Pick(captured));
            }

            nodeOf[b.gameObject] = node;
            buttonOf[node.Id] = b;
        }

        /// <summary>
        /// 고를 수 있는 칸끼리만 위아래로 잇는다. 순서는 <see cref="RunMapViewRules.NavigationOrder"/>가 정한다 —
        /// 화면이 따로 정렬하면 테스트가 보는 순서와 실제 방향키 순서가 갈릴 수 있다.
        /// </summary>
        private void WireNavigation()
        {
            foreach (MapNode n in RunMapViewRules.NavigationOrder(progress))
                if (buttonOf.TryGetValue(n.Id, out Button b)) selectables.Add(b);

            for (int i = 0; i < selectables.Count; i++)
            {
                selectables[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? selectables[i - 1] : null,
                    selectOnDown = i + 1 < selectables.Count ? selectables[i + 1] : null,
                };
            }
        }

        /// <summary>
        /// 좌상단 버튼. 미리보기면 [다시 굴리기], 실제 런이면 [마을로] —
        /// 지도 씬에는 전투 씬의 ESC 이탈이 없어서, 이게 없으면 런을 접을 방법이 없다.
        /// 키보드로도 닿게 첫 칸의 위에 잇는다 — 첫 칸에서 위를 누르면 여기, 아래를 누르면 다시 첫 칸.
        /// 그 밖의 칸에서는 안 넘어온다(칸을 고르다 실수로 런을 접지 않게).
        /// </summary>
        private void DrawCornerButton()
        {
            string label = preview ? "다시 굴리기" : "마을로";
            var size = new Vector2(220f, UiTheme.ButtonHeight.Medium);
            Button b = UiKit.NewButton(mapRoot, "Btn_Corner", label, ButtonKind.Ghost, size);
            // 런 바 밑, 화면 왼쪽 여백에 맞춘다.
            UiKit.Place(b, new Vector2(0f, 1f), new Vector2(UiTheme.Space.Edge + size.x / 2f, -(RunBarUI.Height + 44f)), size);
            cornerButton = b;
            if (selectables.Count > 0)
            {
                b.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = selectables[0] };
                Navigation first = selectables[0].navigation;
                first.selectOnUp = b;
                selectables[0].navigation = first;
            }
            else
            {
                b.navigation = new Navigation { mode = Navigation.Mode.None };
            }

            if (preview) b.onClick.AddListener(() => StartPreview(Environment.TickCount));
            else b.onClick.AddListener(ReturnToLobby);
        }

        // ── 고르기 · 포커스 ─────────────────────────────

        private void Pick(MapNode node)
        {
            if (progress == null || !progress.CanSelect(node.Id)) return;

            Debug.Log($"[RunMap] 칸 선택 — {node}");
            onPick?.Invoke(node);
        }

        private void Select(GameObject go)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(go);
        }

        /// <summary>
        /// 선택이 바뀌면 테두리와 설명줄을 옮긴다. 마우스로 빈 곳을 눌러 선택이 풀리면 첫 칸으로 되돌린다 —
        /// 안 그러면 키보드가 잡을 칸이 없어 방향키가 먹통이 된다.
        /// </summary>
        private void Update()
        {
            if (EventSystem.current == null || selectables.Count == 0) return;

            // 편집창이 떠 있는 동안 지도는 키를 안 받는다. 선택을 비워 둬야 Enter가 뒤의 칸까지 눌러 전투로 가지 않는다.
            // 닫히면 아래 "선택 없음" 분기가 고르던 칸으로 되돌린다.
            if (GameplayModal.IsOpen)
            {
                if (EventSystem.current.currentSelectedGameObject != null)
                    EventSystem.current.SetSelectedGameObject(null);
                return;
            }

            GameObject selected = EventSystem.current.currentSelectedGameObject;

            // 상호작용 키 = 고른 칸 들어가기. 클릭 · Enter와 같은 길(onClick)로 들어간다.
            if (interact != null && interact.WasPressedThisFrame() && selected != null &&
                nodeOf.ContainsKey(selected) && selected.TryGetComponent(out Button picked) && picked.interactable)
            {
                picked.onClick.Invoke();
                return;
            }

            if (selected == null || !nodeOf.ContainsKey(selected))
            {
                if (selected == null)
                {
                    GameObject back = lastSelected != null && nodeOf.ContainsKey(lastSelected) ? lastSelected : selectables[0].gameObject;
                    lastSelected = null;   // 같은 칸으로 돌아와도 테두리를 다시 그리게
                    Select(back);
                }
                else if (cornerButton != null && selected == cornerButton.gameObject && selected != lastSelected)
                {
                    // 모서리 버튼에 올라왔다 — 칸 테두리는 걷는다. Enter · 클릭으로 누른다.
                    lastSelected = selected;
                    focus.gameObject.SetActive(false);
                }
                return;
            }

            if (selected == lastSelected) return;
            lastSelected = selected;

            MapNode node = nodeOf[selected];
            focus.gameObject.SetActive(true);
            focus.anchoredPosition = RunMapLayout.PositionOf(progress.Map, node);
        }

        // ── 색 ─────────────────────────────────────────

        private const float IconSize = 68f;

        private static readonly Dictionary<MapNodeKind, Sprite> iconCache = new Dictionary<MapNodeKind, Sprite>();

        /// <summary>Resources/MapIcons/map_*.png. 휴식은 그림이 아직 없어 null — 글자 칸으로 남는다.</summary>
        private static Sprite IconOf(MapNodeKind kind)
        {
            if (iconCache.TryGetValue(kind, out Sprite cached) && cached != null) return cached;

            string name;
            switch (kind)
            {
                case MapNodeKind.Battle: name = "map_battle"; break;
                case MapNodeKind.Elite:  name = "map_elite";  break;
                case MapNodeKind.Shop:   name = "map_shop";   break;
                case MapNodeKind.Event:  name = "map_event";  break;
                case MapNodeKind.Boss:   name = "map_boss";   break;
                default: return null;
            }

            Sprite sprite = Resources.Load<Sprite>("MapIcons/" + name);
            iconCache[kind] = sprite;
            return sprite;
        }

        private static Color KindColor(MapNodeKind kind)
        {
            switch (kind)
            {
                case MapNodeKind.Elite: return UiTheme.Map.Elite;
                case MapNodeKind.Rest:  return UiTheme.Map.Rest;
                case MapNodeKind.Shop:  return UiTheme.Map.Shop;
                case MapNodeKind.Event: return UiTheme.Map.Event;
                case MapNodeKind.Boss:  return UiTheme.Map.Boss;
                default:                return UiTheme.Map.Battle;
            }
        }

        private static Color NodeColor(MapNodeKind kind, MapNodeState state)
        {
            Color c = KindColor(kind);

            switch (state)
            {
                case MapNodeState.Selectable:
                case MapNodeState.Pending:
                    return c;
                case MapNodeState.Current:
                case MapNodeState.Visited:
                    return Color.Lerp(c, UiTheme.TextOff, 0.55f);
                case MapNodeState.Ahead:
                    return c.Shade(0.55f).WithAlpha(1f);
                default:
                    return c.Shade(0.3f).WithAlpha(0.6f);
            }
        }

        /// <summary>칸 테두리 색. 포커스(커서)는 따로 청록 띠가 뒤에서 내민다.</summary>
        public static Color RimColor(MapNodeState state)
        {
            switch (state)
            {
                case MapNodeState.Selectable: return UiTheme.Focus.WithAlpha(0.7f);
                case MapNodeState.Current:
                case MapNodeState.Visited:    return UiTheme.Gold.WithAlpha(0.8f);
                case MapNodeState.Pending:    return UiTheme.Rim;
                default:                      return UiTheme.Rim.WithAlpha(0.2f);
            }
        }

        private static Color EdgeColor(MapEdgeState state)
        {
            switch (state)
            {
                case MapEdgeState.Taken: return UiTheme.Gold;
                case MapEdgeState.Open:  return UiTheme.TextMain.WithAlpha(0.95f);
                case MapEdgeState.Ahead: return UiTheme.TextSub.WithAlpha(0.55f);
                default:                 return UiTheme.TextOff.WithAlpha(0.25f);
            }
        }
    }
}
