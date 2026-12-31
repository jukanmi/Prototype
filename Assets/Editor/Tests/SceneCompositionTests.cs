using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Prototype.Tests
{
    /// <summary>
    /// 스테이지 씬이 <b>파티를 들고 있지 않은지</b> 본다. 이 리팩터링의 회귀 방지 자리다.
    ///
    /// 이게 없으면 여섯 달 뒤에 누가 씬에 <c>Ally</c> 하나를 끌어다 놓고, 그 씬만
    /// 동료가 다섯 명이 되며, 증상은 "그 스테이지에서만 덱이 20장"으로 나온다.
    ///
    /// <b>씬을 열었다 닫는 테스트</b>라 다른 EditMode 테스트보다 느리다. 그 값은 한다 —
    /// 여기서 잡는 종류의 오류는 플레이로만 발견되고, 발견되는 곳이 원인에서 멀다.
    /// </summary>
    public class SceneCompositionTests
    {
        /// <summary>검사 대상.</summary>
        private static readonly string[] StageScenes =
        {
            "Assets/Scenes/Level/Stage_01.unity",
            "Assets/Scenes/Level/Stage_02.unity",
            "Assets/Scenes/Level/Stage_03.unity",
            "Assets/Scenes/Level/Stage_04.unity",
            "Assets/Scenes/Level/Stage_05.unity",
            "Assets/Scenes/Level/S01_N01.unity",
            "Assets/Scenes/Level/S01_N02A.unity",
            "Assets/Scenes/Level/S01_N02B.unity",
            "Assets/Scenes/Level/S01_N03A.unity",
            "Assets/Scenes/Level/S01_N03B.unity",
            "Assets/Scenes/Level/S01_N04.unity",
            "Assets/Scenes/Level/S01_N05.unity",
            "Assets/Scenes/Level/S01_N05E.unity",
            "Assets/Scenes/Level/Stage_Boss.unity",
            "Assets/Scenes/Level/Stage_Mini.unity",
            "Assets/Scenes/Level/Stage_Training.unity",
        };

        private string reopen;

        [SetUp]
        public void SetUp() => reopen = SceneManager.GetActiveScene().path;

        [TearDown]
        public void TearDown()
        {
            // 테스트가 씬을 갈아치웠으므로 원래 자리로 돌려놓는다.
            if (!string.IsNullOrEmpty(reopen) && reopen != SceneManager.GetActiveScene().path)
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
        }

        private static IEnumerable<string> Scenes()
        {
            foreach (string path in StageScenes)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                    yield return path;
        }

        private static Scene Open(string path) => EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

        /// <summary>이 컴포넌트가 BattleInput 프리팹 안에 있는가.</summary>
        private static bool InsideHost(Component c)
            => c != null && c.GetComponentInParent<PartyAssembler>(true) != null;

        // ── 파티는 씬에 없어야 한다 ──────────────────────

        [Test]
        public void Stages_DoNotOwnPartyBodies()
        {
            foreach (string path in Scenes())
            {
                Open(path);

                foreach (Player p in Object.FindObjectsByType<Player>(FindObjectsInactive.Include))
                    Assert.That(InsideHost(p), Is.True,
                        $"{path} 에 씬 소유 Player '{p.name}' 가 남아 있다 — " +
                        "'Prototype ▸ 파티 - 2단계: 씬 마이그레이션'을 돌릴 것.");

                foreach (Ally a in Object.FindObjectsByType<Ally>(FindObjectsInactive.Include))
                    Assert.That(InsideHost(a), Is.True,
                        $"{path} 에 씬 소유 Ally '{a.name}' 가 남아 있다 — " +
                        "동료가 다섯 명이 되고 덱이 20장이 된다.");
            }
        }

        /// <summary>
        /// 전투 관제탑이 둘 돌면 두 <see cref="CombatCoordinator"/>가 같은
        /// <see cref="RunProgression"/>에 씨를 뿌리고 서로를 덮는다.
        /// </summary>
        [Test]
        public void Stages_HaveExactlyOneDeckOwner()
        {
            foreach (string path in Scenes())
            {
                Open(path);

                CombatCoordinator[] found = Object.FindObjectsByType<CombatCoordinator>(
                    FindObjectsInactive.Include);

                Assert.That(found.Length, Is.EqualTo(1),
                    $"{path} 의 CombatCoordinator 가 {found.Length}개다 — 정확히 1개여야 한다.");
                Assert.That(InsideHost(found[0]), Is.True,
                    $"{path} 의 CombatCoordinator 가 BattleInput 밖에 있다 — " +
                    "씬의 CombatManager 인스턴스를 제거할 것.");
            }
        }

        // ── 호스트 ──────────────────────────────────────

        [Test]
        public void Stages_HaveExactlyOneHostAtOrigin()
        {
            foreach (string path in Scenes())
            {
                Open(path);

                PartyAssembler[] hosts = Object.FindObjectsByType<PartyAssembler>(
                    FindObjectsInactive.Include);

                Assert.That(hosts.Length, Is.EqualTo(1),
                    $"{path} 의 BattleInput 이 {hosts.Length}개다.");

                Transform t = hosts[0].transform;

                Assert.That(t.position, Is.EqualTo(Vector3.zero),
                    $"{path} 의 BattleInput 이 원점에 있지 않다 ({t.position}) — " +
                    "출구 판정이 월드 x 를 읽으므로 스테이지가 안 넘어간다.");
                Assert.That(t.localScale, Is.EqualTo(Vector3.one),
                    $"{path} 의 BattleInput 배율이 1이 아니다 — 히트박스가 통째로 어긋난다.");
            }
        }

        // ── 아레나 배선 ─────────────────────────────────

        /// <summary>
        /// 아레나 구간마다 짝이 되는 <b>자리 붙은 조우</b>가 있어야 하고,
        /// 그 씬이 <see cref="EnemySpawnService"/>와 <see cref="StageDirector"/>를 들고 있어야 한다.
        ///
        /// <b>이 검사가 없어서 스테이지 2·5에서 적이 통째로 안 나왔다.</b> 관리자들을
        /// 프리팹으로 만드는 순간 씬 오브젝트를 가리키던 참조가 함께 끊겼는데(프리팹 에셋은
        /// 씬 오브젝트를 참조할 수 없다), 구간 경계는 프리팹에 남아 있어서
        /// <b>카메라 락은 정상으로 걸렸다</b> — 방도 문도 멀쩡하고 적만 없었다.
        ///
        /// 구간(<see cref="StageRunner"/>)과 조우(<see cref="StageWaveBoard"/>)는 이제 서로 다른
        /// 두 목록이다. 카메라가 잠기는 곳과 적이 나오는 곳이 어긋나면 <b>빈 방이 한 번 닫힌다</b> —
        /// 그 어긋남을 잡는 자리가 여기다.
        /// </summary>
        [Test]
        public void ArenaStages_HaveAnEncounterForEverySection()
        {
            foreach (string path in Scenes())
            {
                Open(path);

                var runner = Object.FindAnyObjectByType<StageRunner>();
                if (runner == null) continue;   // 웨이브 스테이지 — 구간이 없는 게 정상이다

                Assert.That(Object.FindAnyObjectByType<EnemySpawnService>(), Is.Not.Null,
                    $"{path} 에 EnemySpawnService 가 없다 — 조우가 열려도 적이 안 나온다.");

                Assert.That(Object.FindAnyObjectByType<StageDirector>(), Is.Not.Null,
                    $"{path} 에 StageDirector 가 없다 — 조우가 한 번도 안 열린다.");

                StageWaveBoard board = Object.FindAnyObjectByType<StageWaveBoard>();
                Assert.That(board, Is.Not.Null, $"{path} 에 StageWaveBoard 가 없다.");

                int sited = 0;
                for (int i = 0; i < board.WaveCount; i++)
                    if (board.EncounterAt(i).HasSite) sited++;

                foreach (StageSection section in runner.Sections)
                {
                    if (section.kind != SectionKind.Arena) continue;

                    bool matched = false;
                    for (int i = 0; i < board.WaveCount; i++)
                    {
                        EncounterSite site = board.EncounterAt(i).site;
                        if (site != null && Mathf.Approximately(site.TriggerLine, section.minX))
                            matched = true;
                    }

                    Assert.That(matched, Is.True,
                        $"{path} 의 아레나 구간(왼쪽 경계 {section.minX:0.##})에 맞는 " +
                        "조우가 없다 — 그 방은 카메라만 잠기고 적이 안 나온다.");
                }

                Assert.That(sited, Is.GreaterThan(0),
                    $"{path} 에 자리 붙은 조우가 하나도 없다.");
            }
        }

        // ── 카메라 ──────────────────────────────────────

        /// <summary>
        /// 스테이지 카메라는 <b>두 형태 중 하나</b>여야 한다:
        /// <list type="number">
        /// <item><c>CameraFollow</c>가 <b>꺼져 있다</b> — 방 하나가 한 화면인 아이작 구도.
        /// 카메라 자리는 씬에 구워져 있고 아무도 안 건드린다(웨이브 스테이지).</item>
        /// <item><c>CameraFollow</c>가 켜져 있고 <b>경계를 아는 쪽이 있다</b> —
        /// <see cref="StageBounds"/>(아레나 스테이지), 방(<see cref="StageRoom"/>, 웨이브 스테이지),
        /// 인스펙터의 min/max 중 하나.</item>
        /// </list>
        ///
        /// 켜져 있는데 경계가 없으면 카메라가 방 밖을 그대로 보여 준다. 그 상태는
        /// "왜 벽 너머가 보이지"로만 드러나고 원인이 카메라 설정이라는 단서가 없다.
        ///
        /// <b>이 검사가 없어서 실제로 한 번 깨졌다.</b> <c>CameraAnchor</c>가 꺼진
        /// <c>CameraFollow</c>를 <c>null</c>이 아니라는 이유로 잡아 <c>SnapToTarget</c>을
        /// 불렀고, 1스테이지 카메라가 파티 스폰 자리로 3유닛 끌려갔다.
        /// </summary>
        [Test]
        public void Stages_CameraIsEitherFixedOrBounded()
        {
            foreach (string path in Scenes())
            {
                Open(path);

                foreach (CameraFollow follow in Object.FindObjectsByType<CameraFollow>(
                             FindObjectsInactive.Include))
                {
                    if (!follow.enabled) continue;   // 고정 구도 — 정상이다

                    bool hasBounds = Object.FindAnyObjectByType<StageBounds>() != null
                                     || Object.FindAnyObjectByType<StageRoom>() != null;

                    var so = new SerializedObject(follow);
                    float min = so.FindProperty("minX").floatValue;
                    float max = so.FindProperty("maxX").floatValue;

                    Assert.That(hasBounds || max > min, Is.True,
                        $"{path} 의 CameraFollow 가 켜져 있는데 경계를 아는 쪽이 없다 — " +
                        "StageBounds · StageRoom 을 놓거나 minX/maxX 를 채울 것. 지금은 방 밖이 그대로 보인다.");
                }
            }
        }

        // ── 스폰 자리 ───────────────────────────────────

        /// <summary>
        /// 자리가 없으면 <see cref="PartySpawnPoint.Fallback"/>으로 떨어진다. 게임은 돌지만
        /// 방마다 시작 지점이 다른 게 정상이므로, 없다는 것 자체가 마이그레이션 누락 신호다.
        /// </summary>
        [Test]
        public void Stages_HaveExactlyOneSpawnPoint()
        {
            foreach (string path in Scenes())
            {
                Open(path);

                PartySpawnPoint[] points = Object.FindObjectsByType<PartySpawnPoint>(
                    FindObjectsInactive.Include);

                Assert.That(points.Length, Is.EqualTo(1),
                    $"{path} 의 PartySpawnPoint 가 {points.Length}개다 — 정확히 1개여야 한다.");
            }
        }
    }
}
