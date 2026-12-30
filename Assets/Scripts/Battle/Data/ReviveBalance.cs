using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 주인공이 부활하는 순간의 숫자. 부활 스크롤과 제단 부활에 똑같이 걸린다. 값은 임시다.
    /// </summary>
    [CreateAssetMenu(fileName = "ReviveBalance", menuName = "Prototype/Balance/Revive")]
    public class ReviveBalance : BalanceAsset
    {
        [Tooltip("일어날 때의 체력(최대 체력 대비 비율). 바꾸면 부활 스크롤의 설명 글도 고친다.")]
        [Range(0.01f, 1f)] [SerializeField] private float hpRatio = 0.3f;

        [Tooltip("부활한 직후 무적인 시간(초).")]
        [Min(0f)] [SerializeField] private float invulnSeconds = 2f;

        public float HpRatio => hpRatio;
        public float InvulnSeconds => invulnSeconds;
    }
}
