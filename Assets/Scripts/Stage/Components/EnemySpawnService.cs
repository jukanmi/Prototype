using UnityEngine;

namespace Prototype
{
    /// <summary>
    /// 적 한 기를 실제로 세상에 내놓는 일. 방에서 나오든 벽에서 나오든
    /// <see cref="StageDirector"/> 하나가 이 창구를 쓴다 —
    /// 소환 순서가 두 벌이 되면 한쪽만 레이어 배선이 빠지는 식으로 조용히 갈라진다.
    /// </summary>
    public class EnemySpawnService : MonoBehaviour
    {
        [Header("적 데이터")]
        [Tooltip("전사. EnemyData.prefab을 소환한다.")]
        [SerializeField] private EnemyData meleeData;
        [Tooltip("돌진전사.")]
        [SerializeField] private EnemyData chargerData;
        [Tooltip("마법사(원거리).")]
        [SerializeField] private EnemyData rangedData;
        [Tooltip("보스. 보스 아레나에서만 쓴다.")]
        [SerializeField] private EnemyData bossData;

        [Header("변형 적 — 같은 자리에 확률로 대신 나온다")]
        [Tooltip("전사 자리에 대신 나오는 적(단도 고블린). 비우면 언제나 전사다.")]
        [SerializeField] private EnemyData meleeVariant;
        [Tooltip("마법사(원거리) 자리에 대신 나오는 적(폭탄 고블린). 비우면 언제나 원본이다.")]
        [SerializeField] private EnemyData rangedVariant;
        [Tooltip("자리마다 변형이 나올 확률(0~1). 튜토리얼 씬은 0으로 덮어 쓴다 — 정해진 적으로 조작을 가르치는 곳이다.")]
        [Range(0f, 1f)]
        [SerializeField] private float variantChance = 0.5f;

        [Header("등장 연출")]
        [Tooltip("화면 밖에서 방 가장자리까지 날아 들어오는 시간. " +
                 "길면 라운드 클리어가 그만큼 밀리고(진입 중인 적도 인구조사에 잡힌다), " +
                 "짧으면 결국 팝업으로 보인다.")]
        [SerializeField] private float entrySeconds = EntranceRules.DefaultSeconds;

        [Header("강화 개체")]
        [Tooltip("elite 표시가 붙은 적의 체력 배율.")]
        [SerializeField] private float eliteHealthScale = 2.5f;
        [Tooltip("elite 표시가 붙은 적의 공격력 배율.")]
        [SerializeField] private float eliteAttackScale = 1.4f;

        /// <summary>
        /// 소환 대기실. <b>비활성</b> 오브젝트다.
        ///
        /// 여기를 거치는 이유는 <see cref="Attack"/>이 Awake 에서 자기 레이어로 충돌 마스크를
        /// 굳혀 버리기 때문이다. 프리팹은 레이어가 Default 인 채로 저장돼 있어서, 활성 상태로
        /// 그냥 Instantiate 하면 Awake 가 먼저 돌아 <b>Default 기준 마스크</b>가 박힌다 —
        /// 그 뒤에 레이어를 고쳐 봐야 이미 늦었고, 결과는 서로를 통과하는 적이다.
        /// 비활성 부모 밑에서 만들면 Awake 가 미뤄지므로, 레이어를 맞춘 뒤 꺼내면서 깨운다.
        /// </summary>
        private Transform nursery;

        private void Awake()
        {
            var holder = new GameObject("SpawnNursery");
            holder.transform.SetParent(transform, false);
            holder.SetActive(false);
            nursery = holder.transform;
        }

