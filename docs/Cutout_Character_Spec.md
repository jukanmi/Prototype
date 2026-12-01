# 컷아웃 캐릭터 규격 — 파츠 리그 · 애니메이션 · 프리팹

수녀(`Ally_Tan`)처럼 **부위별 PNG를 뼈대에 붙여 움직이는 캐릭터**를 들여오는 규칙이다.
고블린 3종(Soldier · Bomber · Horn)부터 이 규격으로 넣고, 이후 컷아웃 캐릭터는 전부 따른다.

기준 구현: `Assets/Editor/Cutout/CutoutRigBuilder.cs`(공통 파이프라인) · `Assets/Scripts/Entities/Components/LayeredCharacterVisual.cs`.
캐릭터별 빌더(수녀 · 고블린 · 사냥개)는 다 굽고 지웠다 — 이제 구운 프리팹 · 클립 · 컨트롤러가 원본이다. 다시 구워야 하면 git 기록(`df29a362`)에서 꺼낸다.

---

## 0. 원칙 — 이 문서의 모든 규칙이 여기서 나온다

1. **타이밍의 주인은 코드다.** 클립은 그림만 움직인다. 판정 · 이동 · 투사체 생성 시점은 상태머신과
   `BasicAttackProfile`이 정한다. Animation Event는 쓰지 않는다 (`EntityAnimator` 머리 주석).
2. **런타임은 Unity Animator 하나.** Spine 런타임(spine-unity)은 들이지 않는다.
   `EntityAnimator`의 속도 맞춤 · 오버라이드 클립 · `TimeControl` 정지가 전부 Animator 전제다.
   Spine JSON은 **에디터 빌더가 읽어 `.anim`으로 굽는 원본**일 뿐이다.
3. **손으로 만지지 않는다.** 리그 · 클립 · 컨트롤러 · 프리팹 연결은 빌더가 만들고,
   여러 번 돌려도 같은 결과가 나온다. 수치를 바꾸려면 빌더의 스펙을 고치고 다시 돌린다.
4. **크기의 자리는 둘뿐이다.** 원본→유닛 환산은 PPU, 개체별 배수는 `BeltScrollView.bodyScale`.
   리그 안 노드의 배율로 크기를 맞추지 않는다.

---

## 1. 원본 납품 규격 (아티스트 쪽)

### 1.1 형식

| 항목 | 규격 |
| --- | --- |
| 툴 · 버전 | Spine **3.8** JSON 익스포트 (`.json`). 바이너리 `.skel` 불가 |
| 이미지 | `images/` 폴더, PNG, 파일 이름 = 첨부(attachment) 이름. 아틀라스로 묶지 않은 낱장 |
| 첨부 종류 | **region만.** mesh · 가중치 · clipping · path · point · bounding box 불가 |
| 뼈 | `name · parent · x · y · rotation · length` (+ 선택 `scaleX/scaleY`). shear · `transform` 상속 모드 불가 |
| 제약 | IK · transform · path 제약 불가 |
| 스킨 | `default` 하나 |
| 타임라인 | 뼈: `rotate · translate · scale` / 슬롯: `attachment` / 애니: `drawOrder`(그리는 순서 — 부위 `m_SortingOrder` 계단 커브로 굽는다) 만. `color` · `deform` 불가 |
| 원점 | **발밑 = Spine 원점(0, 0).** 서 있는 자세에서 발바닥이 y = 0 줄에 닿는다. x는 원본마다 어긋나 있어 `Orient` 위치로 맞춘다(3.1) |
| 방향 | 한쪽 방향으로만 그린다. 어느 쪽인지 납품 때 알린다 (고블린 · 수녀: 왼쪽) |

불가 항목이 들어 있으면 빌더가 **에러로 멈춘다** — 조용히 무시하면 원본과 다르게 움직인다.

### 1.2 납품 두 종류

| 종류 | 내용 | 예 | 빌더 처리 |
| --- | --- | --- | --- |
| **A. 키프레임 리그** | 뼈대 + 애니메이션까지 들어 있는 JSON | GoblinSoldier · GoblinBomber (`Goblin_anim/*.json`) | 키프레임을 그대로 변환 |
| **B. 파츠 배치만** | `root` 뼈 하나에 파츠가 놓인 셋업 자세뿐 | 수녀(`Nun.json`) · GoblinHorn | 관절 위치 · 자세를 빌더 C#에 적는다 (수녀 방식) |

