using UnityEngine;

namespace Prototype
{
    /// <summary>총공격 게이지가 차는 규칙의 숫자. 계산은 <see cref="AssaultGauge"/>가 한다. 값은 모두 임시다.</summary>
    [CreateAssetMenu(fileName = "AssaultGaugeBalance", menuName = "Prototype/Balance/Assault Gauge")]
    public class AssaultGaugeBalance : BalanceAsset
    {
        [Tooltip("게이지 최대치. 가득 차야 총공격을 낼 수 있고, 내면 모두 비운다.")]
        [Min(1f)] [SerializeField] private float max = 100f;

        [Tooltip("초당 자연 충전량.")]
        [Min(0f)] [SerializeField] private float regen = 8f;

        [Tooltip("대시 패링 한 번에 차는 양.")]
        [Min(0f)] [SerializeField] private float parryReward = 12f;

        [Tooltip("평타 한 대가 적에게 맞았을 때 차는 양.\n\n" +
                 "빗맞거나 패링, 무적에 막히면 없다. 한 대가 적 여럿을 맞혀도 한 번만 준다. 연타는 타마다 따로 센다.")]
        [Min(0f)] [SerializeField] private float basicHitReward = 2f;

        public float Max => max;
        public float Regen => regen;
        public float ParryReward => parryReward;
        public float BasicHitReward => basicHitReward;
    }
}
