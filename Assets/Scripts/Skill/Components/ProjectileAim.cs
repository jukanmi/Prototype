using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 투사체 그림을 나는 방향으로 돌린다. 화살처럼 앞뒤가 있는 그림에만 붙인다.
    /// <see cref="Projectile"/>은 그림을 매 프레임 카메라만 보게 세우므로 그 뒤(LateUpdate)에 각도를 얹는다.
    /// </summary>
    public class ProjectileAim : MonoBehaviour
    {
        [Tooltip("돌릴 그림. 오른쪽을 보고 그려져 있어야 한다.")]
        [SerializeField] private Transform sprite;

        private void LateUpdate()
        {
            if (sprite == null) return;

            // 바닥 방향은 화면에서 눕혀 보인다. VfxSprite 와 같은 식이라 이펙트와 각도가 맞는다.
            Vector3 dir = transform.forward;
            float deg = Mathf.Atan2(dir.z * BeltScroll.ScreenUp.z, dir.x) * Mathf.Rad2Deg;
            sprite.rotation = BeltScroll.Billboard * Quaternion.Euler(0f, 0f, deg);
        }
    }
}
