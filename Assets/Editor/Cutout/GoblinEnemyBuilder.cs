using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Prototype.EditorTools
{
    /// <summary>
    /// 고블린 변형 적 2종(docs/Goblin_Enemy_Plan.md)을 굽는다 — 리그 · 클립 · 컨트롤러 · 프리팹 · 데이터 ·
    /// 폭탄 투사체 · 스폰 서비스 연결까지 한 번에.
    ///
    /// <list type="bullet">
    /// <item><b>도적 고블린</b> — 전사 자리에 50%로 대신 나온다. 그림 GoblinSoldier. 평타는 전사와 같고, 강타가 평타 차례를 가끔 대신 쓴다.</item>
    /// <item><b>폭탄광 고블린</b> — 마법사(원거리) 자리에 50%. 그림 GoblinBomber. 평타가 터지는 폭탄이고, 곡사 폭탄이 평타 차례를 가끔 대신 쓴다.</item>
    /// </list>
    ///
    /// 수치(체력 · 공격력 · 이동 · 사거리 · 쿨)는 원본 데이터를 가리키고(<see cref="EnemyData.statSource"/>),
    /// 평타 타이밍은 원본 프리팹을 복제해 그대로 물려받는다. 바뀌는 건 공격 방식뿐이다.
    ///
    /// 여러 번 돌려도 같은 결과가 나온다.
    /// </summary>
    public static class GoblinEnemyBuilder
    {
        private const string ArtRoot = "Assets/Art/Character/Enemy";
        private const string AnimRoot = "Assets/Data/Animation";
        private const string SharedController = AnimRoot + "/EntityAnimator.controller";
        private const string ProjectileBase = "Assets/Prefabs/Projectile.prefab";
        private const string BombProjectilePath = "Assets/Prefabs/Projectile_GoblinBomb.prefab";
        private const string BlastVfxPath = "Assets/Data/Vfx/VFX_WZ_충격파.asset";
        public const string BombBurstVfxPath = "Assets/Data/Vfx/VFX_Goblin_Bomb.asset";
        private const string BombBurstFallbackSourcePath = "Assets/Data/Vfx/VFX_TK_대지강타.asset";
        public const float ExpireDamageScale = 0.5f;
        private static readonly string[] SpawnerPrefabs =
        {
            "Assets/Prefabs/StageDirector.prefab",
            "Assets/Prefabs/StageRunner.prefab",
        };

        /// <summary>자리마다 변형이 나올 확률. 튜토리얼 씬은 0으로 덮어 쓴다.</summary>
        public const float VariantChance = 0.5f;

        /// <summary>
        /// 원본 <c>attack</c>에서 칼(폭탄)을 끝까지 젖힌 자세가 판정 이벤트보다 이만큼 앞이다(두 원본 모두 0.42 → 0.56).
        /// 추가 공격의 예고 클립은 이 자세에서 멈추고, 발동 클립은 여기서 시작한다.
        /// </summary>
        private const float RaiseLead = 0.14f;

        /// <summary>특수가 평타 차례를 대신 쓰는 주기 — 평타 쿨의 이 배수. 2.5면 대략 세 번에 한 번.</summary>
        private const float SpecialEveryTurns = 2.5f;

        public sealed class Spec
        {
            public string art;          // 원본 이름 = 리그 · 클립 접두
            public string enemyId;      // 데이터 · 프리팹 이름
            public string displayName;
            public string basePrefab;
            public string baseData;
            public float targetHeight;  // 서 있는 키(유닛). 규격 6장
            public string hitEvent;     // 판정 이벤트 이름

            public string Json => $"{ArtRoot}/{art}/{art}.json";
            public string Images => $"{ArtRoot}/{art}/images";
            public string AnimFolder => $"{AnimRoot}/{art}";
            public string Prefab => $"Assets/Prefabs/{enemyId}.prefab";
            public string Data => $"Assets/Data/Enemy/{enemyId}.asset";
        }

        public static readonly Spec Dagger = new Spec
        {
            art = "GoblinSoldier",
            enemyId = "Enemy_GoblinDagger",
            displayName = "도적 고블린",
            basePrefab = "Assets/Prefabs/Enemy_Melee.prefab",
            baseData = "Assets/Data/Enemy/Enemy_Melee.asset",
            targetHeight = 1.15f,
            hitEvent = "hit",
        };

        public static readonly Spec Bomber = new Spec
        {
            art = "GoblinBomber",
            enemyId = "Enemy_GoblinBomber",
            displayName = "폭탄광 고블린",
            basePrefab = "Assets/Prefabs/Enemy_Ranged.prefab",
            baseData = "Assets/Data/Enemy/Enemy_Ranged.asset",
            targetHeight = 1.05f,
            hitEvent = "throw",
        };

        /// <summary>
        /// 전부 굽는다. 실패하면 예외를 그대로 던진다 — 스크립트 · CLI에서 부르는 창구다
        /// (메뉴 쪽은 모달 대화상자를 띄우므로 자동화에서 부르면 에디터가 멈춘다).
        /// </summary>
        public static void Build()
        {
            EnemyData dagger = Build(Dagger, ConfigureDagger);
            EnemyData bomber = Build(Bomber, ConfigureBomber);
            WireSpawners(dagger, bomber);

            AssetDatabase.SaveAssets();
            Debug.Log("[Goblin] 도적 · 폭탄광 고블린 완료 — 전사 · 마법사 자리에 " +
                      $"{VariantChance:P0} 확률로 섞인다(튜토리얼 제외).");
        }

        [MenuItem("Prototype/Goblin/Build Goblins (단도 · 폭탄)")]
        public static void BuildAll()
        {
            try
            {
                Build();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("고블린 빌드 실패", e.Message, "확인");
            }
        }

        // ── 한 종 ───────────────────────────────────────

        private static EnemyData Build(Spec spec, Action<GameObject, Spec, SpineSkeleton, EnemyData> configure)
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(spec.Json);
            if (json == null) throw new InvalidOperationException($"[Goblin] 원본이 없다: {spec.Json}");
            SpineSkeleton sk = SpineSkeleton.Parse(json.text, spec.Json);

            float ppu = sk.height / spec.targetHeight;
            CutoutRigBuilder.ImportSprites(spec.Images, ppu);

            var baseData = AssetDatabase.LoadAssetAtPath<EnemyData>(spec.baseData);
            if (baseData == null) throw new InvalidOperationException($"[Goblin] 원본 데이터가 없다: {spec.baseData}");

            EnemyData data = LoadOrCreateData(spec);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(spec.Prefab) == null &&
                !AssetDatabase.CopyAsset(spec.basePrefab, spec.Prefab))
                throw new InvalidOperationException($"[Goblin] 프리팹 복제 실패: {spec.basePrefab} → {spec.Prefab}");

            GameObject root = PrefabUtility.LoadPrefabContents(spec.Prefab);
            try
            {
                CutoutRig rig = CutoutRigBuilder.BuildRig(root, sk, spec.art, spec.Images, ppu, artFacesLeft: true);

                var clips = CutoutRigBuilder.BakeClips(rig, root.transform, sk, spec.AnimFolder, spec.art,
                                                       ClipSpecs(sk, spec), spec.Images, ppu);

                var states = new List<KeyValuePair<string, AnimationClip>>();
                foreach (string state in CutoutRigBuilder.SharedStateNames(SharedController))
                {
                    if (!clips.TryGetValue(state, out AnimationClip clip))
                        throw new InvalidOperationException($"[Goblin] {spec.art}: 공용 상태 '{state}'의 클립을 안 정했다 — ClipSpecs에 추가할 것");
                    states.Add(new KeyValuePair<string, AnimationClip>(state, clip));
                }
                states.Add(new KeyValuePair<string, AnimationClip>(SpecialTelegraph, clips[SpecialTelegraph]));
                states.Add(new KeyValuePair<string, AnimationClip>(SpecialActive, clips[SpecialActive]));

                var controller = CutoutRigBuilder.BuildController(
                    $"{spec.AnimFolder}/{spec.art}Animator.controller", states);
                root.GetComponent<Animator>().runtimeAnimatorController = controller;

                // 복제 원본의 데이터(전사 · 마법사)를 가리키고 있다. 자기 데이터로 바꾼다.
                var enemy = new SerializedObject(root.GetComponent<Enemy>());
                enemy.FindProperty("data").objectReferenceValue = data;
                enemy.ApplyModifiedPropertiesWithoutUndo();

                configure(root, spec, sk, data);
                CheckTiming(root, spec, sk);

                PrefabUtility.SaveAsPrefabAsset(root, spec.Prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            FillData(data, spec, baseData);
            Debug.Log($"[Goblin] {spec.displayName}: 뼈 {sk.bones.Count} · 부위 {sk.slots.Count} · PPU {ppu:0} → {spec.Prefab}");
            return data;
        }

        public const string SpecialTelegraph = "Special_Telegraph";
        public const string SpecialActive = "Special_Active";

        /// <summary>
        /// Animator 상태 ← Spine 구간(규격 3.3). 원본에 없는 상태는 있는 애니메이션을 잘라 메운다.
        /// 추가 공격 두 상태는 <c>attack</c>을 젖힌 자세에서 둘로 나눈 임시 클립이다(계획 3항 B).
        /// </summary>
        private static List<CutoutClipSpec> ClipSpecs(SpineSkeleton sk, Spec spec)
        {
            SpineAnimation attack = sk.animations["attack"];
            float hit = attack.EventTime(spec.hitEvent);
            if (hit < 0f) throw new InvalidOperationException($"[Goblin] {spec.art}: attack에 '{spec.hitEvent}' 이벤트가 없다");
            float raise = Mathf.Max(0f, hit - RaiseLead);
            float downEnd = sk.animations["down"].duration;

            return new List<CutoutClipSpec>
            {
                new CutoutClipSpec("Idle", "idle", loop: true),
                new CutoutClipSpec("Move", "walk", loop: true),
                new CutoutClipSpec("Attack", "attack"),
                new CutoutClipSpec("AerialAttack", "attack"),
                new CutoutClipSpec("Skill", "attack"),
                new CutoutClipSpec("Jump", "idle"),
                new CutoutClipSpec("Hit", "hit"),
                new CutoutClipSpec("AerialHit", "down", from: 0f, to: downEnd * 0.4f),
                new CutoutClipSpec("Down", "down"),
                new CutoutClipSpec("Getup", "getup"),
                new CutoutClipSpec("Dead", "down"),
                new CutoutClipSpec(SpecialTelegraph, "attack", from: 0f, to: raise),
                new CutoutClipSpec(SpecialActive, "attack", from: raise),
            };
        }

        /// <summary>평타 판정 시점과 원본 이벤트 비율을 대조한다(규격 4.3). 어긋나도 굽기는 계속한다.</summary>
        private static void CheckTiming(GameObject root, Spec spec, SpineSkeleton sk)
        {
            var profile = root.GetComponent<BasicAttackProfile>();
            if (profile == null || profile.StageCount == 0) return;

            BasicAttackTiming t = profile.TimingFor(0);
            SpineAnimation attack = sk.animations["attack"];
            float hit = attack.EventTime(spec.hitEvent);

            if (CutoutRigMath.TimingMatches(t.windup, t.total, hit, attack.duration))
                Debug.Log($"[Goblin] {spec.displayName}: 판정 시점 일치 — 선딜 {t.windup:0.##}/{t.total:0.##} ≈ 이벤트 {hit:0.##}/{attack.duration:0.##}");
            else
                Debug.LogWarning($"[Goblin] {spec.displayName}: 판정 시점이 그림과 어긋난다 — 선딜 {t.windup:0.##}/{t.total:0.##} " +
                                 $"vs 이벤트 {hit:0.##}/{attack.duration:0.##}. 공격 속도는 원본과 같아야 하므로 수치는 그대로 둔다.");
        }

        // ── 도적 고블린: 강타 ───────────────────────────

        private static void ConfigureDagger(GameObject root, Spec spec, SpineSkeleton sk, EnemyData data)
        {
            Attack heavy = HeavyHitbox(root);
            float active = 0.5f;

            var pattern = new EnemyPattern
            {
                label = "강타",
                telegraph = 0.8f,
                active = active,
                recovery = 0.6f,
                firstHitDelay = FirstHitDelay(sk, spec, active),
                hitCount = 1,
                hitDuration = 0.12f,
                damageScale = 1.8f,
                hitbox = heavy,
                hit = new HitData
                {
                    damageData = new DamageData(10f),
                    targetState = CombatState.Neutral,
                    nextState = CombatState.Knockback,
                    mode = KnockbackMode.Fixed,
                    fixedDir = Vector3.forward,
                    pushDistance = 1.6f,
                    hitStunDuration = 0.45f,
                    guardDamage = 10f,
                },
                telegraphClip = SpecialTelegraph,
                activeClip = SpecialActive,
            };

            SetPatterns(root, pattern);
        }

        /// <summary>
        /// 강타 전용 판정 상자. 평타보다 넓고 깊다. 상자(BoxCollider)인 이유: 바닥 범위 표시가 상자 · 원반만 읽는다.
        /// </summary>
        private static Attack HeavyHitbox(GameObject root)
        {
            const string name = "HeavyAttack";
            Transform old = root.transform.Find(name);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

            Attack basic = root.GetComponent<BasicAttackProfile>()?.Hitbox ?? root.GetComponentInChildren<Attack>(true);

            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.125f, 1.1f);
            if (basic != null) go.layer = basic.gameObject.layer;

            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(1.6f, 1.25f, 1.8f);

            var attack = go.AddComponent<Attack>();
            var so = new SerializedObject(attack);
            so.FindProperty("attacker").objectReferenceValue = root.GetComponent<Combat>();
            so.ApplyModifiedPropertiesWithoutUndo();
            return attack;
        }

        // ── 폭탄광 고블린: 터지는 평타 + 곡사 폭탄 ─────────

        private static void ConfigureBomber(GameObject root, Spec spec, SpineSkeleton sk, EnemyData data)
        {
            Projectile bomb = BuildBombProjectile(spec);
            SkillVfx blast = BlastVfx();

            // 평타: 원본과 같은 줄 맞추기 직선 투척. 맞은 자리 · 사거리 끝 · 벽에서 터진다.
            var profile = new SerializedObject(root.GetComponent<BasicAttackProfile>());
            profile.FindProperty("projectileBlast").floatValue = 1.0f;
            SetVfx(profile.FindProperty("projectileBlastVfx"), blast);
            profile.FindProperty("projectileBurst").boolValue = true;
            profile.FindProperty("projectileDetonateOnExpire").boolValue = true;
            profile.FindProperty("projectileExpireDamageScale").floatValue = ExpireDamageScale;
            profile.ApplyModifiedPropertiesWithoutUndo();

            float active = 0.5f;
            var pattern = new EnemyPattern
            {
                label = "곡사 폭탄",
                telegraph = 0.7f,
                active = active,
                recovery = 0.4f,
                firstHitDelay = FirstHitDelay(sk, spec, active),
                hitCount = 1,
                damageScale = 1.5f,
                throwProjectile = bomb,
                throwSpeed = 9f,
                blastRadius = 1.4f,
                arcHeight = 2.0f,
                blastVfx = blast,
                throwBurst = true,
                hit = new HitData
                {
                    damageData = new DamageData(10f),
                    targetState = CombatState.Neutral,
                    nextState = CombatState.Knockback,
                    mode = KnockbackMode.AwayFromCaster,
                    pushDistance = 1.0f,
                    hitStunDuration = 0.4f,
                },
                telegraphClip = SpecialTelegraph,
                activeClip = SpecialActive,
            };

            SetPatterns(root, pattern);
            data.basicProjectile = bomb;
        }

        /// <summary>
        /// 발동 클립(젖힌 자세 → 끝)이 <paramref name="active"/>초로 늘어날 때, 판정 이벤트가 오는 시각.
        /// 이 지연만큼 판정(투척)을 미뤄야 칼이 닿는 · 폭탄이 손을 떠나는 그림과 맞는다.
        /// </summary>
        private static float FirstHitDelay(SpineSkeleton sk, Spec spec, float active)
        {
            SpineAnimation attack = sk.animations["attack"];
            float hit = attack.EventTime(spec.hitEvent);
            float raise = Mathf.Max(0f, hit - RaiseLead);
            float span = attack.duration - raise;
            return span > 0f ? (hit - raise) / span * active : 0f;
        }

        private static void SetPatterns(GameObject root, EnemyPattern pattern)
        {
            var action = root.GetComponent<EnemyPatternAction>();
            if (action == null) action = root.AddComponent<EnemyPatternAction>();
            action.SetPatterns(new[] { pattern });
            EditorUtility.SetDirty(action);
        }

        /// <summary>폭탄 투사체 — 기본 투사체를 복제해 그림만 폭탄으로 바꾼다.</summary>
        private static Projectile BuildBombProjectile(Spec spec)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BombProjectilePath) == null &&
                !AssetDatabase.CopyAsset(ProjectileBase, BombProjectilePath))
                throw new InvalidOperationException($"[Goblin] 투사체 복제 실패: {ProjectileBase}");

            var bombSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{spec.Images}/Bomb.png");
            if (bombSprite == null) throw new InvalidOperationException("[Goblin] Bomb.png 스프라이트가 없다");

            GameObject root = PrefabUtility.LoadPrefabContents(BombProjectilePath);
            try
            {
                Transform sprite = root.transform.Find("Sprite");
                var sr = sprite != null ? sprite.GetComponent<SpriteRenderer>() : null;
                if (sr == null) throw new InvalidOperationException("[Goblin] 투사체에 Sprite 렌더러가 없다");

                sr.sprite = bombSprite;
                sr.color = Color.white;

                // 화면에서 지름 약 0.4유닛. 스프라이트는 고블린 PPU로 임포트돼 있다.
                float height = bombSprite.bounds.size.y;
                float scale = height > 0f ? 0.4f / height : 1f;
                sprite.localScale = new Vector3(scale, scale, 1f);

                PrefabUtility.SaveAsPrefabAsset(root, BombProjectilePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            return AssetDatabase.LoadAssetAtPath<GameObject>(BombProjectilePath).GetComponent<Projectile>();
        }

        private static SkillVfx BlastVfx()
        {
            SkillVfx v = SkillVfx.Default;
            v.custom = true;
            v.impact = new Color(1f, 0.55f, 0.15f, 1f);
            v.shock = new Color(1f, 0.85f, 0.45f, 0.6f);
            v.scale = 1.6f;
            v.castClip = LoadOrCreateBombBurstVfx();
            v.hitClip = AssetDatabase.LoadAssetAtPath<VfxClip>(BlastVfxPath);
            return v;
        }

        /// <summary>
        /// 폭탄 폭발 중심 시트. 에셋이 이미 있으면 그대로 쓴다(전용 시트로 교체한 뒤 빌더가 덮어쓰지 않도록).
        /// 없으면 <c>VFX_TK_대지강타</c> 프레임을 복사해 <c>useSkillColor = true</c>로 만든다.
        /// </summary>
        private static VfxClip LoadOrCreateBombBurstVfx()
        {
            var existing = AssetDatabase.LoadAssetAtPath<VfxClip>(BombBurstVfxPath);
            if (existing != null) return existing;

            var src = AssetDatabase.LoadAssetAtPath<VfxClip>(BombBurstFallbackSourcePath);
            if (src == null) throw new InvalidOperationException($"[Goblin] 폭발 임시 시트가 없다: {BombBurstFallbackSourcePath}");

            var clip = ScriptableObject.CreateInstance<VfxClip>();
            clip.frames = src.frames != null ? (Sprite[])src.frames.Clone() : Array.Empty<Sprite>();
            clip.fps = src.fps;
            clip.loops = src.loops;
            clip.fitRadius = true;
            clip.scale = 1f;
            clip.heightOffset = src.heightOffset;
            clip.sortingOffset = src.sortingOffset;
            clip.rotateToFacing = false;
            clip.flipToFacing = false;
            clip.tint = Color.white;
            clip.useSkillColor = true;
            clip.fadeOut = src.fadeOut;

            AssetDatabase.CreateAsset(clip, BombBurstVfxPath);
            return clip;
        }

        private static void SetVfx(SerializedProperty p, SkillVfx v)
        {
            p.FindPropertyRelative("custom").boolValue = v.custom;
            p.FindPropertyRelative("impact").colorValue = v.impact;
            p.FindPropertyRelative("shock").colorValue = v.shock;
            p.FindPropertyRelative("scale").floatValue = v.scale;
            p.FindPropertyRelative("castClip").objectReferenceValue = v.castClip;
            p.FindPropertyRelative("hitClip").objectReferenceValue = v.hitClip;
        }

        // ── 데이터 ──────────────────────────────────────

        private static EnemyData LoadOrCreateData(Spec spec)
        {
            var data = AssetDatabase.LoadAssetAtPath<EnemyData>(spec.Data);
            if (data != null) return data;

            data = ScriptableObject.CreateInstance<EnemyData>();
            AssetDatabase.CreateAsset(data, spec.Data);
            return data;
        }

        /// <summary>
        /// 수치는 원본을 가리킨다(statSource). 칸에도 같은 값을 복사해 두는 건 인스펙터에서 읽기 위해서다 —
        /// 실제로 쓰는 값은 런타임에 원본에서 다시 읽는다(<see cref="EnemyData.Resolve"/>).
        /// </summary>
        private static void FillData(EnemyData data, Spec spec, EnemyData baseData)
        {
            data.enemyId = spec.enemyId;
            data.enemyName = spec.displayName;
            data.statSource = baseData;
            EnemyData.CopyStats(baseData, data);

            data.brain = baseData.brain;
            data.specialOnAttackTurn = true;
            data.specialRange = 0f;   // 평타 사거리 밖에서 따로 나가는 옛 규칙은 끈다
            data.specialInterval = baseData.attackInterval * SpecialEveryTurns;
            data.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.Prefab);

            EditorUtility.SetDirty(data);
        }

        // ── 스폰 연결 ───────────────────────────────────

        private static void WireSpawners(EnemyData dagger, EnemyData bomber)
        {
            foreach (string path in SpawnerPrefabs)
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var spawner = root.GetComponentInChildren<EnemySpawnService>(true);
                    if (spawner == null)
                    {
                        Debug.LogError($"[Goblin] {path}: EnemySpawnService가 없다");
                        continue;
                    }

                    spawner.ConfigureVariants(dagger, bomber, VariantChance);
                    EditorUtility.SetDirty(spawner);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }
    }
}
