using System.Collections.Generic;
using NUnit.Framework;
using Prototype.EditorTools;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Prototype.Tests
{
    /// <summary>
    /// 보스 애셋이 실제로 쓸 수 있는 상태인지 검증한다.
    /// 프리팹 배선은 컴파일로 안 잡히는 실수가 가장 많이 나는 곳이다.
    ///
    /// 프리팹 생성기(<c>BossPrefabBuilder</c>)를 지운 뒤로는 <b>커밋된 애셋을 그대로</b>
    /// 검사한다 — 프리팹을 손으로 고치므로 이 검사가 배선 실수를 잡는 유일한 그물이다.
    /// 기대값은 빌더가 쥐고 있던 상수를 여기 인라인했다.
    /// </summary>
    public class BossPrefabTests
    {
        private const string PrefabPath = "Assets/Prefabs/Enemy/Enemy_Boss.prefab";
        private const string DataPath = "Assets/Data/Enemy/Enemy_Boss.asset";
        private const string BrainPath = "Assets/Data/Enemy/Brain_Boss.asset";
        private const string ControllerPath = "Assets/Data/Animation/BossAnimator.controller";
        private const string SheetFolder = "Assets/Art/Character/BossWarrior";

        // ── 프리팹에 박혀 있어야 할 값 (옛 BossPrefabBuilder 상수) ──
        private const string BasicHitboxName = "Attack";
        private const string WideHitboxName = "WideHitbox";
        private const string RadialHitboxName = "RadialHitbox";
        private const float RadialHitboxRadius = 3.2f;

        // 보스 아트(시트 슬라이스 · 클립 · 컨트롤러)는 다 굽고 빌더를 지웠다. 아래 값은 그때 구운 그대로다:
        // 시트 한 칸 150px, 발이 칸 바닥에서 55px, PPU 18, 서 있는 키 41px.
        private const float FootPivotY = 55f / 150f;
        private const int PixelsPerUnit = 18;
        private const float StandingHeight = 41f / PixelsPerUnit;

        private static GameObject Prefab()
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(go, Is.Not.Null, $"{PrefabPath} 가 없다");
            return go;
        }

        // ── 패턴 표 자체의 규약 ──────────────────────────
        // 아트 빌더와 프리팹 빌더가 이 표 하나를 나눠 읽는다. 표가 깨지면 둘 다 조용히 어긋난다.

        [Test]
        public void Table_EveryPatternHasPositiveDurations()
        {
            foreach (BossPatternTable.Entry e in BossPatternTable.All)
            {
                Assert.That(e.active, Is.GreaterThan(0f), $"{e.label}: 발동 길이가 0이면 클립 fps를 나눌 수 없다");
                Assert.That(e.telegraph, Is.GreaterThan(0f), $"{e.label}: 예고가 없으면 피할 방법이 없다");
                Assert.That(e.recovery, Is.GreaterThan(0f), $"{e.label}: 후딜이 없으면 반격할 창이 없다");
                Assert.That(e.ActiveFps, Is.GreaterThan(0f));
            }
        }

        [Test]
        public void Table_EveryPatternHitsAtLeastOnce()
        {
            foreach (BossPatternTable.Entry e in BossPatternTable.All)
            {
                Assert.That(e.hitCount, Is.GreaterThanOrEqualTo(1), $"{e.label}: 타격 횟수");
                Assert.That(e.hitDuration, Is.GreaterThan(0f), $"{e.label}: 판정 지속");
                Assert.That(e.damageScale, Is.GreaterThan(0f), $"{e.label}: 데미지 배율");
            }
        }

        /// <summary>연타는 마지막 타격까지 발동 구간 안에 들어와야 한다.</summary>
        [Test]
        public void Table_MultiHitPatternsFitInsideActiveWindow()
        {
            foreach (BossPatternTable.Entry e in BossPatternTable.All)
            {
                if (e.hitCount <= 1) continue;

                float last = EnemyPatternAction.HitTime(e.active, e.hitCount - 1, e.hitCount);
                Assert.That(last + e.hitDuration, Is.LessThanOrEqualTo(e.active + 0.0001f),
                            $"{e.label}: 마지막 타격이 발동 구간을 넘어간다");
            }
        }

        [Test]
        public void Table_EveryRuleHasUsableRange()
        {
            foreach (BossPatternTable.Entry e in BossPatternTable.All)
            {
                Assert.That(e.maxRange, Is.GreaterThan(e.minRange), $"{e.label}: 사거리 구간이 비어 있다");
                Assert.That(e.cooldown, Is.GreaterThan(0f), $"{e.label}: 쿨이 0이면 매 프레임 다시 나간다");
                Assert.That(e.maxHealthRatio, Is.InRange(0f, 1f), $"{e.label}: 체력 조건");
            }
        }

        /// <summary>
        /// 전진하는 패턴이 접촉으로 안 끊기면 벽에 처박은 채로 발동 시간 내내 밀고 있는다.
        /// </summary>
        [Test]
        public void Table_AdvancingPatternsCancelOnContact()
        {
            foreach (BossPatternTable.Entry e in BossPatternTable.All)
                if (e.advanceSpeed > 0f)
                    Assert.That(e.cancelOnContact, Is.True, $"{e.label}: 전진하는데 접촉 취소가 꺼져 있다");
        }

        /// <summary>1회성 버프 패턴은 되돌리는 경로가 없다. 조건 없이 반복되면 수치가 발산한다.</summary>
        [Test]
        public void Table_BuffPatternsAreOnceAndGated()
        {
            foreach (BossPatternTable.Entry e in BossPatternTable.All)
            {
                bool buffs = e.attackPowerScale > 1f || e.moveSpeedScale > 1f
                             || (e.attackIntervalScale > 0f && e.attackIntervalScale < 1f);
                if (!buffs) continue;

                Assert.That(e.once, Is.True, $"{e.label}: 버프 패턴인데 1회성이 아니다");
                Assert.That(e.maxHealthRatio, Is.GreaterThan(0f), $"{e.label}: 버프 패턴에 체력 조건이 없다");
            }
        }

        [Test]
        public void Table_AnimatorStateNamesAreUnique()
        {
            var seen = new HashSet<string>();

            foreach (BossPatternTable.Entry e in BossPatternTable.All)
            {
                Assert.That(seen.Add(e.state), Is.True, $"발동 상태 이름 중복: {e.state}");
                Assert.That(seen.Add(e.windupState), Is.True, $"예고 상태 이름 중복: {e.windupState}");

                // 비어 있으면 예고 클립으로 떨어진다 — 그건 중복이 아니라 정상이다.
                if (!string.IsNullOrEmpty(e.chargeState))
                    Assert.That(seen.Add(e.chargeState), Is.True, $"차징 상태 이름 중복: {e.chargeState}");
            }
        }

        [Test]
        public void Table_EverySheetExists()
        {
            foreach (BossPatternTable.Entry e in BossPatternTable.All)
                Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>($"{SheetFolder}/{e.sheet}.png"),
                            Is.Not.Null, $"{e.label}: 시트 {e.sheet}.png 가 없다");
        }

        // ── 슬라이스 · 피벗 ─────────────────────────────

        /// <summary>
        /// 시트 안 캐릭터는 셀 바닥에 붙어 있지 않다. 피벗을 (0.5, 0)으로 두면
        /// BeltScrollView가 그 여백까지 바닥으로 쳐서 보스가 공중에 뜬 채 걸어 다닌다.
        /// </summary>
        [Test]
        public void Sprites_PivotSitsAtTheFeet_NotCellBottom()
        {
            Sprite first = FirstSprite($"{SheetFolder}/Idle.png");

            Assert.That(first, Is.Not.Null, "Idle.png 슬라이스 결과가 없다");
            Assert.That(first.pivot.y, Is.GreaterThan(1f), "피벗이 셀 바닥에 붙어 있다 — 보스가 뜬다");
            Assert.That(first.pivot.y / first.rect.height,
                        Is.EqualTo(FootPivotY).Within(0.001f));
            Assert.That(first.pivot.x / first.rect.width, Is.EqualTo(0.5f).Within(0.001f));
        }

        [Test]
        public void Sprites_UseBossPixelsPerUnit()
        {
            Sprite first = FirstSprite($"{SheetFolder}/Idle.png");

            Assert.That(first.pixelsPerUnit, Is.EqualTo(PixelsPerUnit).Within(0.001f));
        }

        /// <summary>보스가 동료만 하면 보스로 안 읽힌다. 동료는 약 1.36유닛이다.</summary>
        [Test]
        public void Boss_IsTallerThanAnAlly()
        {
            Assert.That(StandingHeight, Is.GreaterThan(1.8f));
        }

        private static Sprite FirstSprite(string sheetPath)
        {
            Sprite best = null;
            int bestIndex = int.MaxValue;

            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(sheetPath))
            {
                if (!(o is Sprite s)) continue;

                int at = s.name.LastIndexOf('_');
                int index = at >= 0 && int.TryParse(s.name.Substring(at + 1), out int n) ? n : 0;
                if (index >= bestIndex) continue;

                bestIndex = index;
                best = s;
            }

            return best;
        }

        // ── 애니메이터 ──────────────────────────────────

        [Test]
        public void Controller_HasEveryStateTheCodeAsksFor()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.That(controller, Is.Not.Null, "BossAnimator.controller 가 없다");

            var states = new HashSet<string>();
            foreach (ChildAnimatorState s in controller.layers[0].stateMachine.states)
                states.Add(s.state.name);

            // EntityAnimator가 상태 클래스 이름으로 찾는 것들.
            foreach (string required in new[] { "Idle", "Move", "Attack", "Hit", "Dead" })
                Assert.That(states, Contains.Item(required), $"상태 '{required}' 가 없다");

            // EnemyPatternAction이 이름으로 재생하는 것들.
            foreach (BossPatternTable.Entry e in BossPatternTable.All)
            {
                Assert.That(states, Contains.Item(e.state), $"{e.label}: 발동 상태가 없다");
                Assert.That(states, Contains.Item(e.windupState), $"{e.label}: 예고 상태가 없다");

                if (!string.IsNullOrEmpty(e.chargeState))
                    Assert.That(states, Contains.Item(e.chargeState), $"{e.label}: 차징 상태가 없다");
            }
        }

        /// <summary>발동 클립이 발동 구간보다 길면 칼이 다 나가기 전에 판정이 끝나 있다.</summary>
        [Test]
        public void Controller_ActiveClipMatchesActiveWindow()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

            foreach (ChildAnimatorState s in controller.layers[0].stateMachine.states)
            {
                BossPatternTable.Entry? match = null;
                foreach (BossPatternTable.Entry e in BossPatternTable.All)
                    if (e.state == s.state.name) match = e;

                if (match == null) continue;

                var clip = s.state.motion as AnimationClip;
                Assert.That(clip, Is.Not.Null, $"{s.state.name}: 클립이 안 물려 있다");
                // 휘두르지 않는 패턴(격노의 포효)은 시트를 안 굽고 손으로 만든 클립이다. fps는 자유고 길이만 맞으면 된다.
                if (!match.Value.sheet.StartsWith("Attack"))
                {
                    Assert.That(clip.length, Is.EqualTo(match.Value.active).Within(0.02f),
                                $"{s.state.name}: 클립 길이와 발동 길이가 다르다");
                    continue;
                }

                // 4프레임(0 ~ active)을 ActiveFps(= 3 / active)로 굽기 때문에 마지막 홀드 샘플 1프레임이 더해져 length = active + 1 / ActiveFps.
                float expectedLength = match.Value.active + 1f / match.Value.ActiveFps;
                Assert.That(clip.frameRate, Is.EqualTo(match.Value.ActiveFps).Within(0.01f),
                            $"{s.state.name}: 클립 fps와 ActiveFps가 다르다");
                Assert.That(clip.length, Is.EqualTo(expectedLength).Within(0.02f),
                            $"{s.state.name}: 클립 길이와 발동 길이가 다르다");
            }
        }

        // ── 프리팹 ──────────────────────────────────────

        [Test]
        public void Prefab_HasCoreComponents()
        {
            GameObject go = Prefab();

            Assert.That(go.GetComponent<Enemy>(), Is.Not.Null, "Enemy 없음");
            Assert.That(go.GetComponent<EnemyControl>(), Is.Not.Null, "EnemyControl 없음");
            Assert.That(go.GetComponent<Physics>(), Is.Not.Null, "Physics 없음");
            Assert.That(go.GetComponent<Combat>(), Is.Not.Null, "Combat 없음");
            Assert.That(go.GetComponent<EnemyPatternAction>(), Is.Not.Null, "패턴 실행기 없음");
        }

        /// <summary>한 Entity에 특수 실행기는 하나뿐이다. 둘이면 인덱스가 어느 쪽 것인지 알 수 없다.</summary>
        [Test]
        public void Prefab_HasExactlyOneSpecialAction()
        {
            GameObject go = Prefab();

            Assert.That(go.GetComponents<IEnemySpecialAction>().Length, Is.EqualTo(1));
        }

        [Test]
        public void Prefab_HasNoMissingScript()
        {
            foreach (Component c in Prefab().GetComponentsInChildren<Component>(true))
                Assert.That(c, Is.Not.Null, "missing script가 있다");
        }

        [Test]
        public void Prefab_PatternCountMatchesTable()
        {
            var action = Prefab().GetComponent<EnemyPatternAction>();

            Assert.That(action.Count, Is.EqualTo(BossPatternTable.All.Length));
        }

        /// <summary>
        /// 차징 수치가 실행기까지 안 내려가면 차징기가 그냥 조금 느린 평범한 패턴이 된다 —
        /// 게이지도 안 뜨고 때려서 늦출 수도 없는데, 로그로는 정상으로 보인다.
        /// </summary>
        [Test]
        public void Prefab_ChargeFieldsReachTheAction()
        {
            EnemyPattern[] patterns = Prefab().GetComponent<EnemyPatternAction>().Patterns;

            for (int i = 0; i < patterns.Length; i++)
            {
                BossPatternTable.Entry e = BossPatternTable.All[i];

                Assert.That(patterns[i].chargeTime, Is.EqualTo(e.chargeTime).Within(0.0001f),
                            $"{e.label}: 차징 길이 미배선");
            }
        }

        /// <summary>회의 결정: 적의 전조는 0.4초. 이보다 짧은 패턴은 보고 피할 수 없다. 더 긴 예고는 막지 않는다.</summary>
        [Test]
        public void EnemyPrefabs_PatternsWarnAtLeastFourTenths()
        {
            const float minTelegraph = 0.4f;
            int seen = 0;

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Enemy" }))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var action = go.GetComponent<EnemyPatternAction>();
                if (action == null) continue;

                foreach (EnemyPattern p in action.Patterns)
                {
                    seen++;
                    Assert.That(p.telegraph, Is.GreaterThanOrEqualTo(minTelegraph - 0.0001f), $"{go.name} '{p.label}'");
                }
            }

            Assert.That(seen, Is.GreaterThan(0), "패턴을 하나도 못 읽었다");
        }

        /// <summary>평타 선딜도 같은 0.4초 규칙을 따른다. 패턴만 검사하던 동안 보스 평타가 0.18초로 남아 있었다.</summary>
        [Test]
        public void Enemies_BasicAttackWarnsAtLeastFourTenths()
        {
            const float minWindup = 0.4f;
            int seen = 0;

            foreach (string guid in AssetDatabase.FindAssets("t:EnemyData", new[] { "Assets/Data/Enemy" }))
            {
                var data = AssetDatabase.LoadAssetAtPath<EnemyData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data.brain == null || !data.brain.Attacks || data.prefab == null) continue;   // 허수아비는 안 때린다

                var profile = data.prefab.GetComponentInChildren<BasicAttackProfile>(true);
                if (profile == null) continue;

                for (int i = 0; i < profile.StageCount; i++)
                {
                    seen++;
                    Assert.That(profile.TimingFor(i).windup, Is.GreaterThanOrEqualTo(minWindup - 0.0001f),
                                $"{data.name} 평타 {i + 1}타");
                }
            }

            Assert.That(seen, Is.GreaterThan(0), "평타를 하나도 못 읽었다");
        }

        /// <summary>
        /// 둘레 판정은 제자리 패턴만 쓴다. 전진하면 구가 쓸고 간 자리 전체가 위험 구역인데
        /// 표시는 원 하나만 그리므로 "표시 밖인데 맞았다"가 된다.
        /// </summary>
        [Test]
        public void Table_RadialPatternsDoNotAdvance()
        {
            foreach (BossPatternTable.Entry e in BossPatternTable.All)
            {
                if (e.hitboxKind != BossPatternTable.HitboxKind.Radial) continue;

                Assert.That(e.advanceSpeed, Is.EqualTo(0f), $"{e.label}: 둘레 판정인데 전진한다");
            }
        }

        /// <summary>차징기가 하나는 있어야 가드 시스템에 몰아칠 이유가 생긴다.</summary>
        [Test]
        public void Table_HasAChargePattern()
        {
            int charging = 0;
            foreach (BossPatternTable.Entry e in BossPatternTable.All)
                if (e.chargeTime > 0f) charging++;

            Assert.That(charging, Is.GreaterThan(0), "차징 패턴이 하나도 없다");
        }

        /// <summary>
        /// 지연이 0인 차징기는 때려도 안 밀린다 — 가드브레이크 말고는 손쓸 방법이 없어져
        /// "몰아치면 늦출 수 있다"는 규칙이 화면에서 사라진다.
        /// </summary>
        /// <summary>히트박스가 안 물리면 평타 히트박스로 떨어져 광역기가 근접기가 된다.</summary>
        [Test]
        public void Prefab_EveryPatternHasItsOwnHitboxWired()
        {
            EnemyPattern[] patterns = Prefab().GetComponent<EnemyPatternAction>().Patterns;

            for (int i = 0; i < patterns.Length; i++)
            {
                Assert.That(patterns[i].hitbox, Is.Not.Null, $"{patterns[i].label}: 히트박스 미배선");
                Assert.That(patterns[i].hitbox.GetComponent<Collider>(), Is.Not.Null);
            }
        }

        /// <summary>
        /// 표가 고른 종류와 실제로 물린 히트박스가 어긋나면 광역기가 근접기가 되거나
        /// 둘레기가 정면기가 된다. 둘 다 로그로는 정상으로 보인다.
        /// </summary>
        [Test]
        public void Prefab_PatternsUseTheHitboxKindTheTableAsksFor()
        {
            GameObject go = Prefab();
            EnemyPattern[] patterns = go.GetComponent<EnemyPatternAction>().Patterns;

            for (int i = 0; i < patterns.Length; i++)
            {
                if (BossPatternTable.All[i].isThrow)
                {
                    Assert.That(patterns[i].throwProjectile, Is.Not.Null, $"{patterns[i].label}: 투척 투사체 미배선");
                    Assert.That(patterns[i].blastRadius, Is.GreaterThan(0f), $"{patterns[i].label}: 폭발 반경이 0이다");
                    continue;
                }

                string expected = NameOf(BossPatternTable.All[i].hitboxKind);

                Assert.That(patterns[i].hitbox, Is.Not.Null, $"{patterns[i].label}: 히트박스 미배선");
                Assert.That(patterns[i].hitbox.name, Is.EqualTo(expected),
                            $"{patterns[i].label}: 히트박스 종류가 표와 다르다");
            }
        }

        private static string NameOf(BossPatternTable.HitboxKind kind)
        {
            switch (kind)
            {
                case BossPatternTable.HitboxKind.Wide: return WideHitboxName;
                case BossPatternTable.HitboxKind.Radial: return RadialHitboxName;
                default: return BasicHitboxName;
            }
        }

        /// <summary>
        /// 둘레 판정은 <b>원반</b>이어야 한다. 상자로 만들면 회전을 타서 등 뒤가 비고,
        /// 그러면 "뒤로 돌아가면 안 맞는다"가 되어 차징을 기다릴 이유가 사라진다.
        /// 구로 만들면 반경만큼 위로도 뻗어 점프로 못 넘는다.
        /// </summary>
        [Test]
        public void Prefab_RadialHitboxIsADiskAtBodyCenter()
        {
            Transform radial = Prefab().transform.Find(RadialHitboxName);

            Assert.That(radial, Is.Not.Null, "둘레 히트박스가 없다");

            var disk = radial.GetComponent<MeshCollider>();
            Assert.That(disk, Is.Not.Null, "둘레 히트박스가 원반(MeshCollider)이 아니다");
            Assert.That(disk.convex, Is.True, "트리거 메시는 Convex여야 한다");
            Assert.That(disk.isTrigger, Is.True);
            Assert.That(AttackRangePreview.TryReadDisk(radial.GetComponent<Attack>(), out _, out float radius), Is.True);
            Assert.That(radius, Is.EqualTo(RadialHitboxRadius).Within(0.0001f));

            // 앞으로 밀면 등 뒤에 사각지대가 생긴다.
            Assert.That(radial.localPosition.x, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(radial.localPosition.z, Is.EqualTo(0f).Within(0.0001f));

            Assert.That(radial.GetComponents<Collider>().Length, Is.EqualTo(1),
                        "옛 콜라이더가 남아 판정이 겹친다");
        }

        [Test]
        public void Prefab_HasSeparateWideHitbox()
        {
            GameObject go = Prefab();
            Transform wide = go.transform.Find(WideHitboxName);
            Attack basic = go.GetComponent<Enemy>().BasicAttack;

            Assert.That(wide, Is.Not.Null, "광역 히트박스 자식이 없다");
            Assert.That(wide.gameObject, Is.Not.SameAs(basic.gameObject));
            Assert.That(wide.GetComponent<Attack>(), Is.Not.Null);

            Vector3 wideSize = wide.GetComponent<BoxCollider>().size;
            Vector3 basicSize = basic.GetComponent<BoxCollider>().size;
            Assert.That(wideSize.x, Is.GreaterThan(basicSize.x), "광역이 근접보다 좁다");
        }

        // ── 지오메트리 규약 ─────────────────────────────
        // Physics.Apply가 LookRotation(Facing)으로 루트를 돌린다. 정면은 로컬 +Z다.

        [Test]
        public void Prefab_PutsHitboxesInFront()
        {
            GameObject go = Prefab();

            foreach (Attack a in go.GetComponentsInChildren<Attack>(true))
            {
                Transform t = a.transform;
                // 전방위 원반 판정(RadialHitbox)은 몸 중심(z=0)에 둔다 — Prefab_RadialHitboxIsADiskAtBodyCenter가 검증한다.
                if (t.name == RadialHitboxName) continue;

                Assert.That(t.localPosition.z, Is.GreaterThan(0.5f), $"{t.name}: 정면(+Z)에 있어야 한다");
                Assert.That(Mathf.Abs(t.localPosition.x), Is.LessThan(0.01f),
                            $"{t.name}: X로 밀면 회전 후 깊이축으로 빠진다");
            }
        }

        [Test]
        public void Prefab_StandsOnGround()
        {
            var capsule = Prefab().GetComponent<CapsuleCollider>();

            Assert.That(capsule, Is.Not.Null);
            Assert.That(capsule.center.y, Is.EqualTo(capsule.height * 0.5f).Within(0.001f),
                        "발이 바닥(y=0)에 닿아야 한다");
            Assert.That(capsule.height, Is.EqualTo(StandingHeight).Within(0.01f));
        }

        /// <summary>루트가 Y축으로 도는데 스프라이트가 붙어 있으면 옆면이 보여 사라진다.</summary>
        [Test]
        public void Prefab_KeepsSpriteOffTheRotatingRoot()
        {
            GameObject go = Prefab();

            Assert.That(go.GetComponent<SpriteRenderer>(), Is.Null);
            Assert.That(go.transform.Find("View/Sprite"), Is.Not.Null);
        }

        /// <summary>기준 프리팹의 캡슐 메시를 안 걷어내면 스프라이트 안에 회색 캡슐이 겹쳐 보인다.</summary>
        [Test]
        public void Prefab_HasNoPlaceholderMesh()
        {
            GameObject go = Prefab();

            Assert.That(go.transform.Find("Body"), Is.Null, "플레이스홀더 몸통이 남아 있다");
            Assert.That(go.transform.Find("FacingMarker"), Is.Null);
        }

        [Test]
        public void Prefab_SpriteIsUntintedAndFlips()
        {
            GameObject go = Prefab();
            var sr = go.transform.Find("View/Sprite").GetComponent<SpriteRenderer>();
            var belt = go.GetComponent<BeltScrollView>();

            Assert.That(sr.sprite, Is.Not.Null, "첫 프레임이 안 꽂혀 있다");
            Assert.That(sr.color, Is.EqualTo(Color.white), "기준 프리팹의 변종색이 남아 시트가 물든다");

            var so = new SerializedObject(belt);
            Assert.That(so.FindProperty("flipToFacing").boolValue, Is.True, "옆에서 본 시트인데 반전이 꺼져 있다");
            Assert.That(so.FindProperty("spriteOffsetY").floatValue, Is.EqualTo(0f).Within(0.001f),
                        "피벗이 발밑이라 더 올리면 뜬다");
        }

        [Test]
        public void Prefab_UsesBossAnimator()
        {
            GameObject go = Prefab();
            var animator = go.GetComponent<Animator>();

            Assert.That(animator, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(animator.runtimeAnimatorController), Is.EqualTo(ControllerPath));
            Assert.That(animator.cullingMode, Is.EqualTo(AnimatorCullingMode.AlwaysAnimate),
                        "컬링되면 화면 밖에서 상태가 안 돌아 판정과 어긋난다");
            Assert.That(go.GetComponent<EntityAnimator>(), Is.Not.Null);
        }

        // ── 데이터 · 브레인 ─────────────────────────────

        [Test]
        public void Data_IsWiredToBrainAndPrefab()
        {
            EnemyData data = Prefab().GetComponent<Enemy>().Data;

            Assert.That(data, Is.Not.Null, "EnemyData 미배정");
            Assert.That(data.brain, Is.TypeOf<BossBrainAsset>());
            Assert.That(data.prefab, Is.Not.Null, "데이터 → 프리팹 역참조가 없다");
            Assert.That(Prefab().GetComponent<EnemyControl>().Brain, Is.Not.Null, "폴백 브레인 미배정");
        }

        /// <summary>일반 적보다 확실히 단단해야 보스로 읽힌다. 사냥개가 60이다.</summary>
        [Test]
        public void Data_IsBossGrade()
        {
            EnemyData data = AssetDatabase.LoadAssetAtPath<EnemyData>(DataPath);

            Assert.That(data.hp, Is.GreaterThan(200f));
            Assert.That(data.atk, Is.GreaterThan(7f));
            Assert.That(data.basicProjectile, Is.Null, "보스는 근접이다");
        }

        /// <summary>
        /// 규칙의 index가 패턴 배열 밖을 가리키면 EnemyControl이 경고만 찍고 아무것도 안 한다 —
        /// 보스가 평타만 치는 상태로 조용히 굴러간다.
        /// </summary>
        [Test]
        public void Brain_RulesPointAtRealPatterns()
        {
            var brain = AssetDatabase.LoadAssetAtPath<BossBrainAsset>(BrainPath);
            int count = Prefab().GetComponent<EnemyPatternAction>().Count;

            Assert.That(brain, Is.Not.Null);
            Assert.That(brain.patterns.Length, Is.EqualTo(BossPatternTable.All.Length));

            foreach (BossBrainAsset.PatternRule r in brain.patterns)
                Assert.That(r.index, Is.InRange(0, count - 1), $"{r.label}: 없는 패턴을 가리킨다");
        }

        [Test]
        public void Brain_CoversEveryPatternExactlyOnce()
        {
            var brain = AssetDatabase.LoadAssetAtPath<BossBrainAsset>(BrainPath);
            var seen = new HashSet<int>();

            foreach (BossBrainAsset.PatternRule r in brain.patterns)
                Assert.That(seen.Add(r.index), Is.True, $"패턴 {r.index}를 가리키는 규칙이 둘 이상이다");

            Assert.That(seen.Count, Is.EqualTo(BossPatternTable.All.Length), "안 쓰이는 패턴이 있다");
        }

        /// <summary>브레인이 못 고르는 거리 구간이 있으면 보스가 그 자리에서 평타만 친다.</summary>
        [Test]
        public void Brain_CoversTheWholeApproachRange()
        {
            var brain = AssetDatabase.LoadAssetAtPath<BossBrainAsset>(BrainPath);

            for (float d = 0f; d <= 9f; d += 0.5f)
            {
                bool covered = false;
                foreach (BossBrainAsset.PatternRule r in brain.patterns)
                    if (d >= r.minRange && d <= r.maxRange) covered = true;

                Assert.That(covered, Is.True, $"거리 {d}에서 쓸 수 있는 패턴이 하나도 없다");
            }
        }

        // ── 안전장치 ────────────────────────────────────

        /// <summary>보스 데이터 애셋이 한 벌만 있어야 한다. 복제본이 늘면 어느 쪽이 물리는지 알 수 없다.</summary>
        [Test]
        public void DataAssets_ExistExactlyOnce()
        {
            Assert.That(AssetDatabase.AssetPathToGUID(PrefabPath), Is.Not.Empty, $"{PrefabPath} 가 없다");
            Assert.That(AssetDatabase.AssetPathToGUID(DataPath), Is.Not.Empty, $"{DataPath} 가 없다");
            Assert.That(AssetDatabase.AssetPathToGUID(BrainPath), Is.Not.Empty, $"{BrainPath} 가 없다");

            string[] bossData = AssetDatabase.FindAssets("Enemy_Boss t:EnemyData", new[] { "Assets/Data/Enemy" });
            var paths = new HashSet<string>();
            foreach (string guid in bossData) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            Assert.That(paths, Is.EquivalentTo(new[]
            {
                DataPath,
                "Assets/Data/Enemy/Enemy_Boss_Tutorial.asset",
            }), "보스 데이터 애셋이 본편 · 튜토리얼 한 벌씩이 아니다");
        }
    }
}
