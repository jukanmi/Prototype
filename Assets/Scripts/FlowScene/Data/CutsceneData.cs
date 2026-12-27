using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>컷신이 나오는 때. 값이 에셋에 숫자로 저장된다 — 순서를 바꾸지 않는다.</summary>
    public enum CutsceneMoment
    {
        [InspectorName("런 시작 (지도가 처음 뜰 때)")] RunStart = 0,
        [InspectorName("노드 입장 (전투 · 상점 · 이벤트)")] NodeEnter = 1,
        [InspectorName("전투 승리 (보상 전)")] NodeClear = 2,
    }

    /// <summary>
    /// 컷신 한 편 — 그림과 대사를 한 장씩 넘긴다. <b><c>Assets/Data/Resources/Cutscenes/</c>에 두기만 하면 등록된다.</b>
    /// 에셋 이름이 "봤는지"를 저장하는 열쇠다 — 이름을 바꾸면 안 본 컷신이 된다.
    /// </summary>
    [CreateAssetMenu(menuName = "Prototype/Cutscene", fileName = "Cutscene_")]
    public class CutsceneData : ScriptableObject
    {
        [Serializable]
        public class Page
        {
            [Tooltip("말하는 사람. 비우면 이름 없는 해설이다.")]
            public string speaker;

            [Tooltip("글. 색 태그(<color> 등)는 한 글자씩 나오는 동안 깨져 보이므로 쓰지 않는다.")]
            [TextArea(2, 4)] public string text;

            [Tooltip("화면을 채우는 그림. 비우면 앞 장의 그림이 이어지고, 앞에도 없으면 게임 화면이 그대로 보인다.")]
            public Sprite picture;

            [Tooltip("글 상자 위에 세울 인물 그림. 비우면 없다.")]
            public Sprite portrait;

            [Tooltip("인물을 오른쪽에 세운다.")]
            public bool portraitOnRight;
        }

        [Tooltip("끄면 안 나온다.")]
        public bool use = true;

        [Header("언제")]
        public CutsceneMoment moment;

        [Tooltip("몇 층에서. 0이면 모든 층. 런 시작에는 안 쓴다.")]
        [Min(0)] public int floor;

        [Tooltip("켜면 아래 종류의 노드에서만 나온다. 런 시작에는 안 쓴다.")]
        public bool onlyKind;
        public MapNodeKind kind = MapNodeKind.Boss;

        [Tooltip("켜면 매 런마다 나온다(한 런에 한 번). 끄면 처음 한 번만 나온다.")]
        public bool everyRun;

        [Tooltip("같은 때에 여럿이면 작은 것부터 이어서 나온다.")]
        public int order;

        [Header("내용")]
        public List<Page> pages = new List<Page>();

        [ContextMenu("지금 보기 (플레이 중에만)")]
        private void Preview()
        {
            if (Application.isPlaying) CutsceneScreen.Show(new[] { this }, null);
            else Debug.LogWarning("[Cutscene] 플레이 중에만 볼 수 있다.");
        }
    }

    // ══ CutsceneRules ═══════════════════════════════════════════

    /// <summary>어떤 컷신을 낼지와 글자가 나오는 규칙. 순수 함수다.</summary>
    public static class CutsceneRules
    {
        /// <param name="floor">1부터 세는 층.</param>
        public static bool Matches(CutsceneData c, CutsceneMoment moment, int floor, MapNodeKind kind)
        {
            if (c == null || !c.use || c.moment != moment || c.pages.Count == 0) return false;
            if (moment == CutsceneMoment.RunStart) return true;
            return (c.floor == 0 || c.floor == floor) && (!c.onlyKind || c.kind == kind);
        }

        /// <summary>지금 낼 컷신을 순서대로. 이번 런에 봤거나, 처음 한 번만인데 전에 본 것은 빠진다.</summary>
        public static List<CutsceneData> Pick(IEnumerable<CutsceneData> all, CutsceneMoment moment, int floor, MapNodeKind kind,
                                              Predicate<string> seenThisRun, Predicate<string> seenEver)
        {
            var picked = new List<CutsceneData>();
            foreach (CutsceneData c in all)
                if (Matches(c, moment, floor, kind) && !seenThisRun(c.name) && (c.everyRun || !seenEver(c.name)))
                    picked.Add(c);

            picked.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.name, b.name));
            return picked;
        }

        /// <summary>
        /// 앞의 <paramref name="count"/>글자만 보이게. 나머지는 지우지 않고 투명하게 둔다 —
        /// 잘라 내면 줄 끝의 낱말이 나오다 말고 다음 줄로 튄다.
        /// </summary>
        public static string Reveal(string text, int count)
        {
            if (string.IsNullOrEmpty(text) || count >= text.Length) return text ?? "";
            count = Mathf.Max(0, count);
            return $"{text.Substring(0, count)}<color=#00000000>{text.Substring(count)}</color>";
        }
    }

    // ══ Cutscenes ═══════════════════════════════════════════

    /// <summary>씬 지휘자가 부르는 한 줄. 낼 컷신이 없으면 아무 일 없이 다음으로 넘어간다.</summary>
    public static class Cutscenes
    {
        /// <summary><c>Assets/Data/Resources/</c> 아래 이 폴더의 것을 전부 읽는다.</summary>
        public const string ResourceFolder = "Cutscenes";

        /// <param name="node">들어가 있는 칸. 런 시작이면 없다. 칸이 없으면(튜토리얼 · 씬 단독 실행) 칸 컷신은 안 나온다.</param>
        /// <param name="onDone">다 보거나 건너뛴 뒤. 낼 것이 없으면 바로 부른다.</param>
        public static void Play(CutsceneMoment moment, MapNode node = null, Action onDone = null)
        {
            if (CutsceneScreen.IsOpen || (moment != CutsceneMoment.RunStart && node == null))
            {
                onDone?.Invoke();
                return;
            }

            RunProgression run = RunProgression.Current;
            MetaProgression meta = MetaProgression.Current;
            List<CutsceneData> picked = CutsceneRules.Pick(
                Resources.LoadAll<CutsceneData>(ResourceFolder), moment,
                node != null ? node.Floor + 1 : 0, node != null ? node.Kind : default,
                run.SawCutscene, meta.SawCutscene);

            if (picked.Count == 0)
            {
                onDone?.Invoke();
                return;
            }

            CutsceneScreen.Show(picked, () =>
            {
                foreach (CutsceneData c in picked)
                {
                    run.MarkCutscene(c.name);
                    if (!c.everyRun) meta.MarkCutscene(c.name);
                }
                onDone?.Invoke();
            });
        }
    }
}
