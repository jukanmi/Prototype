// 튜토리얼 4씬 생성기. 메뉴 [Prototype/튜토리얼 씬 만들기].
//
// Stage_01 을 복제해 적 한 기짜리 웨이브 · 교관 NPC · TutorialScript 를 꽂는다.
// 이미 있는 씬은 건드리지 않는다 — 손으로 고친 배치를 덮어쓰지 않기 위해서다. 다시 만들려면 씬을 지우고 돌린다.
// 애셋(웨이브 · 훈련용 보스)은 매번 값을 다시 쓴다.

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Prototype
{
    public static class TutorialSceneBuilder
    {
        private const string TemplateScene = "Assets/Scenes/Level/Stage_01.unity";
        private const string SceneFolder = "Assets/Scenes/Tutorial";
        private const string WaveFolder = "Assets/Data/Waves";
        private const string NpcPrefab = "Assets/Prefabs/Player/NPC.prefab";
        private const string BossSource = "Assets/Data/Enemy/Enemy_Boss.asset";
        private const string BossTutorial = "Assets/Data/Enemy/Enemy_Boss_Tutorial.asset";

        private const float BossScale = 0.2f;
        private const string Speaker = "교관";

        private sealed class Spec
        {
            public EnemyRole role;
            public TutorialPause pause;
            public string prompt = "";
            public string[] intro = new string[0];
            public string[] afterSuccess = new string[0];
            public string[] afterClear = new string[0];
            public bool fillGauge;
            public string[] grantOnClear = new string[0];   // 스킬 애셋 경로
        }

        private static readonly Spec[] Specs =
        {
            new Spec
            {
                role = EnemyRole.Melee,
                intro = new[]
                {
                    "왔구나. 던전에 들어가기 전에 몸부터 풀고 가자.",
                    "{Move} 키로 움직일 수 있어. 위아래로도 움직일 수 있으니, 적과 같은 줄에 서야 공격이 맞아.",
                    "좌우 이동 키를 두 번 빠르게 누르면 달릴 수 있어.",
                    "공격은 {Attack} 키야. 연달아 누르면 콤보로 이어지고.",
                    "저기 고블린 한 마리가 오는군. 쓰러뜨리고 오른쪽으로 나가 봐.",
                },
            },
            new Spec
            {
                role = EnemyRole.Charger,
                pause = TutorialPause.ChargeImminent,
                prompt = "지금! {Dash} 키로 대시!",
                intro = new[]
                {
                    "이번엔 멧돼지야. 머리 위에 !가 뜨면 곧 돌진한다는 뜻이야.",
                    "돌진에 맞기 직전에 {Dash} 키로 대시하면 공격을 흘려 낼 수 있어. 이게 패링이야.",
                    "타이밍은 내가 알려 줄게. 화면이 멈추면 그때 바로 대시해.",
                },
                afterSuccess = new[]
                {
                    "좋아, 그 감각이야. 패링에 성공하면 게이지도 차오르지.",
                    "이제부터는 혼자 해 봐. 멧돼지를 쓰러뜨리고 오른쪽으로.",
                },
            },
            new Spec
            {
                role = EnemyRole.Ranged,
                pause = TutorialPause.ProjectileNear,
                prompt = "지금! {Jump} 키로 점프!",
                intro = new[]
                {
                    "저 녀석은 멀리서 화살을 쏴.",
                    "화살은 낮게 날아오니까 {Jump} 키로 점프해서 넘으면 돼.",
                    "이번에도 화면이 멈추면 바로 점프해.",
                },
                afterSuccess = new[]
                {
                    "잘 피했어. 이제 저 궁수를 처리해.",
                },
                // 총공격 편성은 싸움 밖에서만 열린다(AssaultRules.BattleNodeAllowsEdit) — 그래서 처치 뒤에 안내한다.
                grantOnClear = new[]
                {
                    "Assets/Data/Skills/SK_WZ사슬속박.asset",
                    "Assets/Data/Skills/SK_WR서릿발.asset",
                    "Assets/Data/Skills/SK_WR연격.asset",
                    "Assets/Data/Skills/SK_WZ마력화살.asset",
                },
                afterClear = new[]
                {
                    "이제 동료들 이야기를 해 볼까. 방금 동료들이 스킬을 넷 익혔어 — 사슬 속박, 서릿발, 연격, 마력 화살.",
                    "적을 때리거나 패링하면 게이지가 차고, 가득 차면 동료 넷이 한꺼번에 공격하는 총공격을 쓸 수 있어.",
                    "{BulletTime} 키를 누르면 총공격 순서를 편집할 수 있어. 누가 어떤 스킬을 쓸지 왼쪽부터 차례로 정해 두는 거야.",
                    "한번 열어서 살펴보고, 오른쪽으로 가.",
                },
            },
            new Spec
            {
                role = EnemyRole.Boss,
                fillGauge = true,
                intro = new[]
                {
                    "마지막이야. 진짜보다는 훨씬 약하게 해 뒀지만, 보스는 보스야.",
                    "보스는 가드가 있어서 평소엔 맞아도 경직되지 않아. 공격을 무시하고 그대로 밀고 들어오지.",
                    "계속 때려서 가드를 깨면 잠깐 무방비가 돼. 그때는 경직도 넉백도 먹히니까, 그 틈에 몰아쳐.",
                    "게이지는 미리 가득 채워 뒀어. {Assault} 키를 누르면 총공격이 나가.",
                    "동료들이 아까 정한 순서대로 몰아칠 거야. 그 틈에 평타로 마무리해.",
                },
                afterClear = new[]
                {
                    "해냈구나. 이걸로 훈련은 끝이야. 오른쪽으로 나가면 처음 화면으로 돌아가.",
                },
            },
        };

        [MenuItem("Prototype/튜토리얼 씬 만들기")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnemyData boss = BuildBossData();
            if (!AssetDatabase.IsValidFolder(SceneFolder))
                AssetDatabase.CreateFolder("Assets/Scenes", "Tutorial");

            var built = new List<string>();

            for (int i = 0; i < Specs.Length; i++)
            {
                WaveAsset wave = BuildWave(i, Specs[i].role);
                string next = i + 1 < Specs.Length ? SceneNames.Tutorials[i + 1] : SceneNames.MainMenu;
                string path = $"{SceneFolder}/{SceneNames.Tutorials[i]}.unity";

                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                {
                    Debug.Log($"[Tutorial] {path} 이미 있음 — 건너뜀(다시 만들려면 지우고 돌린다).");
                }
                else if (!AssetDatabase.CopyAsset(TemplateScene, path))
                {
                    Debug.LogError($"[Tutorial] {TemplateScene} → {path} 복제 실패.");
                    continue;
                }
                else
                {
                    BuildScene(path, Specs[i], wave, next, Specs[i].role == EnemyRole.Boss ? boss : null);
                }

                built.Add(path);
            }

            AddToBuildSettings(built);
            AssetDatabase.SaveAssets();

            if (built.Count > 0) EditorSceneManager.OpenScene(built[0]);
            Debug.Log($"[Tutorial] 완료 — 씬 {built.Count}개.");
        }

        // ── 애셋 ────────────────────────────────────────

        private static EnemyData BuildBossData()
        {
            var src = AssetDatabase.LoadAssetAtPath<EnemyData>(BossSource);
            if (src == null)
            {
                Debug.LogError($"[Tutorial] {BossSource} 없음 — 훈련용 보스를 못 만든다.");
                return null;
            }

            var data = AssetDatabase.LoadAssetAtPath<EnemyData>(BossTutorial);
            if (data == null)
            {
                AssetDatabase.CopyAsset(BossSource, BossTutorial);
                data = AssetDatabase.LoadAssetAtPath<EnemyData>(BossTutorial);
            }

            // 원본 값에서 매번 다시 계산한다 — 사본 값에 곱하면 돌릴 때마다 줄어든다.
            data.hp = src.hp * BossScale;
            data.atk = src.atk * BossScale;
            data.enemyName = src.enemyName + " (훈련)";
            EditorUtility.SetDirty(data);
            return data;
        }

        private static WaveAsset BuildWave(int index, EnemyRole role)
        {
            string path = $"{WaveFolder}/Tut_{index + 1:00}.asset";

            var wave = AssetDatabase.LoadAssetAtPath<WaveAsset>(path);
            if (wave == null)
            {
                wave = ScriptableObject.CreateInstance<WaveAsset>();
                AssetDatabase.CreateAsset(wave, path);
            }

            wave.label = $"튜토리얼 {index + 1} — {role} 1기";
            wave.advance = WaveAdvance.AllCleared;
            wave.attackTokens = 1;
            // 대사가 끝나고 한숨 돌린 뒤 나온다.
            wave.spawns = new[] { WaveSpawnEntry.Auto(role, SpawnSide.Right, appearAt: 1f) };
            wave.reinforceInterval = 0f;
            wave.reinforceCap = 0;
            EditorUtility.SetDirty(wave);
            return wave;
        }

        // ── 씬 ──────────────────────────────────────────

        private static void BuildScene(string path, Spec spec, WaveAsset wave, string nextScene, EnemyData boss)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            var board = Object.FindAnyObjectByType<StageWaveBoard>();
            if (board != null)
            {
                Undo.RecordObject(board, "Tutorial wave");
                board.Configure(new[] { new StageEncounter { content = wave, trigger = EncounterTrigger.Immediate } });
                EditorUtility.SetDirty(board);
            }
            else Debug.LogError($"[Tutorial] {path}: StageWaveBoard 없음.");

            var flow = Object.FindAnyObjectByType<BattleSceneController>();
            if (flow != null) SetField(flow, "tutorialNextScene", p => p.stringValue = nextScene);
            else Debug.LogError($"[Tutorial] {path}: BattleSceneController 없음.");

            var spawner = Object.FindAnyObjectByType<EnemySpawnService>();
            if (spawner != null)
            {
                if (boss != null) SetField(spawner, "bossData", p => p.objectReferenceValue = boss);

                // 튜토리얼은 정해진 적으로 조작을 가르친다. 변형 적(단도 · 폭탄 고블린)이 섞이면
                // 교관 대사와 다른 적이 나온다.
                SetField(spawner, "variantChance", p => p.floatValue = 0f);
            }
            else Debug.LogError($"[Tutorial] {path}: EnemySpawnService 없음.");

            Npc npc = PlaceNpc();

            var go = new GameObject("Tutorial");
            var script = go.AddComponent<TutorialScript>();
            var so = new SerializedObject(script);
            so.FindProperty("npc").objectReferenceValue = npc;
            so.FindProperty("pause").enumValueIndex = (int)spec.pause;
            so.FindProperty("fillGauge").boolValue = spec.fillGauge;
            so.ApplyModifiedPropertiesWithoutUndo();

            ApplyText(script, npc, spec);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Tutorial] {path} 생성 — {spec.role}, 다음 {nextScene}");
        }

        /// <summary>방 왼쪽에 교관을 세운다. 플레이어는 왼쪽에서 들어오고 적은 오른쪽에서 나온다.</summary>
        private static Npc PlaceNpc()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NpcPrefab);
            if (prefab == null)
            {
                Debug.LogError($"[Tutorial] {NpcPrefab} 없음 — NPC 없이 만든다(대사 없음).");
                return null;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = "NPC_교관";
            go.transform.position = new Vector3(-4.5f, 0f, 1.5f);

            var npc = go.GetComponent<Npc>();
            var so = new SerializedObject(npc);
            so.FindProperty("facing").vector3Value = Vector3.right;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (go.TryGetComponent(out Interactable interact))
                SetField(interact, "label", p => p.stringValue = Speaker);

            return npc;
        }

        /// <summary>
        /// 대사 · 정지 문구 · 보상 스킬을 씬에 쓴다. 키는 <c>{Attack}</c> 같은 토큰으로 적는다 —
        /// <see cref="TutorialScript"/>가 띄울 때 지금 키 설정으로 바꾼다.
        /// </summary>
        private static void ApplyText(TutorialScript script, Npc npc, Spec spec)
        {
            var so = new SerializedObject(script);
            so.FindProperty("pausePrompt").stringValue = spec.prompt;
            SetArray(so.FindProperty("afterSuccessLines"), spec.afterSuccess);
            SetArray(so.FindProperty("afterClearLines"), spec.afterClear);
            SetSkills(so.FindProperty("grantOnClear"), spec.grantOnClear);
            so.ApplyModifiedPropertiesWithoutUndo();

            if (npc == null) return;

            var nso = new SerializedObject(npc);
            SetArray(nso.FindProperty("lines"), spec.intro);
            nso.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(npc);
        }

        /// <summary>
        /// 이미 만든 튜토리얼 씬의 대사만 이 파일 값으로 다시 쓴다. 배치 · 웨이브 · 보스 연결은 건드리지 않는다.
        /// </summary>
        [MenuItem("Prototype/튜토리얼 대사 다시 쓰기")]
        public static void RewriteText()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            for (int i = 0; i < Specs.Length; i++)
            {
                string path = $"{SceneFolder}/{SceneNames.Tutorials[i]}.unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;

                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var script = Object.FindAnyObjectByType<TutorialScript>();
                if (script == null)
                {
                    Debug.LogError($"[Tutorial] {path}: TutorialScript 없음.");
                    continue;
                }

                var npc = new SerializedObject(script).FindProperty("npc").objectReferenceValue as Npc;
                ApplyText(script, npc, Specs[i]);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Tutorial] {path} 대사 다시 씀");
            }
        }

        private static void SetField(Object target, string field, System.Action<SerializedProperty> set)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogError($"[Tutorial] {target.GetType().Name}.{field} 필드 없음.");
                return;
            }

            set(p);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(SerializedProperty p, string[] values)
        {
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).stringValue = values[i];
        }

        private static void SetSkills(SerializedProperty p, string[] paths)
        {
            p.arraySize = paths.Length;
            for (int i = 0; i < paths.Length; i++)
            {
                var skill = AssetDatabase.LoadAssetAtPath<SkillData>(paths[i]);
                if (skill == null) Debug.LogError($"[Tutorial] 스킬 애셋 없음: {paths[i]}");
                p.GetArrayElementAtIndex(i).objectReferenceValue = skill;
            }
        }

        private static void AddToBuildSettings(List<string> paths)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            foreach (string path in paths)
                if (!scenes.Any(s => s.path == path)) scenes.Add(new EditorBuildSettingsScene(path, true));

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
