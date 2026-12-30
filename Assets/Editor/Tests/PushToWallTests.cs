using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 밀치기는 <b>무조건 벽으로</b> 간다.
    ///
    /// 예전에는 시전자 반대쪽(AwayFromCaster)이었다. 그래서 시전자가 어디 섰느냐에 따라
    /// 같은 카드가 적을 벽에 처박기도 하고 방 한복판으로 날려 아무 일도 안 일어나게도 했다.
    /// 밀치기의 존재 이유가 벽바운드 연계이므로 방향은 벽이 정한다.
    ///
    /// 방향 계산(<see cref="WallFinder"/>)만 본다.
    /// </summary>
    public class PushToWallTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawned.Count; i++)
                if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);

            spawned.Clear();
        }

        // ── 방향 계산 ────────────────────────────────────

        [Test]
        public void PushDirection_PointsAtTheNearerWall()
        {
            // 오른쪽 벽이 4, 왼쪽 벽이 12만큼 떨어져 있다.
            Wall(new Vector3(4f, 0f, 0f));
            Wall(new Vector3(-12f, 0f, 0f));

            LayerMask mask = ~0;
            Vector3 dir = WallFinder.PushDirection(Vector3.zero, mask, Vector3.left);

            Assert.That(dir.x, Is.GreaterThan(0.5f),
                        "가까운 쪽은 오른쪽 벽이다 — fallback(왼쪽)이 이기면 안 된다");
        }

        [Test]
        public void PushDirection_FallsBackWhenNoWall()
        {
            // 벽 레이어에 아무것도 없는 마스크. 레이가 잡을 게 없다.
            LayerMask empty = 0;
            Vector3 dir = WallFinder.PushDirection(Vector3.zero, empty, Vector3.left);

            Assert.That(dir, Is.EqualTo(Vector3.left).Using(Vec3Comparer),
                        "벽이 없으면 원래 방향(시전자 반대쪽)으로 떨어진다");
        }

        [Test]
        public void DistanceToWall_MatchesGeometry()
        {
            Wall(new Vector3(6f, 0f, 0f));

            float d = WallFinder.DistanceToWall(Vector3.zero, Vector3.right, ~0);

            // 벽 큐브의 반쪽(0.5)만큼 앞에서 맞는다.
            Assert.That(d, Is.EqualTo(5.5f).Within(0.6f));
        }

        [Test]
        public void ResolveDirection_TowardWall_UsesWallNotCaster()
        {
            Wall(new Vector3(5f, 0f, 0f));

            var hit = new HitData { mode = KnockbackMode.TowardWall, pushDistance = 2.5f };

            // 시전자가 대상의 오른쪽에 서 있다 — AwayFromCaster였다면 왼쪽(벽 반대)으로 밀린다.
            Vector3 casterPos = new Vector3(2f, 0f, 0f);
            Vector3 targetPos = Vector3.zero;

            Vector3 dir = hit.ResolveDirection(casterPos, Vector3.right, targetPos, ~0);

            Assert.That(dir.x, Is.GreaterThan(0.5f),
                        "시전자가 벽 쪽에 서 있어도 적은 벽으로 간다");
        }

        // ── 헬퍼 ─────────────────────────────────────────

        /// <summary>레이가 맞을 벽 한 장. 큐브 한 변이 1이라 표면은 중심에서 0.5 앞이다.</summary>
        private GameObject Wall(Vector3 position)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Wall";
            go.transform.position = position;
            go.transform.localScale = new Vector3(1f, 4f, 40f);
            spawned.Add(go);

            // 에디트모드에는 물리 스텝이 돌지 않는다. 방금 옮긴 콜라이더를 레이가 보려면 직접 맞춰 준다.
            UnityEngine.Physics.SyncTransforms();
            return go;
        }

        private static readonly IEqualityComparer<Vector3> Vec3Comparer = new ApproxVector3();

        private class ApproxVector3 : IEqualityComparer<Vector3>
        {
            public bool Equals(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 0.0001f;
            public int GetHashCode(Vector3 v) => v.GetHashCode();
        }
    }
}