        /// <summary>
        /// 적 데이터를 한 번에 꽂는다. 씬 빌더가 부른다.
        ///
        /// <b>SerializedObject를 쓰지 않는 이유</b>: 그쪽은 스크립트가 방금 바뀐 직후에
        /// <c>FindProperty</c>가 새 필드를 못 찾거나, 찾아도 쓴 값이 안 남는 일이 있다.
        /// 증상이 "그 칸만 비어 있다"라 원인을 짚기가 대단히 어렵다 —
        /// 필드에 직접 넣고 <c>SetDirty</c>로 저장시키는 편이 짧고 확실하다.
        /// </summary>
        public void Configure(EnemyData melee, EnemyData charger, EnemyData ranged, EnemyData boss)
        {
            meleeData = melee;
            chargerData = charger;
            rangedData = ranged;
            bossData = boss;
        }

        /// <summary>
        /// 변형 적을 꽂는다. 빌더가 부른다 — <see cref="Configure"/>와 같은 이유로 필드에 직접 넣는다.
        /// </summary>
        public void ConfigureVariants(EnemyData melee, EnemyData ranged, float chance)
        {
            meleeVariant = melee;
            rangedVariant = ranged;
            variantChance = Mathf.Clamp01(chance);
        }

        /// <summary>이 자리에 대신 나올 수 있는 변형. 없으면 null — 전사 · 마법사 자리만 갖는다.</summary>
        public EnemyData VariantFor(EnemyRole role)
        {
            switch (role)
            {
                case EnemyRole.Melee:  return meleeVariant;
                case EnemyRole.Ranged: return rangedVariant;
                default:               return null;
            }
        }

        public float VariantChance => variantChance;

        /// <summary>이 역할의 데이터가 꽂혀 있고 프리팹까지 달려 있는가. 빌더의 검증이 읽는다.</summary>
        public bool CanSpawn(EnemyRole role)
        {
            EnemyData data = DataFor(role);
            return data != null && data.prefab != null;
        }

        public EnemyData DataFor(EnemyRole role)
        {
            switch (role)
            {
                case EnemyRole.Charger: return chargerData;
                case EnemyRole.Ranged:  return rangedData;
                case EnemyRole.Boss:    return bossData;
                default:                return meleeData;
            }
        }

        /// <summary>
        /// 벽 뒤에서 걸어 나오는 소환(아레나). 판정을 끈 채 시작해
        /// 목표 셀에 닿으면 스스로 원상복구한다.
        ///
        /// <b>여기는 화면 밖 비행을 붙이지 않는다.</b> 이 경로는 이미 벽 안쪽
        /// (<see cref="ArenaSpawnPlanner.WallInset"/>)에서 시작해 정렬 순서로 벽 뒤에 숨어 있다 —
        /// "화면 밖에서 나온다"가 이미 성립한다. 비행을 얹어 봐야 벽에 가려 안 보이는 채로
        /// 저작한 등장 시각만 밀린다.
        /// </summary>
        public Enemy SpawnFromWall(EnemyRole role, bool elite, in SpawnPlacement plan)
        {
            Enemy enemy = Create(role, elite, plan.spawnPoint);
            if (enemy == null) return null;

            // Arm 이 BeginSpawnEntry 보다 먼저다. 순서가 뒤집히면 첫 프레임에 판정이 켜진 채로
            // 벽 안쪽에 서 있게 되어, 그 한 프레임 동안 광역기에 맞는다.
            enemy.gameObject.AddComponent<EnemySpawnGuard>().Arm(plan.wall, plan.entryLine);

            Enter(enemy, plan.entryPoint, plan.holdSeconds);
            return enemy;
        }

