using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 냉기 — 이동 · 공격 속도를 늦추고, 3스택이면 <b>빙결</b>로 바뀌며 초기화된다.
    /// 강인도를 가진 몸(보스)은 얼지 않는다. 대신 <b>동상</b>에 걸려 더 느려지고 강인도가 깎인다.
    ///
    /// 얼어 있거나 동상인 동안에는 냉기가 더 쌓이지 않는다 — 쌓이면 풀리자마자 다시 얼어 끝없이 묶인다.
    /// </summary>
    public class Chill : MonoBehaviour
    {
        public const int MaxStacks = 3;
        public const float Duration = 4f;
        public const float FreezeDuration = 2f;
        public const float FrostbiteDuration = 2f;
        private const float ChillPace = 0.7f;
        private const float FrostbitePace = 0.6f;

        /// <summary>동상이 깎는 강인도. 기획서에 값이 없어 관통 연사 한 발(15)에 맞춘 임시값이다.</summary>
        public const float FrostbiteGuardDamage = 15f;

        private Combat body;
        private float pace = 1f;
        private bool freezeExtended;

        public int Stacks { get; private set; }
        public float Remaining { get; private set; }
        public float FrostbiteRemaining { get; private set; }

        public static bool IsChilled(Combat target)
            => target != null && target.TryGetComponent(out Chill c) && c.Stacks > 0;

        /// <summary>쇄빙이 통하는 몸인지. 빙결과 동상을 같이 본다.</summary>
        public static bool IsFrozen(Combat target)
            => target != null && (target.HasDebuff(Debuff.Freeze)
                                  || target.TryGetComponent(out Chill c) && c.FrostbiteRemaining > 0f);

        /// <param name="attacker">동상이 강인도를 깎을 때 때린 쪽으로 남는다.</param>
        public static void Apply(Combat target, int stacks, Combat attacker = null)
        {
            if (target == null || target.IsDead || stacks <= 0 || IsFrozen(target)) return;

            if (!target.TryGetComponent(out Chill c)) c = target.gameObject.AddComponent<Chill>();
            c.body = target;
            c.Stacks = Mathf.Min(MaxStacks, c.Stacks + stacks);
            c.Remaining = Duration;

            BattleLog.Log(LogCategory.Combat, $"{target.name} <b>냉기</b> {c.Stacks}/{MaxStacks}", target);

            if (c.Stacks >= MaxStacks) c.Freeze(attacker);
            c.RefreshPace();
        }

        /// <summary>얼어 있는 시간을 늘린다. 한 번 얼 때마다 <b>한 번만</b> 듣는다.</summary>
        public static void ExtendFreeze(Combat target, float seconds)
        {
            if (target == null || seconds <= 0f || !target.HasDebuff(Debuff.Freeze)) return;
            if (!target.TryGetComponent(out Chill c) || c.freezeExtended) return;

            c.freezeExtended = true;
            target.ApplyDebuff(Debuff.Freeze, target.Statuses.Remaining(StatusKind.Freeze) + seconds);
        }

        /// <summary>빙결 · 동상을 깬다(빙하 쇄빙). 깬 직후의 타격이 경직을 걸 수 있게 몸까지 바로 푼다.</summary>
        public static void Shatter(Combat target)
        {
            if (target == null) return;

            target.Statuses.Cancel(StatusKind.Freeze);

            Entity owner = target.Owner;
            if (owner != null && owner.StateMachine != null && owner.FrozenState != null
                && owner.StateMachine.CurState == owner.FrozenState)
                owner.ForceIdle();

            if (target.TryGetComponent(out Chill c))
            {
                c.FrostbiteRemaining = 0f;
                c.RefreshPace();
            }
        }

        private void Freeze(Combat attacker)
        {
            Stacks = 0;
            Remaining = 0f;

            if (!body.HasGuard)
            {
                freezeExtended = false;
                body.ApplyDebuff(Debuff.Freeze, FreezeDuration);
                return;
            }

            FrostbiteRemaining = FrostbiteDuration;
            BattleLog.Log(LogCategory.Combat, $"{body.name} <b>동상</b> {FrostbiteDuration:0.##}s", body);

            // 이미 그로기면 깎을 강인도가 없다. 피해 0짜리 타격이라 숫자는 안 뜬다.
            if (body.IsGuardBroken) return;
            var frost = new HitData { guardDamage = FrostbiteGuardDamage, nextState = CombatState.LightHit, hitStunDuration = 0.15f };
            body.Hit(in frost, attacker);
        }

        private void Update()
        {
            if (Remaining <= 0f && FrostbiteRemaining <= 0f) return;
            Tick(TimeControl.DeltaFor(body.Owner != null ? body.Owner.TimeDomain : TimeDomain.Battle));
        }

        /// <summary>public인 이유는 에디트모드 테스트가 Update 없이 직접 펌프하기 위해서다.</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;

            Remaining = Mathf.Max(0f, Remaining - dt);
            FrostbiteRemaining = Mathf.Max(0f, FrostbiteRemaining - dt);
            if (Remaining <= 0f) Stacks = 0;
            RefreshPace();
        }

        private void OnDisable()
        {
            Stacks = 0;
            Remaining = 0f;
            FrostbiteRemaining = 0f;
            RefreshPace();
        }

        /// <summary>
        /// 속도를 지금 상태에 맞춘다. 덮어쓰지 않고 곱하고 나눈다 —
        /// 보스 격노가 이동 속도 스탯에 직접 곱하므로 원래 값을 기억해 되돌리면 격노가 지워진다.
        /// </summary>
        private void RefreshPace()
        {
            float next = FrostbiteRemaining > 0f ? FrostbitePace : Stacks > 0 ? ChillPace : 1f;
            if (Mathf.Approximately(next, pace) || body == null || body.Owner == null) return;

            Entity owner = body.Owner;
            owner.Stats.Set(StatType.MoveSpeed, owner.Stats.GetValue(StatType.MoveSpeed, 6f) / pace * next);
            owner.AttackSpeedScale = owner.AttackSpeedScale / pace * next;
            pace = next;
        }
    }
}
