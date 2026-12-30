// 적 공격 순번(토큰) — 동시에 때리는 적 수를 묶는다. 적 AI(EnemyControl)가 빌리고 돌려준다.
// 웨이브(Stage)는 용량만 정하므로 Agent 층에 둔다.

using System.Collections.Generic;
using UnityEngine;

namespace Prototype
{
    public enum AttackTokenCategory
    {
        Melee = 0,
        Ranged = 1,
        Heavy = 2,
    }

    // ══ AttackTokenPool ═══════════════════════════════════════════

    /// <summary>
    /// 동시 공격권. <b>한 화면에 적이 여섯이어도 동시에 휘두르는 적은 두셋뿐</b>이게 만든다.
    ///
    /// 이게 없으면 벨트스크롤이 성립하지 않는다. 적 AI는 각자 사거리만 보고 판단하므로,
    /// 여섯이 둘러싸면 여섯이 같은 프레임에 휘두르고 그 사이에는 <b>피할 수 있는 틈이 없다</b> —
    /// 난이도가 아니라 설계 실패다. 토큰을 쥔 적만 공격을 시도하고 나머지는 사거리 안에서
    /// 기다리게 하면, 몰려 있는 그림은 그대로 두고 들어오는 타격만 일정하게 유지된다.
    ///
    /// <b>임대(lease)</b>로 준다. 반납을 놓치는 경로가 반드시 생기기 때문이다 —
    /// 공격 도중에 죽거나, 씬이 내려가거나, 상태머신이 공격을 거절하거나. 반납이 한 번
    /// 새면 그 토큰은 영영 안 돌아오고, 증상은 "어느 순간부터 적이 아무도 안 때린다"라
    /// 원인을 짚기가 대단히 어렵다. 만료가 그 경로를 전부 덮는다.
    ///
    /// 순수 C#이다 — 시간은 부르는 쪽이 넘긴다.
    /// </summary>
    public sealed class AttackTokenPool
    {
        /// <summary>기본 허용치. 스테이지가 <see cref="SetCapacity"/>로 덮는다.</summary>
        public const int DefaultCapacity = 2;

        /// <summary>평타용 임대 기간. 평타 한 싸이클(선딜+후딜)보다 넉넉하다.</summary>
        public const float BasicLease = 2.5f;

        /// <summary>특수 행동용 임대 기간. 돌진은 예고+발동+후딜로 2초에 가깝다.</summary>
        public const float SpecialLease = 4f;

        /// <summary>
        /// 공격을 마치고 반납한 자리가 다음 적에게 넘어가기까지의 쿨타임.
        /// 없으면 한 놈이 끝내는 프레임에 다음 놈이 바로 휘둘러 토큰이 있으나 마나다.
        /// </summary>
        public const float HandoffCooldown = 2f;

        /// <summary>
        /// 쥔 주체 → 만료 시각.
        ///
        /// 키가 <c>object</c>인 이유는 이 풀이 <b>순수 C#</b>이기 때문이다 —
        /// 유니티의 인스턴스 ID(<c>EntityId</c>)는 앞으로 int로 표현되지 않을 예정이라
        /// 숫자로 굳혀 두면 언젠가 통째로 갈아엎어야 한다. 참조 하나면 충분한 일이다.
        /// </summary>
        private readonly Dictionary<object, float> leases = new Dictionary<object, float>();

        /// <summary>만료 정리용. 매 프레임 도는 자리라 할당을 남기지 않는다.</summary>
        private readonly List<object> expired = new List<object>();

        /// <summary>쿨타임 중인 자리의 풀림 시각. 하나가 정원 한 칸을 차지한다.</summary>
        private readonly List<float> cooling = new List<float>();

        private readonly int defaultCapacity;

        public int Capacity { get; private set; }

        public AttackTokenPool(int defaultCapacity = DefaultCapacity)
        {
            this.defaultCapacity = Mathf.Max(1, defaultCapacity);
            Capacity = this.defaultCapacity;
        }

        /// <summary>0 이하는 받지 않는다 — 아무도 공격하지 못하는 방이 조용히 만들어진다.</summary>
        public void SetCapacity(int value) => Capacity = Mathf.Max(1, value);

