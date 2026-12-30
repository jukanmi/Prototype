using UnityEngine;

namespace Prototype
{
    /// <summary>같은 스킬 합성의 숫자. 계산은 <see cref="SkillFusion"/>이 한다. 값은 임시다.</summary>
    [CreateAssetMenu(fileName = "SkillFusionBalance", menuName = "Prototype/Balance/Skill Fusion")]
    public class SkillFusionBalance : BalanceAsset
    {
        [Tooltip("한 레벨 오를 때마다 데미지에 곱하는 배율. 1.1이면 2레벨 1.1배, 3레벨 1.21배다.")]
        [Min(1f)] [SerializeField] private float damagePerLevel = 1.1f;

        public float DamagePerLevel => damagePerLevel;
    }
}
