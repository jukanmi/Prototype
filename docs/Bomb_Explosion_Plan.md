# 폭탄 폭발 연출 계획 — 폭탄은 어디서 끝나든 터진다

> 상태: **1·2단계 구현 완료** (3단계 전용 시트 납품 대기).
> 대상: 폭탄 고블린(`Enemy_GoblinBomber`)의 평타 폭탄 · 곡사 폭탄. 선행: [Goblin_Enemy_Plan.md](Goblin_Enemy_Plan.md)
> 관련 코드: `Entities/Components/Projectile.cs`(`Update` · `Detonate`) · `Entities/Support/BombRules.cs` · `Entities/Support/EffectUtil.cs`(`AreaStrike`) ·
> `Entities/Support/EntityContracts.cs`(`IBattleVfx.Burst`) · `Vfx/Support/BattleVfx.cs`(`Burst`) ·
> `Entities/Components/BasicAttackProfile.cs` · `Entities/Components/Entity.cs`(`FireBasicProjectile`) ·
> `AI/Components/EnemyPatternAction.cs`(`EnemyPattern` · `Throw`) · `Prefabs/Enemy_GoblinBomber.prefab`(빌더는 굽고 지웠다)

---

## 0. 지금은 어떻게 되나

전부 코드에서 확인한 것이다.

| 폭탄 | 끝나는 경우 | 지금 일어나는 일 |
| --- | --- | --- |
| **평타 폭탄** (줄 맞춰 직선 투척) | 누군가 맞음 | `Detonate` → 반경 1.0 광역. 파편은 **맞은 몸마다** 하나씩 |
| | **사거리 끝** | 아무 일 없이 사라진다 (`remaining <= 0` → `Despawn`) |
| | 벽에 막힘 | 아무 일 없이 사라진다 |
| **곡사 폭탄** (예고 원 → 포물선) | 도착 — 원 안에 누가 있음 | 반경 1.4 광역. 파편은 맞은 몸마다 |
| | 도착 — **원이 비어 있음** | 판정은 나가지만 **그림이 없다** — 폭탄이 원 위에서 사라진다 |

원인은 하나다. `EffectUtil.AreaStrike`는 **맞은 대상의 몸에만** 파편(`BattleVfx.Impact`)을 그린다.
폭발 **자리**에 그리는 연출은 어디에도 없다. 그래서 피한 플레이어 눈에는 폭탄이 "터지지 않고 꺼진" 것으로 보인다.

---

## 1. 목표

1. **폭탄은 끝나는 자리에서 반드시 터지는 그림이 나온다** — 맞음 · 사거리 끝 · 벽 · 곡사 도착 전부.
2. 폭발 그림의 크기 = **판정 반경.** 곡사 폭탄은 예고 원과 폭발이 같은 크기로 겹친다.
3. **기존 투사체(화살 · 마력탄 · 스킬 폭발)의 그림은 하나도 안 바뀐다.** 폭탄에만 켜는 옵션이다.

---

## 2. 연출 구성

폭발 한 번 = 아래 세 겹을 **폭발 중심 바닥**에 동시에 그린다.

| 겹 | 그림 | 크기 | 색 | 쓰는 것 |
| --- | --- | --- | --- | --- |
| ① 섬광 · 화염 | 폭발 시트 1장 (`VFX_Goblin_Bomb.asset`, 3항 Q2) | 반경 × 2 (지름, `style.Scale` 미적용) | 주황 `(1, 0.55, 0.15)` | `BattleVfx.Burst(자리, 높이, 반경, style)` — `Cast`는 높이 0 고정 · 링 미출력 · `style.Scale` 배율 적용이라 전용 함수 추가 |
| ② 충격파 링 | 기존 `VfxLibrary.shock` | 반경 × 1.5 | 연노랑 `(1, 0.85, 0.45, 0.6)` | `BattleVfx.Burst`가 ①과 같은 높이에서 함께 스폰 |
| ③ 맞은 몸 파편 | 기존 그대로 | 기존 그대로 | 기존 그대로 | `AreaStrike` — 안 바뀐다 |

- 높이: 평타 폭탄은 **날던 높이**(총구 0.6)에서, 곡사 폭탄(`detonateOnArrival`)은 **바닥(0)**에서 터진다. 곡사는 바닥 원과 정확히 겹쳐야 하므로.
- 시간: 불릿타임 · 일시정지에 같이 멈춘다 — `VfxSprite.Update()`가 `TimeControl.DeltaTime`을 사용함을 코드에서 확인.
- 소리: 이번 범위 밖(6항).

---

## 3. 정해진 것

| # | 질문 | 결정 | 이유 |
| --- | --- | --- | --- |
| **Q1** | 사거리 끝 · 벽에서 터질 때 **피해도 주나**, 그림만인가 | **피해도 준다** (반경 1.0, 평타와 같은 판정) | 폭발 그림 안에 서 있었는데 안 맞으면 "그림이 거짓말한다". 보이는 것 = 맞는 것이 이 프로젝트의 원칙(규격 0장, 곡사 예고 원) |
| Q1 부작용 | 평타가 "빗나가도 끝에서 터지는" 장판이 되어 조금 강해진다 | 사거리 끝 · 벽 폭발은 **피해 50%** (`expireDamageScale = 0.5`) | 직격 · 곡사 도착(`1.0`)보다 약해야 "맞히는 쪽"이 여전히 의미가 있다 |
| **Q2** | 폭발 그림(①)을 무엇으로 | `Assets/Data/Vfx/VFX_Goblin_Bomb.asset`을 미리 만들어 `VFX_TK_대지강타` 프레임을 참조하고 `useSkillColor = true`로 주황 틴트 → 전용 시트가 오면 프레임만 교체 | 원본 `VFX_TK_대지강타.asset`은 `useSkillColor = false`라 직접 쓰면 틴트가 안 먹고, 원본을 켜면 탱커 스킬 색까지 바뀐다 |
| Q3 | 화면 흔들림 | **안 한다** | 폭탄병이 여럿이면 화면이 계속 흔들린다. 보스 연출과 겹치지 않게 |

