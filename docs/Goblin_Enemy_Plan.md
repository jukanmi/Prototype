# 고블린 적 추가 계획 — 단도 고블린 · 폭탄 고블린

> 상태: **완료 — 빌드까지 끝났고 빌더는 지웠다**(git `df29a362`에 있다). 남은 것은 5항 "눈으로 확인할 것"이다.
> 규격: [Cutout_Character_Spec.md](Cutout_Character_Spec.md) — 리그 · 클립 · 프리팹 계층은 그 문서를 따른다.
> 원본: `Assets/Art/Character/Enemy/GoblinSoldier` · `GoblinBomber` (Spine 3.8, `Downloads/고블린/Goblin_anim`에서 반입). **GoblinHorn은 보류.**
> 빌더: `Assets/Editor/Cutout/GoblinEnemyBuilder.cs` — 굽고 지웠다. 결과는 `Enemy_GoblinDagger` · `Enemy_GoblinBomber` 프리팹과 `Assets/Data/Animation/Goblin*`이다.

---

## 1. 결정 사항

| # | 질문 | 결정 |
| --- | --- | --- |
| Q1 | 이름 | **단도 고블린** (`Enemy_GoblinDagger`, 그림 GoblinSoldier) · **폭탄 고블린** (`Enemy_GoblinBomber`, 그림 GoblinBomber) |
| Q2 | 추가 공격 | 단도 = **강타**, 폭탄 = **곡사 폭탄** |
| Q3 | 추가 공격 애니메이션 | **임시 클립** — 원본 `attack`을 젖힌 자세(0.42s)에서 둘로 나눈다 |
| Q4 | 등장 | **1층부터.** 기존 전사 · 마법사는 그대로 두고, 그 **자리에 50% 확률로 대신** 나온다 |
| Q5 | 공격 빈도 | 추가 공격은 **평타 차례를 대신** 쓴다 — 쿨을 공유해 공격 빈도는 원본과 같다 |
| Q6 | 튜토리얼 | **안 나온다** — 튜토리얼 씬 4개는 변형 확률을 0으로 덮어 쓴다 |

> **2026-12-26 변경:** 궁수 고블린(`Enemy_Ranged`)을 뺐다. 폭탄광이 원거리 자리의 유일한 적이고 수치도 직접 든다.
> 아래의 "변형 · 원본" 규칙은 이제 단도 고블린에만 해당한다. 튜토리얼 원거리도 폭탄광이다.

## 2. 원본과 같은 것 · 다른 것

| | 원본과 같다 | 다르다 |
| --- | --- | --- |
| 수치 | 체력 · 공격력 · 이동 · 사거리 · 평타 쿨 · 후퇴 거리 · 투사체 속도/사거리 — **원본 데이터를 가리킨다**(`EnemyData.statSource`), 복사하지 않는다 | — |
| 평타 타이밍 | 선딜 · 판정 끝 · 전체 — 원본 프리팹을 복제해 그대로 | — |
| 단도 고블린 | 평타(근접 베기) · 브레인(`Brain_Melee`) · 패트롤 | 그림 · **강타**(예고 0.8s → 넓은 상자 내려찍기, 넉백) |
| 폭탄 고블린 | 줄 맞추기 후 직선 투척 · 브레인(`Brain_Ranged`) · 후퇴 | 그림 · 평타가 **폭탄**(맞은 자리 반경 1.0 폭발) · **곡사 폭탄**(대상 발밑 예고 원 → 포물선 → 반경 1.4 착지 폭발) |

추가 공격 주기: 특수 쿨 = 평타 쿨 × 2.5 → 대략 **평타 세 번에 한 번**이 추가 공격으로 바뀐다. 첫 공격은 언제나 평타다.

## 3. 구조 — 무엇을 어디에 고쳤나

```
웨이브 "전사 자리"  ──EnemySpawnService.Create──▶  EnemyVariantRules.Pick(원본, 변형, 0.5, 주사위)
                                                     └▶ Enemy.ApplyData(data) ─▶ data.Resolve()  (수치는 원본에서)
```