B는 임시 수단이다. A가 들어오면 같은 캐릭터를 A로 갈아탄다 — 프리팹 경로 · 클립 이름이 같으니 다른 코드는 안 바뀐다.

### 1.3 애니메이션 이름 (A 종류)

Spine 쪽 이름은 **소문자**, 아래 표의 이름만 쓴다. 표에 없는 이름은 빌더가 경고하고 건너뛴다.

| Spine 이름 | 필수 | 반복 | 비고 |
| --- | --- | --- | --- |
| `idle` | ● | ● | 첫 프레임 = 마지막 프레임 |
| `walk` | ● | ● | 첫 프레임 = 마지막 프레임. 한 주기 = 두 걸음 |
| `attack` | ● | | 판정 이벤트 1개 (1.4) |
| `hit` | ● | | |
| `down` | ● | | 마지막 프레임 = 누운 자세 (유지된다) |
| `getup` | ● | | 첫 프레임 = `down` 마지막 프레임 |
| `attack2` · `attack3` | | | 연타 2 · 3타 |
| `air_attack` · `air_hit` | | | 없으면 파생 (3.3) |
| `dead` · `stun` | | | 없으면 파생 (3.3) |
| `skill_<id>` | | | 캐릭터 전용 스킬 모션 |
| `special` | | | 적의 추가 공격. 판정 이벤트 시각에서 둘로 잘라 `Special_Telegraph`(앞) · `Special_Active`(뒤)로 굽는다. 없으면 `attack`을 이벤트 0.14s 앞(젖힌 자세)에서 잘라 임시로 만든다 |

### 1.4 이벤트

공격 클립마다 **판정 시점 이벤트를 정확히 하나** 찍는다. 이름: `hit`(근접) · `throw`(투척) · `fire`(발사).
이벤트는 클립에 굽지 않는다. 빌더가 **비율(이벤트 시각 ÷ 클립 길이)** 을 읽어 프리팹 수치와 대조만 한다 (4.3).

---

## 2. 프로젝트 안 배치

```
Assets/Art/Character/Enemy/<Name>/          원본 사본 (JSON + images/)
Assets/Art/Character/Party/<Name>/          동료라면 여기 (수녀: Party/Nun)
Assets/Data/Animation/<Name>/               구운 결과
    <Name>Animator.controller
    <Name>_<State>.anim                     State = Animator 상태 이름 (3.2)
Assets/Data/Animation/Shared/CutoutSprite.mat   URP 2D Sprite-Unlit-Default, 컷아웃 공용
Assets/Editor/Cutout/                       빌더 (5장)
```

- `<Name>`은 PascalCase: `GoblinSoldier` · `GoblinBomber` · `GoblinHorn`.
- 클립 이름 접미사 `_<State>`는 **바꾸면 안 된다** — `EntityAnimator.FindClip`이 접미사로 길이를 찾는다.
- 다운로드 폴더 같은 프로젝트 밖 원본은 빌더가 읽지 않는다. 먼저 `Assets/Art/...`에 복사해 커밋한다.
- 수녀는 기존 `NunSprite.mat`을 당분간 유지한다. 새 캐릭터는 공용 머티리얼을 쓴다.

---

## 3. 리그 · 클립 규격

### 3.1 프리팹 계층

```
Enemy_<Name>                    Entity · Animator · EntityAnimator · BeltScrollView · BasicAttackProfile …
├─ Shadow
├─ Attack                       히트박스 (기존 적 프리팹 그대로)
└─ View                         depthRoot — 깊이 배율. BeltScrollView 소유
   └─ Sprite                    대리 SpriteRenderer(숨김) + LayeredCharacterVisual   ← 경로 "View/Sprite" 고정
      └─ <Name>Rig              SortingGroup. 좌우 반전 배율 — LayeredCharacterVisual 소유
         └─ Orient              원본 방향 보정. scale.x = 원본이 왼쪽이면 -1, 오른쪽이면 1. 빌더 소유 · 클립 금지
                                position.x = 셋업 자세 두 발 접지 중심이 원점(그림자 중심)에 오게 — 원본 왼쪽이면 +FootX/PPU
            └─ root             Spine root 뼈 = 발밑. 이하 Spine 뼈 이름 그대로
               └─ hip ─ body ─ head …
                  └─ <Attachment>   부위 SpriteRenderer. 뼈의 자식
```

