# 스킬 로그 HUD — 인수인계

작성: 2026-11-25 · 브랜치 `customUI` · **커밋 안 됨**

## 1. 목표

스킬이 나갈 때마다 화면 **좌측**에 한 줄씩 로그가 쌓인다.

- 줄은 부드럽게 좌측에 쌓여 보관된다.
- **3초 동안 공격이 없으면** 로그 전체가 부드럽게 사라진다.
- 한 줄 = **순서 칸 + 스킬명 + 동료 얼굴**.

### 레퍼런스 — 카드게임 덱 리스트 UI (사용자가 준 이미지)

```
┌──┬──────────────────┬──────────┐
│ 1│ 고블린 폭탄       │ (얼굴)   │   ← 이 형태. 최우측 별 · 수량 칸은 무시
├──┼──────────────────┼──────────┤
│ 2│ 기회              │ (얼굴)   │
└──┴──────────────────┴──────────┘
```

| 레퍼런스 요소 | 우리 게임에서 |
|---|---|
| 좌측 마나 칸(파란 네모 + 숫자) | **순서 번호**(1, 2, 3…)를 네모 칸에 넣는다. 칸 색은 그 스킬이 만드는 **상태의 색**을 따른다 (아래 §4) |
| 가운데 카드 이름 | 스킬명(`SkillData.skillName`, 비어 있으면 에셋 이름) |
| 우측 카드 그림 | 동료 초상화를 **눈 높이를 기준으로 가로로 길게 잘라**, 왼쪽으로 갈수록 투명해지는 그라데이션으로 이름 뒤에 자연스럽게 녹인다 |
| 최우측 별 · "2" 칸 | **무시** |

## 2. 끝난 것 — 동료 초상화 4장

`Assets/Art/Ui/` (256×323, 투명 배경, 주인공 `Portrait_Player.png`와 같은 규격 · 같은 import 설정)

| 동료 | 파일 | 만든 방법 | 비고 |
|---|---|---|---|
| Tan (탱커 · 수녀) | `Portrait_Tan.png` | 일러스트 `Assets/Art/Nun-FullBody.png` 크롭 (352,217)-(552,469) | 가장 선명 |
| Arc (궁수) | `Portrait_Arc.png` | 전투 프리팹 `Ally_Arc`를 미리보기 씬에서 카메라로 렌더 | 픽셀 아트라 얼굴이 몇 픽셀. Point 필터 |
| War (전사) | `Portrait_War.png` | `Ally_War` 렌더 | 위와 같음 |
| Wiz (마법사) | `Portrait_Wiz.png` | `Ally_Wiz` 렌더 | 원본 해상도가 낮아 약간 흐림 |

- 각각 `Assets/Data/Resources/Party/Party_{Tan,Arc,War,Wiz}.asset`의 `portrait`에 연결했다.
  유니티에서 4장 모두 스프라이트로 로드되는 것 확인함.
  런타임에는 `Ally.ApplyData`가 `PartyMemberData.portrait`를 `Ally.Portrait`로 옮긴다.
- AI 생성은 쓰지 않는다(사용자 지시). 다시 찍을 때는 렌더 방식을 쓴다:
  `EditorSceneManager.NewPreviewScene()`에 프리팹을 띄우고, `Shadow` 렌더러는 끄고,
  직교 카메라를 머리에 맞춰 512×646로 렌더한 뒤 256×323으로 줄인다.
  카메라 값(중심 x, y / 반높이): Arc (-0.12, 0.60 / 0.22) · War (-0.70, 5.00 / 1.60) · Wiz (0.00, 1.04 / 0.33).
  비교용 원본 캡처는 세션 임시 폴더에 있었으니 필요하면 다시 찍는다.
- **눈 높이 정보**: 초상화 4장 모두 눈이 위에서 약 40% 높이에 오도록 프레이밍했다. 로그 줄의 "눈 기준 가로 크롭"은 이 값을 기본으로 쓰면 된다(§5).

## 3. 남은 것 — 스킬 로그 HUD 구현

### 3.1 이벤트 훅
- **스킬은 전부 `SkillState.Enter()`를 지난다** (`Assets/Scripts/Skill/Support/SkillState.cs:52`).
  총공격 경로(`CastDirector.Resolve` → `AssistControlModule.StartCast`)와 구 `ComboExecutor` 경로가 모두 여기로 모인다.
