// 노드 보상의 계약 — 기획 "노드 종류 · 노드 보상" 중 아직 없는 보상 포기와 보스 보상. 구현도 호출부도 아직 없다.
// 끼울 자리: 보상을 정하는 ClearReward.Resolve와 노드별 수치를 드는 NodeReward.
using System;
using System.Collections.Generic;

namespace Prototype
{
    /// <summary>스킬 보상을 받지 않고 넘기는 규칙.</summary>
    public interface IRewardDecline
    {
        /// <summary>이 노드의 스킬 보상을 포기할 수 있는가.</summary>
        bool CanDecline(MapNodeKind kind);

        /// <summary>포기하면 대신 받는 골드. 클리어 골드와 별개로 더해진다. 기획 25.</summary>
        int DeclineGold(MapNodeKind kind);
    }

    /// <summary>
    /// 유물을 여러 개 보여 주고 하나를 고르게 하는 보상. 보스는 에픽 2개 중 하나다.
    /// 골드 50과 스킬 3개 중 하나는 <see cref="NodeReward"/>에 이미 칸이 있어 여기 없다.
    /// </summary>
    public interface IRelicChoiceReward
    {
        /// <summary>고를 유물을 뽑는다. 서로 겹치지 않고 이미 가진 유물도 뺀다. 고르는 보상이 없는 노드면 빈 목록.</summary>
        /// <param name="held">지금 가진 유물.</param>
        /// <param name="roll">0 이상 1 미만을 돌려주는 난수원.</param>
        IReadOnlyList<RelicData> RollChoices(MapNodeKind kind, IReadOnlyList<RelicData> held, Func<float> roll);
    }
}