노드마다 **쓰는 주인이 하나**다. 두 주인이 같은 값을 쓰면 매 프레임 서로 덮어쓴다.

| 노드 | 주인 | 쓰는 값 |
| --- | --- | --- |
| `View` | `BeltScrollView` | localScale (깊이 · `bodyScale`) |
| `Sprite` | 없음 (0 · 단위값 고정) | — |
| 대리 `SpriteRenderer` | `EnemyStateTint` · `DeadState` · `BeltScrollView` | color · flipX |
| `<Name>Rig` | `LayeredCharacterVisual` | localScale.x/y 부호, 표시 여부 |
| `Orient` | 빌더 | localScale.x · localPosition.x (상수) |
| `root` 이하 뼈 | 클립 | localPosition · localEulerAnglesRaw.z · localScale |
| 부위 렌더러 | 클립 (sprite · enabled) / `LayeredCharacterVisual` (color) | |

- **좌우 반전**: 프리팹의 `BeltScrollView.flipToFacing = 1`, `facingRoot` 비움, `facingRenderer` = 대리 렌더러.
  대리 렌더러의 flipX를 `LayeredCharacterVisual`이 리그 배율로 옮긴다. 원본 방향은 `Orient`가 흡수한다 —
  `<Name>Rig`에 -1을 넣으면 `LayeredCharacterVisual`이 `Abs`로 지워 버린다.
- **발 위치**: 리그 원점이 발밑이므로 `BeltScrollView.spriteOffsetY = 0` (기존 적 프리팹 값과 같다).
- **색 · 사망 페이드**는 대리 렌더러에만 건다. 부위에는 `LayeredCharacterVisual`이 매 프레임 복사한다.
  클립에서 color를 건드리지 않는다.

### 3.2 좌표 환산

| Spine | Unity |
| --- | --- |
| 뼈 `x, y` | 부모 뼈 기준 `localPosition = (x, y) / PPU` |
| 뼈 `rotation` (도, 반시계) | `localEulerAngles.z = rotation` |
| 뼈 `scaleX/scaleY` | `localScale` |
| 첨부 `x, y, rotation, scaleX, scaleY` | 뼈 자식 노드의 같은 값 (위치는 ÷ PPU) |
| 첨부 `width, height` | PNG 크기와 같아야 한다 — 다르면 에러 |
| 슬롯 순서 (0 = 맨 뒤) | 부위 `sortingOrder` = 슬롯 인덱스 |

- 부위 스프라이트: `SpriteImportMode.Single`, 피벗 가운데, PPU = 캐릭터 PPU, 밉맵 끔, Bilinear.
- **PPU = 원본 키(px) ÷ 목표 키(유닛).** 목표 키는 6장 표. 원본 키는 Spine 헤더의 `skeleton.height`(셋업 자세 경계 상자 높이)다.
- B 종류(파츠만)는 원점이 발밑이 아닐 수 있다 — 스펙에 `FootY`(px)를 적고 모든 y에서 뺀다.
  수녀는 `FootY = 105`.

### 3.3 Animator 상태 — Spine 이름과의 대응

상태 클래스 이름에서 `State`를 뗀 것이 Animator 상태 이름이다 (`IdleState` → `Idle`).
Animator에 없는 상태는 `EntityAnimator.Play`가 **조용히 건너뛰어** 직전 자세로 굳는다 — 빠뜨리면 안 된다.