| 파일 | 변경 |
| --- | --- |
| `Characters/Data/EnemyData.cs` | `statSource` · `Resolve()` · `CopyStats()` (수치의 유일한 정의) · `specialOnAttackTurn` |
| `Characters/Components/Enemy.cs` | `ApplyData`가 해석한 사본으로 수치를 넣는다. 직렬화 칸은 애셋 그대로 |
| `AI/Support/EnemyBrain.cs` · `Data/Brains/StandardBrainAsset.cs` | `specialOnAttackTurn` — 평타 차례 + 특수 쿨 완료면 0번 특수 |
| `Control/Components/EnemyControl.cs` | 특수가 평타 쿨도 태운다 · 시작 시 특수 쿨을 채워 둔다 |
| `AI/Components/EnemyPatternAction.cs` | `firstHitDelay`(그림에 판정 맞추기) · 투척(`throwProjectile` · `blastRadius` · `arcHeight`) · 투척 예고 원 |
| `Entities/Components/BasicAttackProfile.cs` · `Entity.cs` | 평타 투사체 `projectileBlast` · `projectileBlastVfx` (기본 0 = 기존 적 불변) |
| `Entities/Components/Projectile.cs` · `Support/ProjectileArc.cs` | `SetArc` — 그림만 포물선, 판정 경로는 그대로 |
| `Stage/Components/EnemySpawnService.cs` · `Support/EnemyVariantRules.cs` | 변형 두 칸 + 확률. 전사 · 마법사 자리만 바뀐다 |
| `Scenes/Tutorial/Tutorial_0{1..4}.unity` (씬 빌더는 굽고 지웠다) | `variantChance = 0` |

**역할(`EnemyRole`)은 늘리지 않았다.** 웨이브 애셋 · 배치 규칙 · 아레나 대기는 하나도 안 바뀐다.

## 4. 빌더가 만드는 것

| 산출물 | 경로 |
| --- | --- |
| 프리팹 (원본 복제 + 리그) | `Assets/Prefabs/Enemy_GoblinDagger.prefab` · `Enemy_GoblinBomber.prefab` |
| 데이터 | `Assets/Data/Enemy/Enemy_GoblinDagger.asset` · `Enemy_GoblinBomber.asset` |
| 클립 · 컨트롤러 | `Assets/Data/Animation/GoblinSoldier/` · `GoblinBomber/` |
| 폭탄 투사체 | `Assets/Prefabs/Projectile_GoblinBomb.prefab` |
| 스폰 연결 | `StageDirector.prefab` · `StageRunner.prefab`의 `EnemySpawnService` (변형 2칸 · 확률 0.5) |

빌드 로그에 판정 시점 대조가 찍힌다(규격 4.3). 원본 평타 0.5/0.9 = 0.556, 이벤트 0.56/1.0 → 일치.

**테스트** (`Assets/Editor/Tests/`): `CutoutRigMathTests` · `SpineSkeletonParseTests` · `GoblinVariantTests`(순수 규칙) ·
`GoblinPrefabTests`(구운 결과 — 빌드 전에는 결론 없음으로 넘어간다).

## 5. 눈으로 확인할 것

Stage_01부터 재생한다.

- [ ] 전사 · 마법사 자리에 대략 절반씩 고블린이 섞여 나온다 / 튜토리얼에는 안 나온다
- [ ] 고블린이 발로 바닥 그림자에 서 있다 · 좌우로 돌아설 때 몸이 통째로 뒤집힌다
- [ ] 크기가 기존 적과 어울린다 (목표 키 1.15 · 1.05 유닛 — 리그 PPU 1260 · 1419)
- [ ] 평타: 칼이 닿는 순간 피격 / 폭탄이 손에서 사라지는 순간 발사 · 맞은 자리 폭발
- [ ] 강타: 칼을 치켜든 자세로 버티는 동안 바닥 상자 표시 → 내려찍는 그림과 넉백이 같은 순간
- [ ] 곡사 폭탄: 대상 발밑에 원 → 포물선 → 원 자리에서 폭발 · 원 밖으로 피하면 안 맞음
- [ ] 공격 뒤 걷기에서 입 모양이 기본으로 돌아와 있다
- [ ] 피격 틴트 · 강화 개체 · 사망 페이드가 부위 전체에 걸린다
- [ ] 불릿타임 · 일시정지 중 동작 · 폭탄이 함께 멈춘다
- [ ] 걷기 발이 심하게 미끄러지지 않는다

## 6. 남은 일 · 위험

| 항목 | 내용 |
| --- | --- |
| 아트 납품 | Spine `special` 애니메이션이 오면 이벤트 시각에서 둘로 잘라 `Special_Telegraph` · `Special_Active`에 넣는다(`ClipSpecs`만 고치면 된다) |
| 아틀라스 | 규격 4.4의 SpriteAtlas는 아직 안 묶었다. 여럿 나올 때 그리기 부하를 보고 정한다 |
| 다른 씬 | `Stage_Boss` · `Stage_Mini` · `Stage_Training` · `SampleScene`은 StageDirector/StageRunner 프리팹을 안 쓴다 — 변형이 안 나온다 |
| GoblinHorn | 보류 |
