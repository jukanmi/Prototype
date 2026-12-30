using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 장애물. 부서지지 않고 몸과 투사체를 막는다.
    ///
    /// <c>Wall</c> 레이어라 <b>방 벽과 똑같이 취급된다</b> — 적을 밀어 박으면 벽꽝이 나고,
    /// 밀치기(<see cref="KnockbackMode.TowardWall"/>)가 가장 가까운 벽으로 이걸 고를 수 있다.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class ObstacleProp : RoomProp, IWalkBlocker
    {
        [Tooltip("높이. 투사체 높이(0.6)보다 높아야 투사체를 막는다.")]
        [SerializeField, Min(0.1f)] private float height = 1.5f;

        private void Awake() => FitCollider("Wall", height);

        private void OnEnable() => WalkBlockers.Add(this);

        private void OnDisable() => WalkBlockers.Remove(this);

        protected override void Start()
        {
            base.Start();
            SetUpStandingView(height, new Color(0.45f, 0.45f, 0.5f));
        }

#if UNITY_EDITOR
        protected override Color GizmoColor => new Color(0.7f, 0.7f, 0.8f);
#endif
    }
}
