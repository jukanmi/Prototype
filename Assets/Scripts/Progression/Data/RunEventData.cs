// 이벤트 노드 하나 = 애셋 하나. 글 한 토막과 선택지 몇 개.
//
// 선택지의 결과는 <b>숫자 칸 셋</b>(골드 · 체력 · 스킬)과 스크롤 · 스킬 삭제 · 싸움 여부로만 표현한다. 결과를 코드로 짜게 두면
// 이벤트마다 스크립트가 하나씩 생긴다 — 지금 필요한 결과는 전부 이 칸들의 조합이다.

using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Prototype
{
    // ══ RunEventChoice ═══════════════════════════════════════════

    /// <summary>선택지 한 줄. 고르면 아래 보상이 한꺼번에 적용된다.</summary>
    [Serializable]
    public struct RunEventChoice
    {
        [Tooltip("버튼에 적히는 글.")]
        public string label;

        [Tooltip("골드 증감. 음수면 그만큼 가지고 있어야 고를 수 있다.")]
        public int goldDelta;

        [Tooltip("파티 전원의 체력 비율 증감. 0.2면 20% 회복, -0.1이면 10% 피해. 산 몸은 0으로 안 떨어진다.")]
        [Range(-1f, 1f)] public float hpDelta;

        [Tooltip("켜면 이 파티가 쓸 수 있는 스킬 중 하나를 무작위로 받는다.")]
        [FormerlySerializedAs("grantCard")]
        public bool grantSkill;

        [Tooltip("받는 스크롤. 버프칸에 떠 있다가 조건이 되면 저절로 쓰인다. 같은 것을 여러 번 넣으면 그만큼 받는다.")]
        public ScrollData[] scrolls;

        [Tooltip("켜면 보유 스킬 하나를 골라 지운다(UC16). 싸움이 아니면 고르다 취소했을 때 이 선택지는 없던 일이 된다.")]
        public bool removeSkill;

        [Tooltip("켜면 고른 뒤 이 이벤트의 NPC와 싸운다. 골드 · 체력 · 스킬은 이겼을 때 받는다.\n" +
                 "싸울 상대는 씬의 NodeSceneController(적으로 돌아설 NPC · 그 자리에 설 적)가 정한다.")]
        public bool fight;

        [Tooltip("고른 뒤 보여 줄 글. 비우면 결과 수치만 적는다.")]
        [TextArea] public string outcome;
    }

    // ══ RunEventData ═══════════════════════════════════════════

    [CreateAssetMenu(fileName = "Event_", menuName = "Prototype/이벤트", order = 30)]
    public class RunEventData : ScriptableObject
    {
        public string title = "";

        [TextArea(3, 8)] public string body = "";

        public RunEventChoice[] choices = new RunEventChoice[0];

        public int ChoiceCount => choices != null ? choices.Length : 0;
    }
}
