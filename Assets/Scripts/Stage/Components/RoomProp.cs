using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 방에 놓는 기믹의 공통 바탕. 자식은 셋이다 —
    /// <see cref="TrapProp"/>(밟으면 아프다) · <see cref="ObstacleProp"/>(길을 막는다) · <see cref="BreakableProp"/>(부서진다).
    ///
    /// <b>씬에 놓기만 하면 된다.</b> 방 크기가 바뀌는 칸에서는 <see cref="StageRoom"/>이 찾아서 같이 옮긴다.
    /// 그림을 안 꽂으면 색칠한 상자로 보인다 — 아트 없이 배치와 재미부터 본다.
    ///
    /// 바닥 모양은 월드 축에 나란한 사각형이다. 오브젝트를 돌려도 판정은 안 돈다.
    /// </summary>
    public abstract class RoomProp : MonoBehaviour
    {
        /// <summary>몸 정렬(<see cref="BeltScrollView"/>)과 같은 정밀도. 다르면 앞뒤가 뒤집힌다.</summary>
        protected const float SortingPrecision = 100f;

        [Header("모양")]
        [Tooltip("차지하는 바닥. x = 가로, y = 깊이.")]
        [SerializeField] protected Vector2 size = Vector2.one;

        [Tooltip("그림. 비우면 자식에서 찾고, 그것도 없으면 색칠한 상자를 만든다.")]
        [SerializeField] protected SpriteRenderer view;

        private StageProgressSource progress;
        private bool sawEnemy;

        /// <summary>차지하는 바닥.</summary>
        public RoomRect Footprint => RoomPropRules.Footprint(transform.position, size);

        /// <summary><see cref="Footprint"/>를 길찾기가 쓰는 꼴로. 길을 막는 기믹만 <see cref="IWalkBlocker"/>를 단다.</summary>
        public Rect WalkArea
        {
            get
            {
                RoomRect r = Footprint;
                return Rect.MinMaxRect(r.MinX, r.MinZ, r.MaxX, r.MaxZ);
            }
        }

        /// <summary>
        /// 기믹이 돌 때인가. 스테이지를 깬 뒤에는 멈춘다 — 이기고 보상을 줍다가 함정에 죽으면 안 된다.
        /// 진행 원천이 없는 씬(보스방 · 훈련장)에서는 적을 한 번이라도 본 뒤 다 사라졌을 때 멈춘다.
        /// </summary>
        protected bool IsLive
        {
            get
            {
                if (progress != null) return progress.ThreatsRemaining;

                bool enemies = BattleRegistry.AliveEnemyCount() > 0;
                sawEnemy |= enemies;
                return enemies || !sawEnemy;
            }
        }

        /// <summary>방 크기는 <see cref="StageRoom"/>의 Awake에서 끝난다. 그래서 자리를 읽는 일은 전부 Start다.</summary>
        protected virtual void Start()
        {
            progress = FindAnyObjectByType<StageProgressSource>();

            StageRoom room = StageRoom.FindIn(gameObject.scene);
            if (room != null && !RoomPropRules.FitsIn(room.Room, Footprint))
                BattleLog.Warn(LogCategory.State, $"{name}: 기믹 {Footprint} 이(가) 방 {room.Room} 밖으로 나간다.", this);

            if (view == null) view = GetComponentInChildren<SpriteRenderer>();
        }

        /// <summary>
        /// 몸을 막는 상자를 맞춘다. 레이어가 성격을 정한다 — <c>Wall</c>은 투사체도 막고 벽꽝이 나고,
        /// <c>Default</c>는 공격 판정이 닿는다(충돌 매트릭스가 히트박스와 Wall을 떼어 놨다).
        /// </summary>
        protected BoxCollider FitCollider(string layerName, float height)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0) gameObject.layer = layer;
            else BattleLog.Warn(LogCategory.State, $"{name}: 레이어 '{layerName}'가 프로젝트에 없다.", this);

            var box = GetComponent<BoxCollider>();
            box.isTrigger = false;
            box.size = new Vector3(Mathf.Max(RoomPropRules.MinSize, size.x), height,
                                   Mathf.Max(RoomPropRules.MinSize, size.y));
            box.center = new Vector3(0f, height * 0.5f, 0f);
            return box;
        }

        /// <summary>서 있는 기믹의 그림. 없으면 상자를 만들고, 캐릭터와 앞뒤가 맞게 정렬한다.</summary>
        protected void SetUpStandingView(float height, Color placeholder)
        {
            if (view == null)
            {
                view = MakePlaceholder(placeholder);
                Transform t = view.transform;
                t.rotation = BeltScroll.Billboard;
                t.position = transform.position + BeltScroll.ScreenUp * (height * 0.5f);
                t.localScale = new Vector3(size.x, height, 1f);
            }

            view.sortingOrder = Mathf.RoundToInt(-transform.position.z * SortingPrecision);
        }

        /// <summary>바닥에 깔리는 기믹의 그림. 배경보다 앞, 캐릭터보다 뒤다.</summary>
        protected void SetUpFloorView(Color placeholder)
        {
            if (view != null) return;

            view = MakePlaceholder(placeholder);
            Transform t = view.transform;
            t.rotation = BeltScrollView.LieOnGround;
            t.position = transform.position + Vector3.up * 0.02f;
            t.localScale = new Vector3(size.x, size.y, 1f);
            view.sortingOrder = SpawnTelegraph.SortingOrder;
        }

        private SpriteRenderer MakePlaceholder(Color color)
        {
            var go = new GameObject("PlaceholderView");
            go.transform.SetParent(transform, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpawnTelegraph.SolidSprite();
            sr.color = color;
            return sr;
        }

#if UNITY_EDITOR
        protected abstract Color GizmoColor { get; }

        private void OnDrawGizmos()
        {
            RoomRect r = Footprint;
            Gizmos.color = GizmoColor;
            Gizmos.DrawWireCube(new Vector3(r.CenterX, 0f, r.CenterZ), new Vector3(r.HalfX * 2f, 0.02f, r.HalfZ * 2f));
        }
#endif
    }
}