        /// <summary>
        /// 방과 아레나의 <b>유일한 창구</b>. 등장 모션과 배치를 함께 보고 갈래를 고른다.
        ///
        /// 모션마다 메서드를 따로 두지 않는 이유는 이 클래스의 존재 이유와 같다 —
        /// 소환 절차가 여러 벌이 되면 한쪽만 레이어나 억제 배선이 빠지고,
        /// 증상은 "저 적만 이상하다"로만 보인다.
        ///
        /// <b>모션 하나로 갈래를 고르지 않는다.</b> 벽 진입은 배치가 실제로 벽을 들고 있어야
        /// 성립한다 — 자세한 이유는 <see cref="SpawnRouteRules"/>에 적어 뒀다.
        /// </summary>
        public Enemy Spawn(EnemyRole role, bool elite, SpawnMotion motion, in SpawnPlacement place)
        {
            // 벽 진입으로 저작됐는데 좌표에 벽이 없다. 방 안의 줄에 이 모션을 찍으면 이렇게 된다.
            // 소환을 건너뛰지는 않는다 — 안 나오면 그 조우가 영영 전멸하지 않는다.
            if (SpawnRouteRules.IsMismatch(motion, place.FromWall))
                BattleLog.Warn(LogCategory.State,
                    $"{name}: 벽 없는 배치에 벽 진입이 박혀 있다 — 날아 들어오게 한다.", this);

            switch (SpawnRouteRules.For(motion, place.FromWall))
            {
                case SpawnRoute.Wall:   return SpawnFromWall(role, elite, in place);
                case SpawnRoute.Ground: return SpawnFromGround(role, elite, in place);
                default:                return SpawnAtEdge(role, elite, in place);
            }
        }

        /// <summary>
        /// <b>땅속에서</b> 솟아오르는 소환. 제자리에서 올라오므로 화면 밖 비행이 없다.
        ///
        /// 예고는 여기서 안 띄운다. 표식은 몸보다 <b>먼저</b> 떠야 하는데 이 함수는 이미
        /// 등장하는 순간에 불리기 때문이다 — <see cref="StageDirector"/>가 앞서 띄운다.
        /// </summary>
        public Enemy SpawnFromGround(EnemyRole role, bool elite, in SpawnPlacement place)
        {
            Enemy enemy = Create(role, elite, place.spawnPoint);
            if (enemy == null) return null;

            Vector3 entryPoint = place.entryPoint;
            float hold = place.holdSeconds;

            EntranceSpec spec = EntranceDirector.PlanBurrow(place.spawnPoint, BurrowRules.Seconds);
            spec.onArrive = () => Enter(enemy, entryPoint, hold);

            EntranceDirector.Play(enemy, in spec);

            // Play 가 억제를 걸고 두 끝점을 계산했지만, <b>몸은 아직 착지점에 서 있다</b> —
            // 실제로 내려가는 것은 다음 LateUpdate 다. 그래서 지금 읽는 높이가 곧 지면이다.
            // 이쪽은 거기서 얼마나 올라왔을 때 배경 앞으로 꺼낼지만 본다.
            enemy.gameObject.AddComponent<SpawnBurrow>().Arm(enemy.transform.position.y);

            return enemy;
        }

        /// <summary>
        /// <b>화면 밖에서</b> 방 가장자리로 날아 들어오는 소환(웨이브).
        ///
        /// 예전에는 <see cref="WaveSpawnPlanner.SpawnInset"/>만큼 방 <b>안쪽</b>에서 그냥 나타났다.
        /// 그 자리가 곧 화면 안이라 몹이 눈앞에서 팝업되는 것으로 보였다 —
        /// 벽 연출이 있는 아레나(<see cref="SpawnFromWall"/>)와 감각이 통째로 어긋나던 지점이다.
        ///
        /// 두 단계로 나뉜다. <b>화면 밖 → 방 가장자리</b>는 <see cref="EntranceDirector"/>가
        /// 판정을 끈 채 밀어 넣고, 거기서부터 정착 지점까지 <b>걸어 들어가는</b> 기존 연출은
        /// 그대로다. 정착 규칙(전사 줄 · 돌진 줄 · 마법사 구석)이 곧 레벨 디자인이라 손대지 않는다.
        /// </summary>
        public Enemy SpawnAtEdge(EnemyRole role, bool elite, in SpawnPlacement place)
        {
            Enemy enemy = Create(role, elite, place.spawnPoint);
            if (enemy == null) return null;

            // 진입 걷기는 착지한 <b>뒤에</b> 시작한다. 지금 걸어 버리면 날아 들어오는 좌표와
            // 걸어가려는 의도가 같은 프레임에 겹쳐 몸이 두 목표 사이에서 떤다.
            Vector3 entryPoint = place.entryPoint;
            float hold = place.holdSeconds;

            EntranceSpec spec = EntranceDirector.PlanEntry(place.spawnPoint, entrySeconds);
            spec.onArrive = () => Enter(enemy, entryPoint, hold);

            EntranceDirector.Play(enemy, in spec);
            return enemy;
        }