| Animator 상태 | 원본 | 없을 때 파생 규칙 | 반복 | 길이 맞춤 |
| --- | --- | --- | --- | --- |
| `Idle` | `idle` | — (필수) | ● | 안 함 |
| `Move` | `walk` | — (필수) | ● | 안 함 |
| `Attack` | `attack` | — (필수) | | 단계 `total`에 맞춤 |
| `AerialAttack` | `air_attack` | `attack` 복사 | | 공격 길이에 맞춤 |
| `Hit` | `hit` | — (필수) | | 안 함 |
| `AerialHit` | `air_hit` | `down`의 0 ~ 40% 구간 | | 안 함 |
| `Down` | `down` | — (필수) | | 안 함 |
| `Getup` | `getup` | — (필수) | | 안 함 |
| `Dead` | `dead` | `down` 복사 (끝 자세 유지) | | 안 함 |
| `Stun` | `stun` | `hit` 마지막 프레임 고정 | ● | 안 함 |
| `Skill` | `skill` | `attack` 복사. 클립 이름은 `Skill_Placeholder` 고정 (수녀와 같음) | | 스킬 길이에 맞춤 |
| `Jump` | — | `idle` 복사 (적은 안 뛴다 — 공용 컨트롤러와 상태 이름만 맞춘다) | | 안 함 |
| `Special_Telegraph` | `special` 앞 | `attack` 0 ~ 젖힌 자세. 끝 자세로 예고 동안 버틴다 | | 안 함 |
| `Special_Active` | `special` 뒤 | `attack` 젖힌 자세 ~ 끝. 판정은 패턴의 `firstHitDelay`로 그림에 맞춘다 | | 패턴 `active`에 맞춤 |

- 컨트롤러는 **공용 `EntityAnimator.controller`의 상태 이름을 전부** 가져야 한다 — 빌더가 그 목록을 읽어 하나라도 빠지면 멈춘다.
- 동료용이면 `Jump` · `Fall` · `Attack2` · `Attack3` · `Guard` 등 수녀 목록을 따른다.
- 사망 페이드는 `DeadState`가 대리 렌더러 알파로 한다. `Dead` 클립은 자세만 움직인다.
- 컨트롤러 상태는 전부 `writeDefaultValues = false`. 기본 상태는 `Idle`.

### 3.4 키프레임 변환 (A 종류)

| Spine 타임라인 | Unity 커브 | 값 |
| --- | --- | --- |
| bone `rotate` `angle` | `localEulerAnglesRaw.z` | 셋업 rotation **+** angle |
| bone `translate` `x, y` | `m_LocalPosition.x/y` | 셋업 위치 **+** (x, y) / PPU |
| bone `scale` `x, y` | `m_LocalScale.x/y` | 셋업 배율 **×** (x, y) |
| slot `attachment` `name` | `SpriteRenderer.m_Sprite` (PPtr) | 해당 PNG 스프라이트 |
| slot `attachment` `null` | `SpriteRenderer.m_Sprite` (PPtr) | **null** — `m_Enabled`를 굽지 않는다. `LayeredCharacterVisual`이 매 LateUpdate에 부위 enabled를 덮어써 클립 값이 지워진다 |

- **보간**: `curve` 없음 = 선형, `"stepped"` = 계단, 숫자 `curve, c2, c3, c4` = Spine 3.8 베지어
  (cx1, cy1, cx2, cy2). Unity 탄젠트로 옮기지 않고 **60fps로 샘플링**해 선형 탄젠트 키로 굽는다.
  계단 구간은 상수 탄젠트.
- **각도 이어 붙이기**: Spine은 두 키 사이를 짧은 쪽(±180° 이내)으로 돈다. 샘플을 앞 값에 이어 붙여
  359° → 1°가 한 바퀴 돌지 않게 한다.
- **모든 클립에 모든 커브**: `writeDefaultValues = false`라서 어떤 클립이 안 건드린 값은 직전 클립 값으로 남는다
  (예: 공격 중 바뀐 입 모양이 걷기에서도 남는다). 빌더는 **모든 뼈의 위치 · 회전 · 배율, 모든 슬롯의
  sprite와 첨부 자리(위치 · 각도 · 배율)를 모든 클립에** 기록한다 — 움직이지 않으면 셋업 값 상수 커브로.
- 클립 `frameRate = 60`, 반복 클립은 `loopTime = true`, 나머지는 `stopTime = length`.

---

## 4. 게임 쪽 연결

### 4.1 적 프리팹

- 같은 역할의 기존 적 프리팹을 **복제한 뒤** 빌더가 시각만 갈아 끼운다
  (`Enemy_Melee` → `Enemy_GoblinSoldier`). 체력 · 히트박스 · AI 수치는 복제한 프리팹에서 조정한다.
