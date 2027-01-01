using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 독(표식) — 쌓인 만큼 1초마다 피해를 준다. 처음 걸릴 때 몸에 붙고, 이후로는 재사용한다.
    /// 다시 걸면 스택이 늘고 지속 시간이 처음부터 다시 간다.
    ///
    /// 피해는 <see cref="Combat.HitDamageOnly"/>로 넣는다 — 경직도 없고 가드도 안 깎는다.
    /// </summary>
    public class Poison : MonoBehaviour
    {
        public const int MaxStacks = 10;
        public const float Duration = 6f;
        /// <summary>스택 하나가 1초마다 주는 피해. 기획 10% × 공격력 10.</summary>
        public const float DamagePerStack = 1f;
        private const float Interval = 1f;

        private Combat body;
        private float tickTimer;
        private float damageScale = 1f;

        public int Stacks { get; private set; }

        /// <summary>남은 시간(초). 0이면 안 걸려 있다.</summary>
        public float Remaining { get; private set; }

        public static int StacksOn(Combat target)
            => target != null && target.TryGetComponent(out Poison p) ? p.Stacks : 0;

        /// <param name="damageScale">카드가 실어 보낸 배율. 여러 번 걸리면 가장 큰 값을 쓴다.</param>
        public static void Apply(Combat target, int stacks, float damageScale = 1f)
        {
            if (target == null || target.IsDead || stacks <= 0) return;

            if (!target.TryGetComponent(out Poison p)) p = target.gameObject.AddComponent<Poison>();
            p.body = target;
            p.damageScale = p.Stacks > 0 ? Mathf.Max(p.damageScale, damageScale) : damageScale;
            p.Stacks = Mathf.Min(MaxStacks, p.Stacks + stacks);
            p.Remaining = Duration;

            BattleLog.Log(LogCategory.Combat, $"{target.name} <b>독</b> {p.Stacks}/{MaxStacks}", target);
        }

        /// <summary>독을 전부 걷어 내고 몇 스택이었는지 돌려준다(맹독 폭파).</summary>
        public static int Consume(Combat target)
        {
            if (target == null || !target.TryGetComponent(out Poison p)) return 0;

            int stacks = p.Stacks;
            p.End();
            return stacks;
        }

        private void Update()
        {
            if (Stacks <= 0) return;
            Tick(TimeControl.DeltaFor(body.Owner != null ? body.Owner.TimeDomain : TimeDomain.Battle));
        }

        /// <summary>public인 이유는 에디트모드 테스트가 Update 없이 직접 펌프하기 위해서다.</summary>
        public void Tick(float dt)
        {
            if (Stacks <= 0 || dt <= 0f) return;

            tickTimer += Mathf.Min(dt, Remaining);
            Remaining -= dt;

            // 부동소수 오차로 마지막 한 틱이 새지 않게 조금 일찍 친다.
            while (Stacks > 0 && tickTimer >= Interval - 0.001f)
            {
                tickTimer -= Interval;
                body.HitDamageOnly(new DamageData(Stacks * DamagePerStack * damageScale) { label = "독" });
                if (body.IsDead) End();
            }

            if (Remaining <= 0f) End();
        }

        private void OnDisable() => End();

        private void End()
        {
            Stacks = 0;
            Remaining = 0f;
            tickTimer = 0f;
        }
    }
}
