using UnityEngine;

namespace Prototype
{
    /// <summary>같은 스킬 합성의 숫자. 계산은 <see cref="SkillFusion"/>이 한다. 값은 임시다.</summary>
    [CreateAssetMenu(fileName = "SkillFusionBalance", menuName = "Prototype/Balance/Skill Fusion")]
    public class SkillFusionBalance : BalanceAsset
    {
        [Tooltip("한 레벨 오를 때마다 데미지 배율에 더하는 값(단리). 0.3이면 2레벨 1.3배, 3레벨 1.6배다.")]
        [Min(0f)] [SerializeField] private float damagePerLevel = 0.3f;

        public float DamagePerLevel => damagePerLevel;
    }
}