- `CombatEvents`(`Assets/Scripts/Entities/Support/CombatEvents.cs`)에 `OnAnySkillCast(Entity caster, SkillData data)`를 추가한다.
  `SkillState.Enter()`의 `BattleLog.Log` 바로 뒤에서 쏘고, `ResetStatics()`에 null 초기화를 추가한다(Domain Reload가 꺼져 있다).
- HUD는 `caster.Faction == Faction.Ally`만 받는다.

### 3.2 계산 — `SkillLogModel` (순수 C#, `Battle/Support/`)
`ComboDamageHUD` + `ComboMeter`의 분리 방식을 그대로 따른다.
- `Add(caster, data)`: 새 줄을 추가한다. 순서 번호는 이번 로그 묶음 안에서 1부터 센다. 최대 줄 수를 넘으면 가장 오래된 줄을 흐리며 뺀다.
- `NotifyAttack()`: 쉬는 시간 타이머를 리셋한다. **스킬 시전**과 **아군 → 적 피해**(`CombatEvents.OnAnyDamageDealt`) 둘 다에서 부른다. 다단히트 · 설치기가 아직 때리는 중에 로그가 사라지지 않게 하기 위해서다.
- `Tick(dt)`: 쉬는 시간이 3초를 넘으면 정리 단계로 간다(줄마다 차례를 두고 왼쪽으로 빠지며 흐려짐). 정리 중에 새 스킬이 오면 취소하고, 번호는 1부터 다시 센다.
- 줄마다 등장 진행률(ease-out)과 목표 칸 위치를 두고, 지수 감쇠 lerp로 "스무스하게 보관"되는 움직임을 만든다.
- 시간은 `TimeControl.DeltaTime`(스케일된 시간)을 쓴다. 총공격 선택처럼 시간이 멈춘 동안에는 3초가 흐르지 않는다.

### 3.3 화면 — `SkillLogHUD` (`Battle/Components/UI/SkillLogHUD.cs`)
- 템플릿 줄을 복제하고 풀링한다 — `RecentHitEnemyHUD`와 같은 방식(원본은 꺼 둔다, 상대 경로로 조각을 집는다).
- 줄 구성(왼쪽 → 오른쪽): `[순서 칸 (색 네모 + 숫자)] [스킬명] [초상화 가로 띠 + 왼쪽 그라데이션 마스크]`.
- 초상화가 없으면 `SkillCutinUI.RoleColor(role)`로 칠한다.
- `UiKit.Dress(this)`로 글꼴과 외곽선을 맞추고, 색은 `UiTheme`에서만 가져온다(`UiThemeUsageTests`가 `new Color(`를 잡는다).

### 3.4 프리팹 — `Assets/Prefabs/CombatManager.prefab`에 `SkillLogCanvas`
- `UiLayer.SkillLog = 7`을 추가한다(`Core/Support/UiKit.cs`의 `UiLayer`, RunBar 6 위 · SkillCutin 10 아래).
- `GraphicRaycaster`는 붙이지 않는다(클릭을 가로채지 않게).
- 자리: 좌측 중간~상단. 좌하단 HUD 묶음(`HudLayout`, 아래에서 32~162px)과 스킬 컷인(좌측 슬라이드)을 피한다.

### 3.5 테스트 (`Assets/Editor/Tests/`, 네임스페이스 `Prototype.Tests`) — **작성만 하고 실행은 하지 않는다**(CLAUDE.md)
- `SkillLogModelTests`: 순서 번호, 최대 줄 수, 2.9초에는 유지 / 3.0초에 정리, 타격 시 리셋, 정리 중 새 스킬이 오면 취소 + 번호 재시작, dt=0일 때 시간 정지.
- `SkillLogHUDTests`: 이벤트를 받으면 줄 생성, 적 스킬 무시, 초상화가 없을 때 대체 표시, 칸 색 매핑.
- `CombatManagerPrefabTests`: `SkillLogHUD_IsWired`, 레이캐스터 없음, `CanvasOrder_MatchesUiLayer`에 케이스 추가.

## 4. 순서 칸 색 — 상태별

색은 이미 `CombatStateVisuals`(`Assets/Scripts/Vfx/Support/StatusVisualRules.cs`)에 있다. **새로 정하지 말고 여기서 가져온다.**

