using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 타격을 <b>없던 일로</b> 만드는 시간 창 넷 — 대시 패링 창, 패링 성공 무적, 부활 무적, 피격 무적.
    ///
    /// <see cref="Combat"/>이 소유한다. 여기는 "지금 열려 있나"와 "앞에서 왔나"만 안다.
    /// 흘려 낸 뒤의 반격 · 로그 · 이벤트는 Combat 몫이다.
    /// </summary>
    public sealed class DefenseWindows
    {
        private readonly float parryWindow;
        private readonly float parryAngle;
        private readonly float parrySuccessInvuln;

        /// <summary>패링 판정이 열려 있는 남은 시간. 대시가 연다.</summary>
        private float parryTimer;

        /// <summary>패링 성공으로 얻은 무적의 남은 시간. 이 구간은 방향을 보지 않는다.</summary>
        private float parryInvulnTimer;

        /// <summary>부활 직후 무적의 남은 시간. 패링 무적과 달리 반격하지 않는다.</summary>
        private float reviveInvulnTimer;

        /// <summary>맞은 뒤 이어지는 무적의 남은 시간. 아군만 연다 — 여는 조건은 <see cref="Combat.Hit"/>가 본다.</summary>
        private float hitInvulnTimer;

        public DefenseWindows(float parryWindow, float parryAngle, float parrySuccessInvuln)
        {
            this.parryWindow = parryWindow;
            this.parryAngle = parryAngle;
            this.parrySuccessInvuln = parrySuccessInvuln;
        }

        public bool IsParrying => parryTimer > 0f;
        public bool IsParryInvulnerable => parryInvulnTimer > 0f;
        public bool IsReviveInvulnerable => reviveInvulnTimer > 0f;
        public bool IsHitInvulnerable => hitInvulnTimer > 0f;

        public float ParryWindow => parryWindow;
        public float ParryInvulnRemaining => Mathf.Max(0f, parryInvulnTimer);
        public float ParryInvulnDuration => parrySuccessInvuln;
        public float HitInvulnRemaining => Mathf.Max(0f, hitInvulnTimer);

        public void Tick(float dt)
        {
            if (parryTimer > 0f) parryTimer -= dt;
            if (parryInvulnTimer > 0f) parryInvulnTimer -= dt;
            if (reviveInvulnTimer > 0f) reviveInvulnTimer -= dt;
            if (hitInvulnTimer > 0f) hitInvulnTimer -= dt;
        }

        /// <summary>대시가 패링 창을 연다.</summary>
        public void OpenParry() => parryTimer = parryWindow;

        /// <summary>부활이 무적을 연다.</summary>
        public void OpenReviveInvuln(float seconds) => reviveInvulnTimer = Mathf.Max(0f, seconds);

        /// <summary>들어간 타격이 무적을 연다.</summary>
        public void OpenHitInvuln(float seconds) => hitInvulnTimer = Mathf.Max(0f, seconds);

        /// <summary>
        /// 패링 창이 열려 있고 타격이 전방 부채꼴에서 왔으면 막는다.
        /// 막으면 창을 닫고 무적으로 갈아탄다 — 반격이 돌아와도 두 번 성립하지 않는다.
        /// </summary>
        public bool TryParry(Vector3 facing, Vector3 toAttacker)
        {
            if (!IsParrying) return false;
            if (!CombatStateRules.IsFrontal(facing, toAttacker, parryAngle)) return false;

            parryTimer = 0f;
            parryInvulnTimer = parrySuccessInvuln;
            return true;
        }

        /// <summary>전부 닫는다. 필드에서 빠지는 몸(<see cref="Combat.ClearHitStun"/>)이 쓴다.</summary>
        public void Clear()
        {
            parryTimer = 0f;
            parryInvulnTimer = 0f;
            reviveInvulnTimer = 0f;
            hitInvulnTimer = 0f;
        }
    }
}
