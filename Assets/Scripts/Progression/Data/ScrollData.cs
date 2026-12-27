using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>스크롤이 저절로 쓰이는 순간. 직렬화된 정수가 밀리지 않게 항상 맨 뒤에 붙인다.</summary>
    public enum ScrollTrigger
    {
        /// <summary>전투가 시작될 때.</summary>
        BattleStart,

        /// <summary>강화 개체나 보스가 나타날 때.</summary>
        EliteSpawn,

        /// <summary>주인공이 쓰러지는 순간. 이때 쓰이는 스크롤은 주인공을 일으킨다(<see cref="PartyAssembler"/>).</summary>
        Death,

        /// <summary>주인공 체력이 <see cref="ScrollData.triggerValue"/> 이하일 때.</summary>
        LowHealth,

        /// <summary>상점 창을 처음 열 때.</summary>
        Shop,

        /// <summary>모닥불에서 쉴 때.</summary>
        Rest,
    }

    /// <summary>스크롤이 하는 일. 직렬화된 정수가 밀리지 않게 항상 맨 뒤에 붙인다.</summary>
    public enum ScrollStat
    {
        // ── 걸려 있는 동안 (비율, 0.3 = +30%)
        AttackPower,
        MoveSpeed,
        DashCooldown,

        /// <summary>총공격 게이지가 차는 속도. 1이면 두 배.</summary>
        GaugeCharge,

        /// <summary>평타 적중 때 동료 스킬이 나갈 확률. 1이면 두 배.</summary>
        SkillChance,

        /// <summary>강화 개체와 보스가 주는 피해. -0.3이면 30% 감소.</summary>
        EliteDamage,

        // ── 쓰는 순간 한 번
        /// <summary>최대 체력 대비 회복 비율.</summary>
        Heal,

        /// <summary>골드(개수).</summary>
        Gold = 8,   // 7은 지운 값이다. 뒤의 번호가 에셋에 저장돼 있어 당기지 않는다.

        /// <summary>주인공 최대 체력(양). 런이 끝날 때까지 간다.</summary>
        MaxHealth,

        // ── 걸려 있는 동안 (비율) — 위와 같은 종류지만 맨 뒤에 붙여야 해서 여기 있다
        /// <summary>평타 빠르기.</summary>
        AttackSpeed,

        /// <summary>모든 적의 걷기 속도. -0.3이면 30% 감속.</summary>
        EnemyMoveSpeed,

        /// <summary>모든 적의 공격 전조 속도. -0.3이면 30% 감속.</summary>
        EnemyWindupSpeed,

        /// <summary>맞은 피해 중 때린 적에게 되돌리는 비율. 1이면 받은 만큼 돌려준다.</summary>
        Thorns,

        /// <summary>되돌릴 때 미는 거리(양).</summary>
        ThornsPush,
    }

    /// <summary>스크롤 효과 한 줄.</summary>
    [Serializable]
    public struct ScrollEffect
    {
        public ScrollStat stat;

        [Tooltip("골드 · 최대 체력 · ThornsPush는 양, 나머지는 비율이다(0.3 = +30%).")]
        public float value;
    }

    /// <summary>
    /// 스크롤 하나. <b>에셋 1개 = 스크롤 1종.</b> 얻으면 버프칸에 떠서 기다리다가(<see cref="RunProgression.Scrolls"/>)
    /// <see cref="trigger"/>가 되면 저절로 하나 쓰인다. 손으로 쓰는 길은 없다.
    ///
    /// 만든 뒤 <see cref="ScrollCatalog"/>에 넣어야 무작위로 나온다.
    /// </summary>
    [CreateAssetMenu(fileName = "Scroll_", menuName = "Prototype/스크롤", order = 32)]
    public class ScrollData : ScriptableObject
    {
        [Header("표시")]
        public string scrollName;
        public Sprite icon;
        [TextArea] public string description;

        [Header("발동")]
        public ScrollTrigger trigger;

        [Tooltip("LowHealth만 쓴다 — 이 체력 비율 이하에서 쓰인다.")]
        [Range(0f, 1f)] public float triggerValue;

        [Header("효과")]
        [Tooltip("걸려 있는 시간(초). 0이면 그 전투가 끝날 때까지. 쓰는 순간 끝나는 효과에는 의미가 없다.")]
        [Min(0f)] public float duration;

        public List<ScrollEffect> effects = new List<ScrollEffect>();

        /// <summary>화면에 적을 이름. 비워 둔 에셋은 파일 이름으로 나온다.</summary>
        public string Label => string.IsNullOrEmpty(scrollName) ? name : scrollName;

        /// <summary>쓴 뒤에도 전투 동안 걸려 있는가. 아니면 쓰는 순간 끝난다.</summary>
        public bool Lingers => trigger == ScrollTrigger.BattleStart || trigger == ScrollTrigger.EliteSpawn;

        /// <summary>그 효과의 합. 없으면 0.</summary>
        public float Sum(ScrollStat stat)
        {
            float sum = 0f;
            foreach (ScrollEffect e in effects)
                if (e.stat == stat) sum += e.value;

            return sum;
        }
    }

    /// <summary>쓰여서 지금 효과가 도는 스크롤 하나.</summary>
    public sealed class ActiveScroll
    {
        public ScrollData Data { get; }

        /// <summary>남은 시간(초). 전투 끝까지 가는 것은 무한대다.</summary>
        public float Left { get; private set; }

        public bool IsTimed => !float.IsPositiveInfinity(Left);

        public ActiveScroll(ScrollData data)
        {
            Data = data;
            Left = data.duration > 0f ? data.duration : float.PositiveInfinity;
        }

        /// <summary>시간이 흐른다. 다 됐으면 참.</summary>
        public bool Tick(float dt) => (Left -= dt) <= 0f;
    }
}