        /// <summary>
        /// 데이터 하나를 그 자리에 바로 세운다 — 화면 밖 비행 · 벽 · 땅속 연출 없이.
        /// 비전투 칸에서 NPC가 적으로 돌아서는 자리(<c>NodeSceneController</c>)가 쓴다.
        /// 선 뒤 <paramref name="holdSeconds"/> 동안 서 있다가 AI가 깨어난다.
        /// </summary>
        public Enemy SpawnAt(EnemyData data, Vector3 point, float holdSeconds, bool elite = false)
        {
            if (data == null)
            {
                Debug.LogError($"[EnemySpawnService] {name}: 세울 EnemyData가 없다.", this);
                return null;
            }

            Enemy enemy = Create(data, elite, point);
            if (enemy != null) Enter(enemy, point, holdSeconds);
            return enemy;
        }

        // ── 공통 ────────────────────────────────────────

        private Enemy Create(EnemyRole role, bool elite, Vector3 spawnPoint)
        {
            EnemyData data = EnemyVariantRules.Pick(DataFor(role), VariantFor(role), variantChance, Random.value);
            if (data == null)
            {
                // 경고가 아니라 에러다. 이건 저작 실수가 아니라 <b>배선이 빠진 씬</b>이고,
                // 증상은 "그 적이 영영 안 나온다"라 화면에 단서가 하나도 없다.
                Debug.LogError($"[EnemySpawnService] {name}: {role} 의 EnemyData가 안 꽂혀 있다. " +
                               "씬을 다시 구울 것.", this);
                return null;
            }

            return Create(data, elite, spawnPoint);
        }

        private Enemy Create(EnemyData data, bool elite, Vector3 spawnPoint)
        {
            if (data.prefab == null)
            {
                Debug.LogError($"[EnemySpawnService] {name}: EnemyData '{data.name}'에 prefab이 없다. " +
                               "프리팹 빌더를 먼저 돌릴 것.", this);
                return null;
            }

            // 대기실(비활성)에서 만든다 — 레이어를 맞추기 전에 Awake 가 돌면 안 된다.
            GameObject go = Instantiate(data.prefab, nursery);
            go.name = EliteMarkRules.ObjectName(data.enemyId, elite);
            go.transform.position = spawnPoint;
            go.transform.rotation = Quaternion.identity;

            CombatLayers.Apply(go, Faction.Enemy);

            // 부모에서 꺼내는 순간 활성화되고 Awake · Start 가 돈다. 위치는 그대로 둔다.
            go.transform.SetParent(null, worldPositionStays: true);

            var enemy = go.GetComponent<Enemy>();
            if (enemy == null)
            {
                BattleLog.Warn(LogCategory.State, $"{name}: '{data.prefab.name}'에 Enemy가 없다.", this);
                Destroy(go);
                return null;
            }

            enemy.ApplyData(data);
            if (elite) enemy.ApplyEliteScale(eliteHealthScale, eliteAttackScale);

            return enemy;
        }

        private static void Enter(Enemy enemy, Vector3 entryPoint, float hold)
        {
            var control = enemy.GetComponent<EnemyControl>();
            if (control != null) control.BeginSpawnEntry(entryPoint, hold);
        }
    }
}