- 빌더가 건드리는 것: `View/Sprite` 아래 리그, `Animator.runtimeAnimatorController`,
  `BasicAttackProfile.stages[i].clip`, `EntityAnimator.skillMotions`, `LayeredCharacterVisual` 연결.
  **그 밖의 컴포넌트 값은 건드리지 않는다.**

### 4.2 평타 단계 클립

`BasicAttackProfile.stages[0].clip` = `<Name>_Attack`, `stages[1]` = `<Name>_Attack2` … 클립이 없는 단계는 null —
`EntityAnimator`가 원래 `Attack` 클립으로 되돌린다.

### 4.3 판정 시점 대조

클립은 단계 `total`초에 맞춰 늘어나므로, 그림 속 판정 시점은 `total × 이벤트비율`초가 된다.
빌더는 각 공격 단계에 대해 확인한다:

```
|windup / total − 이벤트 시각 / 클립 길이|  ≤ 0.03
```

벗어나면 **경고를 찍고 계속 굽는다** (어느 쪽을 고칠지는 사람이 정한다). 고칠 땐 보통 `windup`을 옮긴다.
예: GoblinSoldier `attack` 이벤트 0.56 / 1.0 = 0.56, `Enemy_Melee` 1타 `windup 0.5 / total 0.9` = 0.556 → 통과.

투척 · 발사형은 투사체가 `windup` 시점에 생긴다. 손에 든 소품(폭탄)은 같은 비율 지점에서 `attachment null` 로
꺼지도록 원본에 이미 키가 있어야 한다.

### 4.4 텍스처

- 동료 1명인 수녀는 무압축이었지만, 적은 한 화면에 여럿 나온다. 압축(Normal Quality)으로 임포트한다.
  캐릭터마다 `SpriteAtlas`로 묶는 건 **아직 안 했다** — 여럿 나올 때 그리기 부하를 보고 정한다.
- 최대 텍스처 크기 2048. 원본 낱장이 그보다 크면 에러.

---

## 5. 빌더 구조

```
Assets/Editor/Cutout/
    CutoutJson.cs          최소 JSON 파서 (Spine은 사전 모양이라 JsonUtility로 못 읽는다)
    SpineSkeleton.cs       Spine 3.8 모델 + 읽기 + 불가 항목 검사(위반이면 예외)
    CutoutRigMath.cs       순수 계산 — 베지어, 회전(짧은 쪽), 첨부, 각도 이어 붙이기, 판정 시점 대조
    CutoutRigBuilder.cs    공통 파이프라인: 임포트 → 리그 → 클립 → 컨트롤러
    (캐릭터별 빌더)        설정 · 프리팹 · 데이터 연결 + 메뉴 — 고블린 · 사냥개용은 다 굽고 지웠다
```

> 구현 메모: 아래 `CutoutSpec` 표는 설계안이다. 고블린 · 사냥개 설정은 캐릭터별 빌더가 들고 있다가 빌더와 함께 지웠다 —
> 다음 컷아웃 캐릭터를 들일 때 공용 `CutoutSpec`으로 뺀다.

`CutoutSpec` 필드:

| 필드 | 뜻 | 예 (GoblinSoldier) |
| --- | --- | --- |
| `Name` | 파일 · 노드 이름 접두 | `GoblinSoldier` |
| `JsonPath` · `ImageFolder` | 원본 | `Assets/Art/Character/Enemy/GoblinSoldier/...` |
| `PrefabPath` | 대상 프리팹 | `Assets/Prefabs/Enemy_GoblinSoldier.prefab` |
| `Ppu` | 3.2 | 6장 표에서 계산 |
| `FootY` | B 종류만. 발밑 y(px) | 0 |
| `FootX` | 셋업 자세 두 발 접지 중심 x(px) → `Orient` 위치(3.1) | 174.5 |
| `ArtFacesLeft` | `Orient` 부호 | true |
| `StateMap` | Animator 상태 ← Spine 이름 / 파생 규칙 | 3.3 기본표 |
| `AttackStages` | 평타 단계별 클립 이름 | `{ "Attack" }` |
| `SkillMotions` | (SkillData GUID, 클립) | 없음 |
| `Poses` | B 종류만. 관절 좌표 + 자세 함수 | — |

