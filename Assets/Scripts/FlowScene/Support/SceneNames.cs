namespace Prototype
{
    /// <summary>
    /// 씬 이름 상수. 문자열 하드코딩으로 인한 오타를 막는다.
    /// <c>LoadScene</c>은 이름으로 찾으므로 경로가 아니라 파일명만 적는다.
    /// </summary>
    public static class SceneNames
    {
        public const string MainMenu = "MainMenu";

        /// <summary>
        /// 마을 — 런과 런 사이에 머무는 곳. <c>Stage_Training</c>을 복제해 걸어다니는 몸과 허수아비를 물려받았다.
        /// 파일은 <c>Assets/Scenes/Lobby.unity</c>.
        /// </summary>
        public const string Lobby = "Lobby";

        /// <summary>
        /// 튜토리얼 4씬. 메인화면 [튜토리얼]이 1번을 열고, 각 씬의 <c>BattleSceneController.tutorialNextScene</c>이
        /// 다음을 정한다(4번은 MainMenu). 파일은 <c>Assets/Scenes/Tutorial/</c>. 씬을 굽던 빌더는 다 굽고 지웠다 — 대사는 씬의 NPC가 들고 있다.
        /// </summary>
        public static readonly string[] Tutorials = { "Tutorial_01", "Tutorial_02", "Tutorial_03", "Tutorial_04" };

        /// <summary>
        /// 본편 지도의 첫 칸과 마지막 칸(보스). 보스 방에는 보스가 씬에 놓여 있고 웨이브가 없다.
        ///
        /// 나머지 본편 스테이지(<c>Stage_01</c>~<c>Stage_05</c>)의 씬에는 적이 <b>하나도 없다</b> —
        /// 웨이브 방은 <see cref="Prototype.StageDirector"/>가, 아레나 방은
        /// <see cref="Prototype.StageRunner"/>가 표를 읽어 그때그때 소환한다.
        /// 그래서 배치를 고칠 때 씬을 열 필요가 없다.
        ///
        /// <c>Stage_02</c>와 <c>Stage_05</c>는 성격이 다르다 —
        /// <b>아레나 2개와 그 사이를 잇는 통로</b>로 이뤄진 스크롤 스테이지다.
        /// 나머지는 방 하나짜리 웨이브 스테이지다.
        ///
        /// 번호는 파일명과 같은 두 자리다 — 한 자리로 두면 Stage_1 과 Stage_10 이 목록에서 섞인다.
        /// </summary>
        public const string Stage01 = "Stage_01";
        public const string StageBoss = "Stage_Boss";

        /// <summary>
        /// 1스테이지 기획서의 노드 전용 씬. 이름은 기획서의 노드 ID 그대로다.
        /// N01 = 1층 고정 칸. 아레나 → 통로 → 아레나, 웨이브 애셋은 <c>Assets/Data/Nodes/</c>.
        /// </summary>
        public const string NodeN01 = "S01_N01";

        /// <summary>N02 = 2층 두 갈래. A는 아레나 → 통로 → 아레나, B는 아레나 하나에 강화 고블린이 나온다.</summary>
        public const string NodeN02A = "S01_N02A";
        public const string NodeN02B = "S01_N02B";

        /// <summary>N03 = 3층 두 갈래. 둘 다 아레나 → 통로 → 아레나고, 폭탄광이 처음 나온다.</summary>
        public const string NodeN03A = "S01_N03A";
        public const string NodeN03B = "S01_N03B";

        /// <summary>N04 = 4층의 전투 칸. 웨이브 3개에 사냥개가 처음 나온다. 같은 층의 다른 갈래는 이벤트 칸이다.</summary>
        public const string NodeN04 = "S01_N04";

        /// <summary>N05 = 5층 두 갈래. 일반(통로 매복 · 재생성)과 정예.</summary>
        public const string NodeN05 = "S01_N05";
        public const string NodeN05Elite = "S01_N05E";

        /// <summary>
        /// 런 지도. 전투를 이기면 여기로 돌아와 다음 칸을 고른다.
        /// 이 씬만 단독으로 실행하면 미리보기로 돈다. 파일은 <c>Assets/Scenes/RunMap.unity</c>.
        /// </summary>
        public const string RunMap = "RunMap";

        /// <summary>
        /// 비전투 칸. 지휘자는 <see cref="Prototype.NodeSceneController"/>다. 전부 마을처럼 걸어다니는 방이고,
        /// 전투처럼 오른쪽 벽으로 걸어가면 끝난다. 파일은 <c>Assets/Scenes/Node/</c> 아래에 있다.
        ///
        /// 이벤트 칸은 전투 칸처럼 내용물이 여러 벌이다 — 선택지(<see cref="NodeEvent"/>) ·
        /// NPC와 싸움(<see cref="NodeEventFight"/>) · 모닥불(<see cref="NodeEventCamp"/>, 옛 휴식 칸).
        /// </summary>
        public const string NodeShop       = "Node_Shop";
        public const string NodeEvent      = "Node_Event";
        public const string NodeEventFight = "Node_Event_Fight";
        public const string NodeEventCamp  = "Node_Event_Camp";
    }
}
