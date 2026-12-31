using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 보통 적의 판단. 근접 · 원거리 · 돌진이 <b>이 하나</b>를 쓰고, 차이는 적 데이터의 수치가 만든다.
    /// <list type="bullet">
    /// <item><c>preferredMinRange</c> &gt; 0 — 너무 붙으면 물러난다(원거리 · 사냥개).</item>
    /// <item><c>specialRange</c> &gt; 0 — 그 거리 안이면 특수 행동을 쓴다(돌진).</item>
    /// <item>둘 다 0 — 붙어서 평타만 친다(근접).</item>
    /// </list>
    /// 예전에는 이 셋이 브레인 클래스 셋이었는데, 차이가 위 두 수치의 0 여부뿐이라 합쳤다.
    /// 무상태 — 타이머와 타겟은 EnemyControl이 들고 컨텍스트로 넘어온다.
    /// </summary>
    [CreateAssetMenu(menuName = "Prototype/Enemy Brain/Standard", fileName = "Brain_Standard")]
    public class StandardBrainAsset : EnemyBrainAsset
    {
        public override bool Patrols => true;

        public override EnemyIntent Decide(in EnemyBrainContext ctx)
{
    if (!TryAim(in ctx, out Vector3 dir)) return EnemyIntent.None;

    // 1) 돌진만 하는 적은 물러나기보다 돌진이 먼저다. 순서가 바뀌면 붙어서 쫓아오는 플레이어에게 영영 못 덤빈다.
    if (ctx.p.noBasicAttack && ctx.specialReady && ctx.distance <= ctx.p.specialRange)
        return EnemyIntent.Special(0, dir);

    // 2) 선호 최소 거리 안쪽이면 공격보다 먼저 물러난다(카이팅). 벽에 막혀 못 빠질 때만 반격한다.
    if (ctx.p.preferredMinRange > 0f && ctx.distance < ctx.p.preferredMinRange)
    {
        Vector3 retreat = -dir;
        if (ctx.self != null && ctx.self.Physics != null)
        {
            LayerMask mask = ctx.self.Physics.WallMask;
            Vector3 pos = ctx.self.transform.position;

            if (Mathf.Abs(retreat.x) > 0.01f &&
                WallFinder.DistanceToWall(pos, new Vector3(Mathf.Sign(retreat.x), 0f, 0f), mask, 0.9f) < 0.9f)
                retreat.x = 0f;

            if (Mathf.Abs(retreat.z) > 0.01f &&
                WallFinder.DistanceToWall(pos, new Vector3(0f, 0f, Mathf.Sign(retreat.z)), mask, 0.9f) < 0.9f)
                retreat.z = 0f;
        }

        if (retreat.sqrMagnitude > 0.01f)
            return EnemyIntent.Move(retreat.normalized);

        if (!ctx.attackReady || ctx.distance > ctx.p.attackRange)
            return EnemyIntent.None;
    }

    // 3) 사거리 안에서 공격 준비 완료
    if (ctx.distance <= ctx.p.attackRange && ctx.attackReady)
    {
        // 평타 차례를 특수가 대신 쓴다(변형 적). 줄 맞추기보다 먼저 본다 —
        // 곡사 폭탄처럼 대상 자리를 노리는 특수는 Z 줄이 안 맞아도 던질 수 있다.
        // 특수 자리가 없으면 서서 기다리지 않고 이번 차례는 평타를 친다. 특수는 다음 차례로 넘어간다.
        if (ctx.p.specialOnAttackTurn && ctx.specialReady && !ctx.specialSlotTaken)
            return EnemyIntent.Special(0, dir);

        if (ctx.IsRanged && !ctx.LinedUp)
            return EnemyIntent.Move(new Vector3(0f, 0f, Mathf.Sign(ctx.toTarget.z)));

        return EnemyIntent.Attack(dir);
    }

    // 3) 쿨타임 중 사거리 안이면 대기. 평타 없는 적은 돌진이 준비됐으면 붙어 있어도 돌진한다.
    if (ctx.distance <= ctx.p.attackRange && !(ctx.p.noBasicAttack && ctx.specialReady))
        return EnemyIntent.None;

    // 4) 특수 행동 (돌진 등)
    if (ctx.specialReady && ctx.p.specialRange > 0f && ctx.distance <= ctx.p.specialRange)
        return EnemyIntent.Special(0, dir);

    return EnemyIntent.Move(dir);
}
    }
}