- 메뉴: 지금은 없다 — 캐릭터별 빌드 메뉴는 다 굽고 지웠다.
- 빌드 끝에 한 줄 로그: 뼈 수 · 부위 수 · 굽은 클립 · 파생한 상태 · 판정 대조 결과.
- 수녀(B 종류) 빌더도 굽고 지웠다. B 종류를 다시 들일 때 `CutoutSpec` 하나로 짓는다.

### 5.1 테스트 (`Assets/Editor/Tests/`, `Prototype.Tests`)

`CutoutRigMath`만 테스트한다 — 순수 함수라서 씬 없이 검증된다.

- 베지어 샘플: 끝점 일치, `curve 0.25, 0, 0.75, 1` 중간값, stepped는 앞 값 유지
- 각도 이어 붙이기: 170° → -170°가 20° 이동으로 이어짐
- 셋업 합성: rotate는 더하기, translate는 ÷PPU 후 더하기, scale은 곱하기
- 이벤트 비율 대조: 0.03 경계 안팎
- `SpineJson` 검사: mesh · IK가 있으면 예외. drawOrder는 읽되 없는 슬롯 · 범위 밖 오프셋이면 예외
- 그리는 순서: Spine 규칙(오프셋 슬롯을 옮기고 나머지는 원래 순서로 채움), 키 전에는 셋업 순서

---

## 6. 캐릭터별 값 (고블린)

| | 종류 | 원본 키 | 목표 키 | 방향 | 바탕 프리팹 | 비고 |
| --- | --- | --- | --- | --- | --- | --- |
| GoblinSoldier (단도 고블린) | A | 1449px | 1.15u (잠정) | 왼쪽 | `Enemy_Melee` | 입 교체 · 판정 0.56 |
| GoblinBomber (폭탄 고블린) | A | 1490px | 1.05u (잠정) | 왼쪽 | `Enemy_Ranged` | `bomb` 뼈 · 폭탄 꺼짐 · 투척 0.56 |
| GoblinHorn | B | ~1410px | — | 왼쪽 | — | **보류** |
| Hound (사냥개) | A | 781px | 0.95u (잠정, 네발 — 길이 1436px) | 왼쪽 | `Enemy_Hound`(옛 `Enemy_Charger`) **그림만 교체** | 돌진 예고 = attack 앞부분, 발동 = dash · 다운/기상에 drawOrder |

참고 높이: 플레이어 약 1.31u, 아군 약 1.36u, 보스 약 2.3u. 졸개는 플레이어보다 작게 읽혀야 한다.
목표 키는 씬에서 확인한 뒤 확정하고 이 표를 고친다.

---

## 7. 눈으로 확인할 것 (테스트로 못 잡는 항목)

- [ ] 서 있을 때 · 걸을 때 발이 바닥 그림자에 닿는다 (뜨거나 묻히지 않는다)
- [ ] 좌우로 돌아설 때 몸이 흩어지지 않고 통째로 뒤집힌다
- [ ] 걷기 발이 미끄러지지 않는다 — 미끄러지면 `Move` 속도나 걷기 클립 길이를 맞춘다
- [ ] 칼이 닿는 그림과 피격이 같은 순간이다 / 폭탄이 손에서 사라지는 순간 투사체가 나온다
- [ ] 공격 뒤 걷기에서 입이 기본 모양으로 돌아와 있다 (모든 클립 모든 커브 규칙)
- [ ] 피격 틴트 · 사망 페이드가 부위 전체에 걸린다
- [ ] 다운 → 기상이 끊김 없이 이어진다 / 공중 피격 · 스턴 파생 자세가 어색하지 않다
- [ ] 불릿타임 · 일시정지 중 동작이 함께 멈춘다
- [ ] 같은 화면에 여러 마리가 겹칠 때 부위가 서로 끼어들지 않는다 (SortingGroup)

---

## 8. 열린 결정

- 고블린 목표 키 확정 (6장)
- GoblinHorn 역할과 리그 납품 여부 (보류)
- 고블린 적 쪽 결정은 [Goblin_Enemy_Plan.md](Goblin_Enemy_Plan.md) 1항에 정리돼 있다