| 상태 | 출처 | 색 |
|---|---|---|
| 공중(AerialHit) | `StateColor(CombatState.AerialHit)` | #59C2FF |
| 넉백(Knockback) | `StateColor(...)` | #FF8C42 |
| 벽꽝(WallBound) | `StateColor(...)` | #E24AFF |
| 다운(Down) | `StateColor(...)` | #7A7A85 |
| 경직(LightHit) | `StateColor(...)` | #FFFFFF |
| 속박(AirBind) | `AirBoundColor` — **private** | #C699FF |
| 기절(Stun) | `StunnedColor` — **private** | #FFE066 |
| 빙결(Freeze) | `FrozenColor` — **private** | #8FE3F5 |

- 상태이상 색 셋은 private이다. `CombatStateVisuals`에 `public static Color DebuffColor(Debuff d)`를 추가해서 공개한다.
- 스킬 → 상태: 기본은 `SkillData.resultState`. 스킬이 상태이상(`StatusKind` → `Debuff`, `Core/Support/Rules.cs:209`)을 걸면 그 색을 우선한다. 우선순위는 미정(§6).
- 숫자 글자색은 칸 색과의 대비로 고른다(`UiTheme.Contrast`). 흰 칸 · 노란 칸에는 어두운 글자를 쓴다.

## 5. 초상화 가로 띠 만들기

- 원본 스프라이트(256×323)에서 **눈 높이(위에서 약 40%)를 중심으로** 가로로 긴 띠를 쓴다.
  `RawImage.uvRect` 또는 `Image` + 마스크로 자르면 된다. 띠 비율은 줄 높이에 맞춘다(예: 줄 48px → uv 높이 약 0.25).
- 왼쪽으로 갈수록 투명해지는 그라데이션: 흰 → 투명 그라데이션 텍스처를 마스크로 쓰거나, 띠 위에 줄 배경색 → 투명 그라데이션 이미지를 덮는다. 후자가 레거시 `Image`만으로 가능해서 간단하다.
- 동료마다 눈 위치가 조금씩 다르면 `PartyMemberData`에 `portraitEyeY`(0~1)를 두는 것을 고려한다. 지금은 4장 모두 약 0.4로 맞춰 두었다.

## 6. 사용자에게 아직 못 받은 결정

1. "공격"의 기준 — 스킬 시전과 아군 타격 둘 다 타이머를 리셋할지 (기본안: 둘 다)
2. 최대 줄 수 (기본안: 5)
3. 같은 스킬을 연속으로 쓸 때 — 새 줄로 쌓을지, 합칠지 (기본안: 새 줄)
4. 주인공(Player) 스킬도 띄울지 (기본안: 동료만)
5. 스킬이 상태 변화와 상태이상을 둘 다 만들 때 어느 색을 우선할지
6. Arc · War 초상화가 픽셀 아트라 얼굴이 잘 안 보임 — 이대로 둘지, 다른 그림을 쓸지

## 7. 씬에서 눈으로 확인할 것 (테스트로 못 잡는 항목)

1. 총공격 3~4장 → 줄이 차례로 쌓이고, 기존 줄이 미끄러지듯 밀리는지
2. 마지막 타격 후 약 3초 뒤에 전부 부드럽게 빠지는지
3. 순서 칸 색이 스킬의 결과 상태와 맞는지 (공중 = 하늘색, 속박 = 연보라 등)
4. 초상화 띠가 눈 높이로 잘리고, 이름 쪽으로 자연스럽게 녹는지
5. 컷인 · 좌하단 HUD · 런 바와 겹치지 않는지
6. 총공격 선택 화면(시간 정지) 동안 로그가 유지되는지

## 8. 참고 파일

| 용도 | 파일 |
|---|---|
| 모델/HUD 분리 방식 | `Assets/Scripts/Battle/Components/UI/ComboDamageHUD.cs` (+ `ComboMeter`) |
| 템플릿 복제 · 풀링 · 만료 페이드 | `Assets/Scripts/Battle/Components/UI/RecentHitEnemyHUD.cs` |
| 초상화 · 직업색 · 슬라이드 곡선 | `Assets/Scripts/Battle/Components/UI/SkillCutinUI.cs` |
| 전역 이벤트 | `Assets/Scripts/Entities/Support/CombatEvents.cs` |
| 스킬 진입점 | `Assets/Scripts/Skill/Support/SkillState.cs:52` |
| 색 · 레이어 · 레이아웃 | `Core/Support/UiTheme.cs`, `Core/Support/UiKit.cs` (`UiLayer`, `HudLayout`) |
| 상태 색 | `Assets/Scripts/Vfx/Support/StatusVisualRules.cs` (`CombatStateVisuals`) |
| 프리팹 배선 테스트 | `Assets/Editor/Tests/CombatManagerPrefabTests.cs` |
