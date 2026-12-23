using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 버프 스크롤 하나. <b>에셋 1개 = 스크롤 1종.</b> 가지고 다니지 않는다 — 얻는 즉시 쓰여(<see cref="RunProgression.UseBuffScroll"/>)
    /// 정해진 노드 수 동안 파티 전원의 기본 스탯을 올린다.
    ///
    /// 가지고 있다가 사망할 때 쓰이는 부활 스크롤은 다른 것이다(<see cref="RunProgression.ReviveScrolls"/>).
    /// </summary>
    [CreateAssetMenu(fileName = "BuffScroll_", menuName = "Prototype/버프 스크롤", order = 32)]
    public class BuffScrollData : ScriptableObject
    {
        [Header("표시")]
        public string scrollName;
        public Sprite icon;
        [TextArea] public string description;

        [Header("효과")]
        [Tooltip("얻은 칸을 뺀, 다음 몇 칸 동안 가는가. 비전투 칸도 한 칸으로 센다.")]
        [Min(1)] public int nodes = 1;

        [Tooltip("유물과 같은 표기 — 기본값 대비 비율이고, 유물 · 다른 버프와 더한다.")]
        public List<RelicBonus> bonuses = new List<RelicBonus>();

        /// <summary>화면에 적을 이름. 비워 둔 에셋은 파일 이름으로 나온다.</summary>
        public string Label => string.IsNullOrEmpty(scrollName) ? name : scrollName;
    }

    /// <summary>지금 걸려 있는 버프 하나.</summary>
    public sealed class ActiveBuff
    {
        public BuffScrollData Data { get; }

        /// <summary>끝나기까지 완료해야 할 칸 수. 얻은 칸도 포함하므로 처음에는 <see cref="BuffScrollData.nodes"/>보다 1 크다.</summary>
        public int NodesLeft { get; private set; }

        /// <summary>전투 시작 유물이 건 것. 스크롤에 적힌 칸 수와 상관없이 그 전투에서만 간다.</summary>
        public bool BattleOnly { get; }

        public ActiveBuff(BuffScrollData data, bool battleOnly = false)
        {
            Data = data;
            BattleOnly = battleOnly;
            NodesLeft = battleOnly ? 1 : Mathf.Max(1, data.nodes) + 1;
        }

        /// <summary>칸 하나가 끝났다. 버프도 끝났으면 참.</summary>
        public bool PassNode() => --NodesLeft <= 0;
    }
}
