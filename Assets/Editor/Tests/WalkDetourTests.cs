using System;
using System.Collections.Generic;
using NUnit.Framework;
using Prototype;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>길을 막은 것을 돌아가는가. 실제로 걷듯이 조금씩 옮기며 끝까지 가 본다.</summary>
    public class WalkDetourTests
    {
        private const float Body = 0.5f;
        private const float Step = 0.1f;

        private static Rect Box(float x, float z, float w, float d) => new Rect(x - w * 0.5f, z - d * 0.5f, w, d);

        /// <summary>방 깊이 ±3에서 몸이 설 수 있는 곳.</summary>
        private static bool InRoom(Vector2 p) => Mathf.Abs(p.y) <= 3f - Body;

        /// <summary>목표에 닿을 때까지 걷고 걸은 거리를 돌려준다. 못 닿으면 실패.</summary>
        private static float Walk(Vector2 from, Vector2 goal, List<Rect> blockers, Func<Vector2, bool> isOpen = null)
        {
            Vector2 at = from;
            for (int i = 0; i < 500; i++)
            {
                if (Vector2.Distance(at, goal) <= Step) return i * Step;

                at = Vector2.MoveTowards(at, WalkDetourRules.NextPoint(at, goal, Body, blockers, isOpen), Step);

                foreach (Rect r in blockers)
                    Assert.That(r.Contains(at), Is.False, $"{at}에서 {r}을 뚫고 지나간다");
            }

            Assert.Fail($"{from}에서 {goal}까지 못 갔다. 멈춘 곳 {at}");
            return 0f;
        }

        [Test]
        public void ClearPath_GoesStraight()
        {
            var goal = new Vector2(4f, 0f);
            var aside = new List<Rect> { Box(0f, 2f, 1f, 1f) };

            Assert.That(WalkDetourRules.NextPoint(new Vector2(-4f, 0f), goal, Body, new List<Rect>()), Is.EqualTo(goal));
            Assert.That(WalkDetourRules.NextPoint(new Vector2(-4f, 0f), goal, Body, aside), Is.EqualTo(goal));
        }

        [Test]
        public void Blocked_WalksAround_WithoutWandering()
        {
            float walked = Walk(new Vector2(-4f, 0f), new Vector2(4f, 0f), new List<Rect> { Box(0f, 0f, 1f, 2f) });
            Assert.That(walked, Is.LessThan(9.5f), "직선 8에 비해 너무 돌아간다");
        }

        /// <summary>가까운 쪽 틈이 벽에 막혔으면 먼 쪽으로 돈다.</summary>
        [Test]
        public void NarrowSideAgainstWall_TakesTheOtherSide()
        {
            var blockers = new List<Rect> { Box(0f, 1.2f, 1f, 2.8f) };   // 위 틈 0.4, 아래 틈 2.8
            Vector2 next = WalkDetourRules.NextPoint(new Vector2(-3f, 1.6f), new Vector2(3f, 1.6f), Body, blockers, InRoom);

            Assert.That(next.y, Is.LessThan(-0.2f));
            Walk(new Vector2(-3f, 1.6f), new Vector2(3f, 1.6f), blockers, InRoom);
        }

        /// <summary>맞고 밀려 장애물에 딱 붙은 자리에서도 빠져나온다.</summary>
        [Test]
        public void HuggingTheObstacle_StillEscapes()
        {
            var blockers = new List<Rect> { Box(0f, 0f, 1f, 2f) };
            Walk(new Vector2(-1f, 0f), new Vector2(1f, 0f), blockers);
            Walk(new Vector2(-0.9f, 0.9f), new Vector2(0.9f, -0.9f), blockers);
        }

        /// <summary>몸이 못 지나가는 틈으로 들어가지 않는다.</summary>
        [Test]
        public void GapNarrowerThanBody_IsNotAPath()
        {
            var blockers = new List<Rect> { Box(0f, 1f, 1f, 1.4f), Box(0f, -1f, 1f, 1.4f) };   // 사이 틈 0.6
            Vector2 next = WalkDetourRules.NextPoint(new Vector2(-3f, 0f), new Vector2(3f, 0f), Body, blockers);

            Assert.That(Mathf.Abs(next.y), Is.GreaterThan(1.7f));
            Walk(new Vector2(-3f, 0f), new Vector2(3f, 0f), blockers);
        }

        [Test]
        public void TwoStaggeredBlocks_AreBothPassed()
            => Walk(new Vector2(-4f, 0f), new Vector2(4f, 0f),
                    new List<Rect> { Box(-1.5f, 1f, 1f, 3.6f), Box(1.5f, -1f, 1f, 3.6f) }, InRoom);

        /// <summary>설 자리가 장애물 속이면 가까운 바깥으로, 그쪽이 벽이면 다른 쪽으로 뺀다.</summary>
        [Test]
        public void StandPoint_LeavesTheObstacle_ButNotIntoAWall()
        {
            var one = new List<Rect> { Box(0f, 1.8f, 2f, 1f) };   // 위 틈 0.7 — 못 선다
            var inside = new Vector2(0f, 2.2f);

            Vector2 up = WalkDetourRules.StandPoint(inside, Body, one);
            Assert.That(up.y, Is.EqualTo(2.9f).Within(0.001f));

            Vector2 stand = WalkDetourRules.StandPoint(inside, Body, one, InRoom);
            Assert.That(InRoom(stand), Is.True);
            Assert.That(WalkDetourRules.StandPoint(stand, Body, one, InRoom), Is.EqualTo(stand), "뺀 자리가 또 막혔다");

            var free = new Vector2(3f, 0f);
            Assert.That(WalkDetourRules.StandPoint(free, Body, one, InRoom), Is.EqualTo(free));
        }

        /// <summary>통로가 다 막혔으면 제자리에 굳지 않고 막힌 데까지 다가간다.</summary>
        [Test]
        public void NoWayAround_HeadsStraight()
        {
            var goal = new Vector2(4f, 0f);
            var wall = new List<Rect> { Box(0f, 0f, 1f, 6f) };
            Assert.That(WalkDetourRules.NextPoint(new Vector2(-4f, 0f), goal, Body, wall, InRoom), Is.EqualTo(goal));
        }
    }
}
