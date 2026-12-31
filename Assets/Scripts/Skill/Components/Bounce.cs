using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 스킬이 예약한 바운드. 밀려난 적이 벽에 닿거나 꽂힌 적이 바닥에 닿는 <b>그 순간에</b> 한 번 더 맞는다.
    /// 처음 걸릴 때 몸에 붙고, 이후로는 재사용한다.
    ///
    /// 벽에 튕기는 것 자체는 <see cref="Combat"/>이 이미 한다. 여기는 스킬마다 다른 추가 피해와 반동 높이를 얹는다.
    /// </summary>
    public class Bounce : MonoBehaviour
    {
        private enum Waiting { None, Wall, Floor }

        private Combat body;
        private Combat attacker;
        private HitData hit;
        private Waiting waiting;
        private Vector3 pushDir;
        private Vector3? touched;   // 이번 스텝에 닿은 벽의 법선

        /// <summary>튕기기를 기다리는 중인지.</summary>
        public bool IsWaiting => waiting != Waiting.None;

        public static bool IsAirborne(Combat c)
            => c != null && c.Physics != null && c.Physics.PhysicsState == PhysicsState.Aerial;

        /// <summary>
        /// 방금 <paramref name="direction"/>으로 민 적이 벽에 닿으면 <paramref name="onWall"/>을 먹인다.
        /// 밀리지 않은 적(강인도 · 빙결)에게는 걸리지 않는다.
        /// </summary>
        public static void AtWall(Combat target, Combat attacker, Vector3 direction, in HitData onWall)
        {
            if (target == null || target.IsDead || target.CombatState != CombatState.Knockback) return;
            Arm(target, attacker, in onWall, Waiting.Wall).pushDir = direction;
        }

        /// <summary>방금 내리꽂은 적이 바닥에 닿으면 <paramref name="onFloor"/>를 먹인다. 안 꽂힌 적에게는 걸리지 않는다.</summary>
        public static void AtFloor(Combat target, Combat attacker, in HitData onFloor)
        {
            if (target == null || target.IsDead || target.CombatState != CombatState.AerialHit || !IsAirborne(target)) return;
            Arm(target, attacker, in onFloor, Waiting.Floor);
        }

        private static Bounce Arm(Combat target, Combat attacker, in HitData hit, Waiting waiting)
        {
            if (!target.TryGetComponent(out Bounce b)) b = target.gameObject.AddComponent<Bounce>();
            b.Cancel();
            b.body = target;
            b.attacker = attacker;
            b.hit = hit;
            b.waiting = waiting;

            // 벽은 닿는 순간(OnWallHit)이 아니라 닿아 있는 동안을 본다. 이미 벽에 붙어 있던 적은 새로 닿지 않는다.
            if (waiting == Waiting.Wall) target.Physics.OnTouching += b.OnTouching;
            else target.Physics.OnLand += b.HitFloor;
            return b;
        }

        private void OnTouching(Collider other, Vector3 normal)
        {
            if ((body.Physics.WallMask.value & (1 << other.gameObject.layer)) == 0) return;
            if (Vector3.Dot(normal, pushDir) > -0.5f) return;   // 옆으로 스친 벽
            touched = normal;
        }

        /// <summary>Combat이 자기 벽 반사를 끝낸 다음 스텝에 먹인다. 먼저 먹이면 그 반사가 높이를 덮는다.</summary>
        private void FixedUpdate()
        {
            if (waiting != Waiting.Wall) return;

            if (touched.HasValue) HitWall(touched.Value);
            else if (body.CombatState != CombatState.Knockback) Cancel();   // 벽까지 못 가고 멈췄다
        }

        /// <summary>public인 이유는 에디트모드 테스트가 물리 없이 직접 부르기 위해서다.</summary>
        public void HitWall(Vector3 normal)
        {
            if (waiting != Waiting.Wall) return;

            Vector3 at = body.Physics.GroundPosition;
            Strike(at - normal);
            BattleVfxSink.Current?.WallBounce(new Vector3(at.x, 0f, at.z), 0.5f, normal, 1f);
        }

        /// <summary>public인 이유는 <see cref="HitWall"/>과 같다.</summary>
        public void HitFloor()
        {
            if (waiting != Waiting.Floor) return;
            Strike(body.Physics.GroundPosition);
        }

        private void Strike(Vector3 origin)
        {
            HitData once = hit.WithOrigin(origin);
            Combat target = body, from = attacker;
            Cancel();   // 맞는 도중 다시 불려도 한 번만

            // 올라가던 속도를 지워야 적어 둔 반동 높이가 그대로 나온다. 바닥에 있으면 아무 일도 없다.
            target.Physics.AddSlam(0.01f);

            // Attack이 아니라 Hit이다. 새로 때린 게 아니라 같은 타격의 뒤끝이라 적중 수와 게이지를 또 올리지 않는다.
            target.Hit(in once, from);
        }

        private void OnDisable() => Cancel();

        private void Cancel()
        {
            if (body != null && body.Physics != null)
            {
                body.Physics.OnTouching -= OnTouching;
                body.Physics.OnLand -= HitFloor;
            }
            waiting = Waiting.None;
            touched = null;
        }
    }
}