---

## 4. 구현 단계

각 단계는 혼자 완결된다.

### 1단계 — 폭발 자리 연출 (그림만)

- `IBattleVfx` / `BattleVfx`에 `Burst(ground, height, radius, style)` 추가 — ① `castClip`(반경 그대로, `style.Scale` 미적용) + ② `VfxLibrary.shock`(반경 × 1.5)을 지정 높이에 동시에 그린다. 기존 `Cast`는 건드리지 않아 기존 스킬 연출 불변.
- `Projectile`에 옵션 `burstAtCenter`(기본 **꺼짐**). 켜져 있으면 `Detonate`가 판정과 함께
  **폭발 중심에 ①② 를 한 번** 그린다 — `BattleVfxSink.Current?.Burst(바닥 중심, 높이, 반경, style)` (`detonateOnArrival`이면 높이 0, 아니면 `logical.y`).
- 켜는 곳: `BasicAttackProfile`에 `projectileBurst`(평타 → `Entity.FireBasicProjectile`), `EnemyPattern`에 `throwBurst`(곡사 → `EnemyPatternAction.Throw`) — 둘 다 기본 꺼짐.
  `Launch`에 인자로 넘긴다. 기존 투사체는 아무도 안 켜므로 그림 불변.
- 빌더(`GoblinEnemyBuilder`, 굽고 지웠다 — 결과는 프리팹에 남았다): 폭탄 고블린의 두 칸을 켜고, `VFX_Goblin_Bomb.asset`을 로드(없으면 `VFX_TK_대지강타` 프레임 복사 + `useSkillColor = true`로 생성)해 `BlastVfx()`의 `castClip`에 넣는다.
- **이 단계로 곡사 폭탄 빈 원 문제가 끝난다** — 곡사는 이미 도착에서 `Detonate`를 부르므로 그림만 붙으면 된다.

### 2단계 — 평타 폭탄이 사거리 끝 · 벽에서 터짐

- `Projectile`에 옵션 `detonateOnExpire`(기본 꺼짐). 켜져 있으면:
  - 사거리 끝(`remaining <= 0`) → `Detonate(null, Expire)` 후 소멸
  - 벽 충돌 → 벽 **앞** 자리(`WallPullback = 0.15` 물림)에서 `Detonate(null, Wall)` 후 소멸 (벽 너머에서 터지지 않게)
- 피해 배율(Q1 부작용): `expireDamageScale`(기본 1). `BombRules.DamageScaleFor`로 직격 · 곡사 도착은 `1`, 사거리 끝 · 벽만 `expireDamageScale`(폭탄은 0.5)을 적용한다.
- 판정 · 배율 · 높이 · 벽 물림 규칙은 순수 함수로 뺀다 — `BombRules`(`ShouldDetonate` · `DamageScaleFor` · `BurstHeight` · `WallDetonationPoint`).
- 빌더: 폭탄 고블린 평타에 `detonateOnExpire = 켬`, `expireDamageScale = 0.5`.

### 3단계 — 전용 폭발 시트 (그림 납품 후)

- 시트가 오면 `Assets/Data/Vfx/VFX_Goblin_Bomb.asset`의 프레임만 교체한다. 코드 · 빌더 변경 없음.

---

## 5. 테스트와 확인

**테스트** (`Assets/Editor/Tests/`)

- `BombRules.ShouldDetonate`: 맞음 → 터짐 / 사거리 끝 · 벽 → 옵션 켜졌을 때만 / 반경 0 → 절대 안 터짐(화살 불변)
- 기본값 고정: `BasicAttackProfile`의 새 칸이 기본 꺼짐 · 배율 1 — **기존 적 · 스킬 투사체 동작 불변**
- `GoblinPrefabTests`에 추가: 폭탄 고블린의 평타 · 곡사 둘 다 폭발 연출이 켜져 있다, 폭발 시트가 비어 있지 않다

**눈으로 확인**

- [ ] 평타 폭탄을 피하면 **사거리 끝에서** 주황 폭발 + 링이 보인다
- [ ] 벽 쪽으로 던진 폭탄이 **벽 앞에서** 터진다 (벽 속 · 너머 아님)
- [ ] 곡사 폭탄을 원 밖으로 피하면 **원 자리에서** 폭발 그림이 나오고, 폭발 크기가 원과 같다
- [ ] 폭발 안에 서 있으면 맞는다 / 밖이면 안 맞는다 — 그림과 판정이 일치
- [ ] 직격이 사거리 끝 폭발보다 아프다 (Q1 배율)
- [ ] 불릿타임 · 일시정지 중 폭발 그림도 멈춘다
- [ ] 궁수 화살 · 마법사 마력탄 · 상승화살 등 **기존 투사체의 그림이 그대로다**

---

## 6. 범위 밖

- 폭발 소리 — 프로젝트에 효과음 경로가 정해지면 같이 붙인다
- 화면 흔들림 (Q3)
- 바닥 그을음 자국 같은 잔상
- 다른 적 · 스킬 투사체에 같은 연출 적용 — 옵션이라 켜기만 하면 되지만, 이번엔 폭탄 고블린만
