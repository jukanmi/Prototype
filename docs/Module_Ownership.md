# 담당 범위 — khb7

2026-12-26 기준. 폴더는 `Assets/Scripts/` 아래, 층 번호는 [uml/README.md](uml/README.md)를 따른다.

## 맡은 모듈

| 구분 | 모듈 | 층 | 내용 | 주요 파일 |
|---|---|---:|---|---|
| 스테이지·파티 | `Party` | 4.5 | 파티 조합 | `PartyLoadout` · `PartyCatalog` · `PartySpawnPoint` |
| 스테이지·파티 | `Stage` | 4 | 방, 웨이브, 적 생성, 카메라 | `StageDirector` · `StageRoom` · `WaveAsset` · `EnemySpawnService` · `CameraFollow` |
| 캐릭터 | `Characters` | 3 | 주인공, 동료, 적 | `Player` · `Ally` · `Enemy` · `PlayerData` · `EnemyData` |
| 캐릭터 | `AI` | 3 | 적 두뇌, 공격권 | `EnemyBrain` · `StandardBrainAsset` · `BossBrainAsset` · `AttackTokens` |
| 캐릭터 | `Control` | 3 | 조종, 적 행동 | `PlayerPilot` · `EnemyControl` |
| 스킬·입력 | `Input` | 1.5 | 키 입력, 키 변경 | `PlayerInputController` · `RebindManager` · `KeyBindingPreset` |
| 스킬·입력 | `Skill` | 2 | 스킬 데이터, 시전 상태, 설치기 | `SkillData` · `SkillState` · `Installation` |

## 맡지 않은 모듈

`Core` · `Stats` · `StateMachine` · `Entities` · `Progression` · `Battle` · `Deck` · `FlowScene` · `Vfx`

누가 맡는지는 아직 적지 않았다.

## 헷갈리는 경계

| 일 | 코드가 있는 곳 | 담당 |
|---|---|---|
| 스킬의 시전 범위 · 띄우기 높이 수치 | `Skill` (`SkillData`의 `hitDataList`) | 내 범위 |
| 적이 언제 · 무엇으로 공격하는지 | `AI` · `Control` | 내 범위 |
| 평타 판정 (`Attack` · `BasicAttackProfile`) | `Entities` | 범위 밖 |
| 피격 · 넉백 · 띄우기 물리 (`Combat` · `Physics`) | `Entities` | 범위 밖 |
| 공중 콤보 상태 전이 (`CombatStateRules`) | `Core` | 범위 밖 |
| 총공격 · 콤보 실행 · 전투 UI | `Battle` | 범위 밖 |

예: "띄운 적이 평타에 안 맞는다"는 평타 판정 문제라 `Entities` 쪽이다.

프리팹 · 씬 · 데이터 에셋의 담당은 따로 정한 것이 없다. 위 표는 스크립트 폴더 기준이다.
