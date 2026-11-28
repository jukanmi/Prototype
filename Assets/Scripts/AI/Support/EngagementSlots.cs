using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 타겟 주변 대기 자리(교전 슬롯). 공격권이 없는 근접 적들이
    /// 한 점에 겹치지 않고 플레이어 좌우 대각선에 흩어져 서게 만든다.
    /// </summary>
    public static class EngagementSlots
    {
        private struct Claim
        {
            public Entity target;
            public int slotIndex;
        }

        // 좌(-X) 3칸, 우(+X) 3칸. (xSign, zOffset)
        private static readonly (float xSign, float zOffset)[] Layout =
        {
            (-1f,  0f),
            ( 1f,  0f),
            (-1f,  1.4f),
            ( 1f,  1.4f),
            (-1f, -1.4f),
            ( 1f, -1.4f),
        };

        private static readonly Dictionary<object, Claim> claims = new Dictionary<object, Claim>();
        private static readonly List<object> deadKeys = new List<object>();

        /// <summary>
        /// 호출자(holder)에게 타겟 주변의 빈 슬롯 월드 좌표를 돌려준다.
        /// 슬롯이 모두 찼거나 유효한 자리가 없으면 false.
        /// </summary>
        public static bool TryGetSlotPosition(
            Entity target,
            object holder,
            Vector3 selfPos,
            float ringDistance,
            LayerMask wallMask,
            out Vector3 slotWorldPos)
        {
            slotWorldPos = Vector3.zero;
            if (target == null || holder == null) return false;

            Prune();

            Vector3 targetPos = target.transform.position;

            // 이미 이 타겟의 슬롯을 쥐고 있고 벽에 막히지 않았으면 그대로 유지
            if (claims.TryGetValue(holder, out Claim existing) && existing.target == target)
            {
                Vector3 candidate = ComputeWorldPos(targetPos, existing.slotIndex, ringDistance);
                if (!IsBlockedByWall(targetPos, candidate, wallMask))
                {
                    slotWorldPos = candidate;
                    return true;
                }
                claims.Remove(holder);
            }

            // 타겟이 바뀌었으면 기존 슬롯 정리 후 가장 가까운 빈 슬롯 탐색
            claims.Remove(holder);

            int bestIndex = -1;
            float bestSqr = float.MaxValue;
            Vector3 bestPos = Vector3.zero;

            for (int i = 0; i < Layout.Length; i++)
            {
                if (IsOccupied(target, i)) continue;

                Vector3 candidate = ComputeWorldPos(targetPos, i, ringDistance);
                if (IsBlockedByWall(targetPos, candidate, wallMask)) continue;

                Vector3 diff = candidate - selfPos;
                diff.y = 0f;
                float sqr = diff.sqrMagnitude;
                if (sqr >= bestSqr) continue;

                bestSqr = sqr;
                bestIndex = i;
                bestPos = candidate;
            }

            if (bestIndex < 0) return false;

            claims[holder] = new Claim { target = target, slotIndex = bestIndex };
            slotWorldPos = bestPos;
            return true;
        }

        public static void Release(object holder)
        {
            if (holder != null) claims.Remove(holder);
        }

        public static void ClearAll() => claims.Clear();

        private static Vector3 ComputeWorldPos(Vector3 targetPos, int index, float ringDistance)
        {
            var (xSign, zOffset) = Layout[index];
            float xDist = Mathf.Approximately(zOffset, 0f) ? ringDistance : ringDistance * 0.9f;
            return new Vector3(targetPos.x + xSign * xDist, targetPos.y, targetPos.z + zOffset);
        }

        private static bool IsOccupied(Entity target, int slotIndex)
        {
            foreach (KeyValuePair<object, Claim> pair in claims)
            {
                if (pair.Value.target == target && pair.Value.slotIndex == slotIndex)
                    return true;
            }
            return false;
        }

        private static bool IsBlockedByWall(Vector3 targetPos, Vector3 slotPos, LayerMask wallMask)
        {
            Vector3 delta = slotPos - targetPos;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist <= 0.05f) return false;

            return WallFinder.DistanceToWall(targetPos, delta / dist, wallMask, dist) < dist;
        }

        private static void Prune()
        {
            if (claims.Count == 0) return;
            deadKeys.Clear();

            foreach (KeyValuePair<object, Claim> pair in claims)
            {
                bool deadHolder = pair.Key is Object uo && uo == null;
                bool deadTarget = pair.Value.target == null || !pair.Value.target.isActiveAndEnabled;
                if (deadHolder || deadTarget) deadKeys.Add(pair.Key);
            }

            for (int i = 0; i < deadKeys.Count; i++)
                claims.Remove(deadKeys[i]);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ClearAll();
    }
}