        /// <summary>
        /// 공격권을 얻는다. <b>이미 쥔 쪽은 언제나 성공</b>이다 —
        /// 연타 도중에 정원이 줄어들었다고 휘두르던 팔이 멈추면 그게 더 이상하다.
        /// </summary>
        /// <param name="holder">쥐는 주체. 보통 적을 모는 컴포넌트 자신이다.</param>
        /// <param name="now">지금 시각(초).</param>
        /// <param name="lease">이 시간이 지나면 자동 반납된다.</param>
        public bool TryAcquire(object holder, float now, float lease)
        {
            Prune(now);

            if (holder == null) return false;

            if (leases.ContainsKey(holder))
            {
                leases[holder] = now + Mathf.Max(0.1f, lease);
                return true;
            }

            if (leases.Count + cooling.Count >= Capacity) return false;

            leases[holder] = now + Mathf.Max(0.1f, lease);
            return true;
        }

        /// <summary>공격이 끝났다. 쥔 적 없는 주체를 반납해도 아무 일도 일어나지 않는다.</summary>
        public void Release(object holder)
        {
            if (holder != null) leases.Remove(holder);
        }

        /// <summary>
        /// 공격을 <b>끝까지 마치고</b> 반납한다. 자리는 <paramref name="cooldown"/>초 뒤에야 다음 적에게 열린다.
        /// 끊겨서(경직 · 사망 · 정지) 놓는 경우는 쿨타임 없이 <see cref="Release(object)"/>를 쓴다.
        /// </summary>
        public void Release(object holder, float now, float cooldown)
        {
            if (holder == null || !leases.Remove(holder)) return;

            if (cooldown > 0f) cooling.Add(now + cooldown);
        }

        /// <summary>지금 이 주체가 공격권을 쥐고 있는가.</summary>
        public bool Holds(object holder, float now)
            => holder != null && leases.TryGetValue(holder, out float until) && until > now;

        /// <summary>만료되지 않은 공격권의 수. 쿨타임 중인 자리는 세지 않는다. 디버그 HUD와 테스트가 읽는다.</summary>
        public int ActiveCount(float now)
        {
            Prune(now);
            return leases.Count;
        }

        /// <summary>지금 막혀 있는 자리의 수. 쥔 것과 쿨타임 중인 것을 합친다. 전체 상한이 읽는다.</summary>
        public int UsedSlots(float now)
        {
            Prune(now);
            return leases.Count + cooling.Count;
        }

        /// <summary>전부 반납. 웨이브가 바뀌거나 씬이 내려갈 때.</summary>
        public void Clear()
        {
            leases.Clear();
            cooling.Clear();
        }

        /// <summary>정원까지 기본값으로 되돌린다. 씬 경계에서 부른다.</summary>
        public void ResetAll()
        {
            Clear();
            Capacity = defaultCapacity;
        }

        private void Prune(float now)
        {
            cooling.RemoveAll(until => until <= now);

            if (leases.Count == 0) return;

            expired.Clear();

            foreach (KeyValuePair<object, float> pair in leases)
            {
                bool destroyed = pair.Key is Object uo && uo == null;
                if (destroyed || pair.Value <= now) expired.Add(pair.Key);
            }

            for (int i = 0; i < expired.Count; i++)
                leases.Remove(expired[i]);
        }
    }

    /// <summary>공격권을 언제까지 쥐고 어떻게 놓는지의 판정. 순수 함수라 테스트가 직접 부른다.</summary>
    public static class AttackTokenRules
    {
        /// <summary>
        /// 공격권을 쥐고 덮치러 가는 중인가. 이 동안만 임대를 늘려 준다.
        /// 한 번 휘두른 뒤의 추격까지 치면, 공격을 마친 적이 몇 초씩 남의 자리를 막는다.
        /// </summary>
        public static bool IsApproaching(bool holdsToken, bool hasSwung, bool isSwinging)
            => holdsToken && !hasSwung && !isSwinging;

        /// <summary>
        /// 공격을 마친 자리가 다시 열리기까지의 시간. 보스는 0이다 —
        /// 특수 자리가 하나뿐이라 자기 쿨타임에 자기가 걸려, 다음 패턴을 두고 서 있게 된다.
        /// 보스의 공격 간격은 패턴별 쿨이 정한다.
        /// </summary>
        public static float HandoffCooldownFor(bool isBoss) => isBoss ? 0f : AttackTokenPool.HandoffCooldown;
    }

