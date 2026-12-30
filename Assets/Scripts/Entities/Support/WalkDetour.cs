// 길을 막은 것을 돌아가는 길찾기. 막는 것이 전부 축에 나란한 사각형이라 NavMesh 없이 모서리만 따져도 최단 경로가 나온다.
// 막는 쪽(Stage의 방 기믹)과 걷는 쪽(Control의 적 AI)이 같이 쓰므로 둘의 아래층에 둔다.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>걷는 길을 막는 것. 장애물과 파괴물이 구현한다.</summary>
    public interface IWalkBlocker
    {
        /// <summary>막는 바닥(x = 월드 X, y = 월드 Z). 자리는 방 크기에 따라 바뀌므로 부를 때마다 잰다.</summary>
        Rect WalkArea { get; }
    }

    /// <summary>지금 길을 막고 있는 것들. 켜질 때 넣고 꺼지거나 부서질 때 뺀다.</summary>
    public static class WalkBlockers
    {
        private static readonly List<IWalkBlocker> All = new List<IWalkBlocker>();
        private static readonly List<Rect> Areas = new List<Rect>();

        /// <summary>몸을 세워 보는 높이. 바닥 콜라이더에 안 걸린다.</summary>
        private const float ProbeHeight = 0.7f;

        /// <summary>몸 콜라이더를 못 찾았을 때의 반지름. 프리팹 대부분이 이 값이다.</summary>
        public const float DefaultBodyRadius = 0.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        public static void Add(IWalkBlocker blocker)
        {
            if (blocker != null && !All.Contains(blocker)) All.Add(blocker);
        }

        public static void Remove(IWalkBlocker blocker) => All.Remove(blocker);

        /// <summary>
        /// <paramref name="goal"/>까지 가려면 지금 걸어야 할 방향. 막는 것이 없으면 곧장이다.
        /// 도착했으면 0벡터.
        /// </summary>
        public static Vector3 Direction(Vector3 from, Vector3 goal, float bodyRadius)
        {
            var a = new Vector2(from.x, from.z);
            var b = new Vector2(goal.x, goal.z);

            if (All.Count > 0)
            {
                ReadAreas();
                b = WalkDetourRules.NextPoint(a, b, bodyRadius, Areas, p => IsOpen(p, bodyRadius));
            }

            Vector2 to = b - a;
            return to.sqrMagnitude > 0.000001f ? new Vector3(to.x, 0f, to.y).normalized : Vector3.zero;
        }

        /// <summary>몸이 설 수 있는 가장 가까운 자리. 장애물 속에 자리를 잡아 끼는 것을 막는다. 높이는 그대로 둔다.</summary>
        public static Vector3 StandPoint(Vector3 point, float bodyRadius)
        {
            if (All.Count == 0) return point;

            ReadAreas();
            Vector2 p = WalkDetourRules.StandPoint(new Vector2(point.x, point.z), bodyRadius, Areas,
                                                   q => IsOpen(q, bodyRadius));
            return new Vector3(p.x, point.y, p.y);
        }

        /// <summary>벽에 닿는 콜라이더의 반지름. 맞는 판정(트리거)은 더 클 수 있어 섞으면 안 된다.</summary>
        public static float BodyRadiusOf(Component body)
        {
            float radius = 0f;
            foreach (CapsuleCollider capsule in body.GetComponentsInChildren<CapsuleCollider>(true))
                if (!capsule.isTrigger) radius = Mathf.Max(radius, capsule.radius);

            return radius > 0f ? radius : DefaultBodyRadius;
        }

        private static void ReadAreas()
        {
            Areas.Clear();
            foreach (IWalkBlocker blocker in All) Areas.Add(blocker.WalkArea);
        }

        /// <summary>방 벽은 사각형 목록에 없다. 벽에 파묻힌 자리를 고르지 않게 실제 콜라이더를 본다.</summary>
        private static bool IsOpen(Vector2 p, float bodyRadius)
            => !UnityEngine.Physics.CheckSphere(new Vector3(p.x, ProbeHeight, p.y), bodyRadius * 0.95f,
                                                LayerMask.GetMask("Wall"), QueryTriggerInteraction.Ignore);
    }

    /// <summary>
    /// 사각형들 사이의 최단 경로. 사각형을 피하는 최단 경로는 언제나 모서리에서만 꺾이므로,
    /// 몸 두께만큼 바깥으로 물린 모서리들을 잇는 것으로 충분하다. 순수 계산이다.
    /// </summary>
    public static class WalkDetourRules
    {
        /// <summary>모서리를 몸보다 이만큼 더 넓게 돈다. 딱 맞추면 스쳐서 걸린다.</summary>
        public const float CornerMargin = 0.1f;

        /// <summary>선분 검사에서 봐 주는 오차. 면을 따라 걷는 것까지 막힌 것으로 보면 꼼짝 못 한다.</summary>
        private const float Skin = 0.02f;

        /// <summary>이보다 가까운 경유점은 이미 지난 것으로 친다.</summary>
        private const float Reached = 0.05f;

        private static readonly List<Vector2> Nodes = new List<Vector2>();
        private static readonly List<float> Cost = new List<float>();
        private static readonly List<int> Previous = new List<int>();
        private static readonly List<bool> Settled = new List<bool>();

        /// <summary>
        /// 다음에 걸어갈 지점. 곧장 갈 수 있으면 <paramref name="goal"/> 그대로다.
        /// 길이 아예 없으면(통로를 다 막은 배치) 역시 <paramref name="goal"/>을 준다 — 막힌 데까지는 다가간다.
        /// </summary>
        /// <param name="isOpen">그 점에 몸이 설 수 있는가(방 벽). 없으면 어디든 선다.</param>
        public static Vector2 NextPoint(Vector2 from, Vector2 goal, float bodyRadius,
                                        IReadOnlyList<Rect> blockers, Func<Vector2, bool> isOpen = null)
        {
            if (blockers == null || blockers.Count == 0) return goal;

            // 상자 위로 뛴 대상을 쫓을 때다. 바짝 붙어 선 대상은 그대로 둔다 — 거기까지는 다가갈 수 있다.
            foreach (Rect area in blockers)
                if (Gap(area, goal) < 0f)
                {
                    goal = StandPoint(goal, bodyRadius, blockers, isOpen);
                    break;
                }

            if (IsClear(from, goal, bodyRadius, blockers)) return goal;

            Nodes.Clear();
            Cost.Clear();
            Previous.Clear();
            Settled.Clear();

            AddNode(from, 0f);
            AddNode(goal, float.PositiveInfinity);

            foreach (Rect area in blockers)
            {
                Rect wide = Inflate(area, bodyRadius + CornerMargin);
                AddCorner(new Vector2(wide.xMin, wide.yMin), bodyRadius, blockers, isOpen);
                AddCorner(new Vector2(wide.xMin, wide.yMax), bodyRadius, blockers, isOpen);
                AddCorner(new Vector2(wide.xMax, wide.yMin), bodyRadius, blockers, isOpen);
                AddCorner(new Vector2(wide.xMax, wide.yMax), bodyRadius, blockers, isOpen);
            }

            // 다익스트라. 기믹이 방에 몇 개뿐이라 우선순위 큐까지 갈 일이 없다.
            while (true)
            {
                int current = -1;
                for (int i = 0; i < Nodes.Count; i++)
                    if (!Settled[i] && !float.IsPositiveInfinity(Cost[i]) && (current < 0 || Cost[i] < Cost[current]))
                        current = i;

                if (current < 0) return goal;
                if (current == 1) break;

                Settled[current] = true;

                for (int i = 1; i < Nodes.Count; i++)
                {
                    if (Settled[i]) continue;

                    float through = Cost[current] + Vector2.Distance(Nodes[current], Nodes[i]);
                    if (through >= Cost[i] || !IsClear(Nodes[current], Nodes[i], bodyRadius, blockers)) continue;

                    Cost[i] = through;
                    Previous[i] = current;
                }
            }

            // 목표에서 거슬러 올라오며 아직 안 지난 것 중 가장 앞선 경유점을 고른다.
            Vector2 next = goal;
            for (int i = 1; i > 0; i = Previous[i])
                if (Vector2.Distance(from, Nodes[i]) > Reached) next = Nodes[i];

            return next;
        }

        /// <summary>
        /// 몸이 설 수 있는 가장 가까운 자리. 막는 것에 안 걸리면 받은 자리 그대로다.
        /// 근처에 설 데가 없으면 역시 그대로 준다.
        /// </summary>
        public static Vector2 StandPoint(Vector2 point, float bodyRadius, IReadOnlyList<Rect> blockers,
                                         Func<Vector2, bool> isOpen = null)
        {
            if (HasRoom(point, bodyRadius, blockers)) return point;

            Vector2 best = point;
            float bestDistance = float.PositiveInfinity;

            foreach (Rect area in blockers)
            {
                Rect wide = Inflate(area, bodyRadius + CornerMargin);
                float x = Mathf.Clamp(point.x, wide.xMin, wide.xMax);
                float y = Mathf.Clamp(point.y, wide.yMin, wide.yMax);

                Try(new Vector2(wide.xMin, y));
                Try(new Vector2(wide.xMax, y));
                Try(new Vector2(x, wide.yMin));
                Try(new Vector2(x, wide.yMax));
            }

            return best;

            void Try(Vector2 candidate)
            {
                float distance = Vector2.Distance(point, candidate);
                if (distance >= bestDistance || !HasRoom(candidate, bodyRadius, blockers)) return;
                if (isOpen != null && !isOpen(candidate)) return;

                best = candidate;
                bestDistance = distance;
            }
        }

        private static bool HasRoom(Vector2 point, float bodyRadius, IReadOnlyList<Rect> blockers)
        {
            foreach (Rect area in blockers)
                if (Gap(area, point) < bodyRadius) return false;

            return true;
        }

        /// <summary>몸을 가진 것이 이 선분을 따라 걸을 수 있는가.</summary>
        public static bool IsClear(Vector2 a, Vector2 b, float bodyRadius, IReadOnlyList<Rect> blockers)
        {
            foreach (Rect area in blockers)
            {
                // 이미 붙어 서 있으면 붙은 만큼만 넓힌다. 온전히 넓히면 출발점부터 막힌 것이 되어 빠져나올 길이 없다.
                float gap = Mathf.Min(bodyRadius, Mathf.Min(Gap(area, a), Gap(area, b)));
                if (gap < 0f) continue;   // 안에 들어가 있다(뛰어넘는 중). 나가는 길을 막지 않는다.

                if (Crosses(Inflate(area, gap - Skin), a, b)) return false;
            }

            return true;
        }

        private static void AddNode(Vector2 point, float cost)
        {
            Nodes.Add(point);
            Cost.Add(cost);
            Previous.Add(0);
            Settled.Add(false);
        }

        private static void AddCorner(Vector2 point, float bodyRadius, IReadOnlyList<Rect> blockers,
                                      Func<Vector2, bool> isOpen)
        {
            if (!HasRoom(point, bodyRadius, blockers)) return;
            if (isOpen != null && !isOpen(point)) return;

            AddNode(point, float.PositiveInfinity);
        }

        /// <summary>사각형까지의 간격. 안에 있으면 음수다.</summary>
        private static float Gap(Rect area, Vector2 p)
            => Mathf.Max(Mathf.Max(area.xMin - p.x, p.x - area.xMax), Mathf.Max(area.yMin - p.y, p.y - area.yMax));

        private static Rect Inflate(Rect area, float by)
            => Rect.MinMaxRect(area.xMin - by, area.yMin - by, area.xMax + by, area.yMax + by);

        /// <summary>선분이 사각형을 지나는가(축별로 잘라 남는 구간이 있는지 본다).</summary>
        private static bool Crosses(Rect area, Vector2 a, Vector2 b)
        {
            float enter = 0f, exit = 1f;
            Vector2 d = b - a;

            return Clip(a.x, d.x, area.xMin, area.xMax, ref enter, ref exit)
                && Clip(a.y, d.y, area.yMin, area.yMax, ref enter, ref exit)
                && enter < exit;
        }

        private static bool Clip(float start, float delta, float min, float max, ref float enter, ref float exit)
        {
            if (Mathf.Abs(delta) < 0.00001f) return start > min && start < max;

            float t0 = (min - start) / delta;
            float t1 = (max - start) / delta;
            if (t0 > t1) (t0, t1) = (t1, t0);

            enter = Mathf.Max(enter, t0);
            exit = Mathf.Min(exit, t1);
            return enter < exit;
        }
    }
}
