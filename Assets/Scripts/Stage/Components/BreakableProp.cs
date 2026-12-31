using System;
using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 파괴물. 부서지기 전까지 몸을 막고, 평타 · 스킬 · 투사체에 맞으면 체력이 깎인다. 아군도 적도 부술 수 있다.
    ///
    /// <b>적이 아니다.</b> <see cref="Combat"/>을 안 붙이므로 조준 · 콤보 수 · 흡혈 · 승리 판정에 안 들어간다 —
    /// 상자 하나 남았다고 스테이지가 안 끝나거나, 스킬이 적 대신 상자를 겨누는 일이 없다.
    ///
    /// 부서지면 <see cref="Broken"/>을 알린다. 보상을 떨어뜨리는 일은 위층 몫이다.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [RequireComponent(typeof(Rigidbody))]
    public class BreakableProp : RoomProp, IHittable, IWalkBlocker
    {
        private const float FlashSeconds = 0.08f;

        /// <summary>파괴물이 부서졌다. 전리품 · 소리가 여기 붙는다.</summary>
        public static event Action<BreakableProp> Broken;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Broken = null;
            Struck = null;
        }

        /// <summary>맞았지만 아직 안 부서졌다. 부서지는 마지막 한 대는 <see cref="Broken"/>만 울린다.</summary>
        public static event Action<BreakableProp> Struck;

        [Tooltip("높이.")]
        [SerializeField, Min(0.1f)] private float height = 1.2f;

        [Tooltip("체력. 고블린이 40이다.")]
        [SerializeField, Min(1f)] private float maxHealth = 30f;

        private BoxCollider box;
        private float damageTaken;
        private float flashLeft;
        private Color baseColor = Color.white;

        public bool IsBroken { get; private set; }
        public float HealthLeft => Mathf.Max(0f, maxHealth - damageTaken);

        private void Awake()
        {
            box = FitCollider("Default", height);

            // 안 움직이는 몸이라도 강체가 있어야 투사체와의 접촉 이벤트가 확실히 온다.
            var body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        private void OnEnable()
        {
            if (!IsBroken) WalkBlockers.Add(this);
        }

        private void OnDisable() => WalkBlockers.Remove(this);

        protected override void Start()
        {
            base.Start();
            SetUpStandingView(height, new Color(0.72f, 0.48f, 0.25f));
            baseColor = view.color;
        }

        private void Update()
        {
            if (flashLeft <= 0f) return;

            flashLeft -= Time.deltaTime;
            if (flashLeft <= 0f) view.color = baseColor;
        }

        /// <returns>맞았으면 참. 이미 부서졌으면 거짓이라 투사체가 그냥 지나간다.</returns>
        public bool Hit(in HitData hitData, Combat attacker)
        {
            if (IsBroken) return false;

            damageTaken += Mathf.Max(0f, hitData.damageData.damage);

            if (HealthLeft <= 0f)
            {
                Break();
                return true;
            }

            if (view != null)
            {
                view.color = Color.Lerp(baseColor, Color.red, 0.5f);
                flashLeft = FlashSeconds;
            }

            Struck?.Invoke(this);
            return true;
        }

        private void Break()
        {
            IsBroken = true;
            flashLeft = 0f;

            // 충돌을 먼저 끈다. 남으면 아무것도 없는 자리에 막힌다.
            if (box != null) box.enabled = false;
            if (view != null) view.enabled = false;
            WalkBlockers.Remove(this);

            BattleLog.Log(LogCategory.State, $"{name} 파괴", this);
            Broken?.Invoke(this);
        }

#if UNITY_EDITOR
        protected override Color GizmoColor => new Color(1f, 0.65f, 0.25f);
#endif
    }
}