    /// <summary>
    /// 전투 한 판이 공유하는 공격권 한 벌. <see cref="BattleRegistry"/>와 같은 자리에 있는
    /// 전역 상태이고, 같은 이유로 <b>씬 경계에서 반드시 비운다</b> —
    /// Domain Reload 가 꺼져 있으면 지난 판의 임대가 그대로 살아남아
    /// 새 스테이지 첫 몇 초 동안 아무도 공격하지 않는다.
    ///
    /// 상한이 두 겹이다. <see cref="TotalCapacity"/>가 종류를 가리지 않는 <b>전체 상한</b>(웨이브 숫자)이고,
    /// 풀마다의 정원은 그 안에서 한 종류가 자리를 다 먹지 않게 하는 상한이다.
    /// 얻을 때는 반드시 <see cref="TryAcquire"/>를 거친다 — 풀에 직접 물으면 전체 상한을 건너뛴다.
    /// </summary>
    public static class EnemyAttackTokens
    {
        /// <summary>원거리 상한. 전체 상한이 더 작으면 그쪽이 이긴다.</summary>
        public const int RangedCapacity = 2;

        /// <summary>특수 행동 상한의 기본값. 웨이브가 덮는다(<c>WaveAsset.specialTokens</c>).</summary>
        public const int DefaultSpecialCapacity = 1;

        public static AttackTokenPool Melee { get; } = new AttackTokenPool(AttackTokenPool.DefaultCapacity);
        public static AttackTokenPool Ranged { get; } = new AttackTokenPool(RangedCapacity);
        public static AttackTokenPool Heavy { get; } = new AttackTokenPool(DefaultSpecialCapacity);

        /// <summary>근접 · 원거리 · 특수를 합쳐 동시에 공격할 수 있는 수.</summary>
        public static int TotalCapacity { get; private set; } = AttackTokenPool.DefaultCapacity;

        /// <summary>지금 시각. 시간 정지에 얼면 안 되므로 스케일 안 된 시간을 쓴다.</summary>
        public static float Now => Time.unscaledTime;

        public static AttackTokenPool For(AttackTokenCategory category) => category switch
        {
            AttackTokenCategory.Ranged => Ranged,
            AttackTokenCategory.Heavy => Heavy,
            _ => Melee,
        };

        /// <summary>웨이브의 상한을 적용한다. 근접에는 따로 상한이 없어 전체와 같다.</summary>
        public static void SetCapacity(int total, int special)
        {
            TotalCapacity = Mathf.Max(1, total);
            Melee.SetCapacity(TotalCapacity);
            Heavy.SetCapacity(special);
        }

        /// <summary>
        /// 공격권을 얻거나 갱신한다. 이미 쥔 쪽의 갱신은 언제나 성공한다.
        /// 새로 얻으려면 전체 상한과 종류별 상한에 <b>둘 다</b> 자리가 있어야 한다.
        /// </summary>
        public static bool TryAcquire(AttackTokenCategory category, object holder, float now, float lease)
        {
            AttackTokenPool pool = For(category);
            if (!pool.Holds(holder, now) && UsedSlots(now) >= TotalCapacity) return false;

            return pool.TryAcquire(holder, now, lease);
        }

        /// <summary>
        /// 지금 이 종류를 얻을 수 있는가. 실제로 가져가지는 않는다.
        /// 다른 종류를 쥐고 있으면 그건 <b>놓고 바꿔 쥐는 것</b>으로 친다 — 적은 공격권을 한 번에 하나만 쥔다.
        /// </summary>
        public static bool CanAcquire(AttackTokenCategory category, object holder, float now)
        {
            AttackTokenPool pool = For(category);
            if (pool.Holds(holder, now)) return true;

            bool holdsOther = Melee.Holds(holder, now) || Ranged.Holds(holder, now) || Heavy.Holds(holder, now);
            int used = UsedSlots(now) - (holdsOther ? 1 : 0);

            return used < TotalCapacity && pool.UsedSlots(now) < pool.Capacity;
        }

        /// <summary>종류를 합쳐 지금 막혀 있는 자리의 수. 쿨타임 중인 자리도 센다.</summary>
        public static int UsedSlots(float now)
            => Melee.UsedSlots(now) + Ranged.UsedSlots(now) + Heavy.UsedSlots(now);

        public static void ClearAll()
        {
            Melee.Clear();
            Ranged.Clear();
            Heavy.Clear();
        }

        public static void ResetAll()
        {
            Melee.ResetAll();
            Ranged.ResetAll();
            Heavy.ResetAll();
            TotalCapacity = AttackTokenPool.DefaultCapacity;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ResetAll();
    }
}
