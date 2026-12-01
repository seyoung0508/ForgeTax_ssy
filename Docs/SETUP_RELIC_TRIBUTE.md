# 유물 자판기 · 상납 · 일차 루프 세팅 가이드

Unity 6000.2.8f1, URP, Input System 전용 프로젝트 기준입니다.
이 문서의 스크립트는 모두 `Assets/Scripts` 아래 `Smithy` 네임스페이스에 있습니다.

---

## 0. 준비 (한 번만)

1. **DOTween**: 에셋 스토어에서 받은 뒤 `Tools → Demigiant → DOTween Utility Panel → Setup DOTween...`을 한 번 누릅니다.
   이 프로젝트는 DOTween 핵심 기능만 쓰므로 모듈 체크는 기본값이면 됩니다.
2. **TextMeshPro 기본 리소스**: `Window → TextMeshPro → Import TMP Essential Resources`.
3. **한글 폰트 (필수)**: TMP 기본 폰트에는 한글이 없어서 글자가 네모(□)로 나옵니다.
   1. 한글 `.ttf`(예: Noto Sans KR, 나눔고딕)를 `Assets/Fonts`에 넣습니다.
   2. 폰트 파일을 우클릭하고 `Create → TextMeshPro → Font Asset → SDF`를 고릅니다. 기본값이 Dynamic이라 쓰는 글자가 그때그때 추가됩니다.
   3. 만든 폰트 에셋을 아래 HUD 오브젝트의 **ForgeHud → Font** 칸에 넣습니다. 3D 글자(자판기 화면, 유물 카드)도 이 폰트를 씁니다.

### 예전 버전 파일을 갖고 계시다면

이번 버전에서 아래 두 파일이 없어졌습니다. 프로젝트에 남아 있으면 지워 주세요 (이름이 겹쳐 컴파일 오류가 납니다).

- `Assets/Scripts/Data/RelicDefinition.cs` → `Relics/RelicData.cs`로 대체
- `Assets/Scripts/Stations/RelicPedestal.cs` → `Vending/RelicVendingMachine.cs`로 대체

`GameLoopManager`도 역할이 나뉘었습니다. 일차 진행은 `DayCycleManager`, 상납은 `TributeSystem`, 유물은 `RelicManager`가 맡습니다.

---

## 1. 빠른 방법: 메뉴 3번

대장간 구역(CameraRig, 모루, 화덕 등)이 이미 있는 씬을 열고, 위쪽 메뉴 **Smithy**에서 차례로 누릅니다.

| 메뉴 | 하는 일 |
| --- | --- |
| `Smithy → 1. 샘플 유물 에셋 만들기` | `Assets/Data/Relics`에 RelicData 12개를 만들고, 씬의 RelicManager에 연결 |
| `Smithy → 2. BalanceConfig 에셋 만들기` | `Assets/Data/BalanceConfig.asset`을 만들고 GameLoopManager에 연결 (선택) |
| `Smithy → 3. 자판기·상납대·종 배치 (기본 도형)` | 자판기, 상납대, 창살과 인간 징세관, 종, 보관대를 기본 도형으로 만들고 모든 칸을 연결. Systems·HUD·상점/상납 뷰 앵커가 없으면 함께 만듦 |

3번을 누른 뒤 할 일:

1. `HUD` 오브젝트의 **Font** 칸에 한글 폰트 에셋을 넣습니다.
2. 3번이 만든 오브젝트가 기존 배치와 겹치면 루트 오브젝트를 옮깁니다. 루트를 옮기면 자식은 함께 따라옵니다.
3. 씬을 저장(Ctrl+S)하고 ▶를 누릅니다.

> 3번을 다시 누르면 같은 이름의 자판기·상납대·종·보관대를 지우고 새로 만듭니다.

---

## 2. 손으로 배치하는 방법

메뉴를 쓰지 않을 때의 순서입니다. 좌표는 방 가운데(플레이어 발밑)가 원점인 기준입니다.

### 2-1. Systems와 HUD

1. 빈 오브젝트 `Systems`를 만들고 컴포넌트 4개를 붙입니다.
   - `GameLoopManager`: 비워 두면 씬에서 자동으로 찾습니다. Balance가 비면 기본값을 씁니다.
   - `RelicManager`: **Relic Pool**에 유물 에셋을 넣습니다 (아래 3장). 비워 두면 코드에 들어 있는 샘플 12종을 씁니다.
   - `DayCycleManager`: 설정할 칸이 없습니다.
   - `TributeSystem`: Altar, Tax Collector, Collect Point 칸을 연결합니다 (아래 2-4).

   하위 매니저 셋을 빼먹어도 GameLoopManager가 실행 중에 자동으로 붙이지만, 그러면 TributeSystem의 징세관 연출 칸이 비어 있게 됩니다.
2. 빈 오브젝트 `HUD`를 만들고 `ForgeHud`를 붙인 뒤 **Font**에 한글 폰트를 넣습니다. Canvas와 EventSystem은 실행할 때 코드가 만듭니다.

### 2-2. 카메라 뷰 추가

`CameraRig`의 **CameraViewController → Views** 목록에 상점과 상납 뷰가 있어야 A/D로 이동할 수 있습니다.

| Id | Anchor (빈 오브젝트) 위치 | 회전 | Field Of View |
| --- | --- | --- | --- |
| Shop | (-0.2, 1.6, 0) | (8, -90, 0) | 60 |
| Forge | (0, 1.55, -0.2) | (28, 0, 0) | 55 |
| Tribute | (0.2, 1.6, 0) | (8, 90, 0) | 60 |

### 2-3. 유물 자판기 (상점 구역, -X 쪽)

자판기의 앞면(로컬 +Z)이 방 가운데를 보도록 루트를 Y축으로 90° 돌립니다.

```text
RelicVendingMachine          [RelicVendingMachine]  위치 (-2.9, 0, 1.2) 회전 (0, 90, 0)
├─ ShakeBody                 (빈 오브젝트. 구매 때 이것이 흔들린다)
│  ├─ Body (Cube)            [BoxCollider 유지]  (0, 1, 0)  크기 (0.9, 2, 0.7)
│  ├─ Window (Cube)          콜라이더 삭제  (0, 1.4, 0.351)  크기 (0.8, 0.55, 0.01)
│  ├─ Offer_0 / 1 / 2        [BoxCollider (0.24, 0.5, 0.06), VendingOfferButton]  x = -0.26 / 0 / 0.26, y 1.4, z 0.38
│  │  ├─ Plate (Cube)        콜라이더 삭제  (0, -0.2, -0.02)  크기 (0.22, 0.06, 0.02)
│  │  └─ CardAnchor          (빈 오브젝트) (0, 0.04, 0.02)
│  ├─ CoinSlot               [BoxCollider (0.26, 0.14, 0.08), VendingCoinSlot]  (0.28, 0.95, 0.38)
│  │  └─ SlotFrame (Cube)    콜라이더 삭제  크기 (0.24, 0.12, 0.03)
│  ├─ Tray (Cube)            콜라이더 삭제  (0, 0.35, 0.4)  크기 (0.5, 0.15, 0.15)
│  └─ DispenseFrom           (빈 오브젝트) (0, 0.4, 0.3)
└─ DispensePresent           (빈 오브젝트) (0, 1.15, 0.9)
```

연결할 칸:

| 컴포넌트 | 칸 | 넣을 것 |
| --- | --- | --- |
| RelicVendingMachine | Offer Buttons | Offer_0, Offer_1, Offer_2 (비우면 자식에서 자동으로 찾음) |
| | Body | ShakeBody |
| | Coin Slot Point | CoinSlot |
| | Dispense From | DispenseFrom |
| | Dispense Present | DispensePresent |
| | Screen | 비워 두면 몸체 위에 자동 생성 |
| | Gacha Min Value | 뽑기에 넣을 검의 최소 가치 (기본 50) |
| VendingOfferButton (×3) | View | **Shop** |
| | Card Anchor | 자기 자식 CardAnchor |
| VendingCoinSlot | View | **Shop** |
| | Machine | RelicVendingMachine (비우면 부모에서 찾음) |

주의할 점:

- **크기를 키운(Scale ≠ 1) 오브젝트 밑에 Offer·CardAnchor·CoinSlot을 두지 마세요.** 카드와 검이 부모 크기를 따라 찌그러집니다. 모양은 콜라이더를 지운 도형 자식으로만 냅니다.
- 마우스를 올렸을 때 빛나게 하려면 도형 머티리얼에 **Emission을 켜고 색을 검정**으로 둡니다 (메뉴 3번이 만드는 머티리얼은 이미 그렇게 되어 있습니다).

### 2-4. 상납대, 창살 너머 징세관, 종 (상납 구역, +X 쪽)

```text
TributeAltar                 [BoxCollider center (0,0.9,0) size (0.9,0.25,1.9), SwordSlotStation]  위치 (2, 0, 0)
├─ Top (Cube)                콜라이더 삭제  (0, 0.85, 0)  크기 (0.8, 0.1, 1.8)
├─ Base (Cube)               콜라이더 삭제  (0, 0.4, 0)   크기 (0.6, 0.8, 1.5)
└─ Slot_0 ~ Slot_5           (빈 오브젝트) (-0.25, 0.92, -0.75 + 0.3 × i)   ← 검은 칸의 +X 방향으로 놓인다

CollectorBooth               위치 (3.3, 0, 0)
├─ WallLow (Cube)            [BoxCollider 유지] (0, 0.5, 0)  크기 (0.2, 1, 2.4)
├─ WallHigh (Cube)           [BoxCollider 유지] (0, 2.6, 0)  크기 (0.2, 0.8, 2.4)
├─ Bar_0 ~ Bar_8 (Cylinder)  콜라이더 삭제  (0, 1.6, -1 + 0.25 × i)  크기 (0.04, 0.6, 0.04)   ← 창살
├─ CollectPoint              (빈 오브젝트) (0.1, 1.3, 0)   ← 검이 빨려 들어가는 곳
└─ TaxCollector              (빈 오브젝트) (0.7, 0, 0)     ← 인간 징세관
   ├─ Body (Capsule)         콜라이더 삭제  (0, 1, 0)     크기 (0.5, 1, 0.5)
   └─ Head (Sphere)          콜라이더 삭제  (0, 2.15, 0)  크기 0.3

Bell                         [CapsuleCollider center (0,1.2,0) height 2.2 radius 0.4, BellStation]  위치 (2.3, 0, 1.6)
├─ PostL / PostR / Beam (Cube)  콜라이더 삭제
└─ BellPivot                 (빈 오브젝트) (0, 1.75, 0)   ← 종이 흔들리는 축
   └─ BellBody (Cylinder)    콜라이더 삭제  (0, -0.2, 0)  크기 (0.3, 0.18, 0.3)

Vault (선택, 결전용 보관대)   [BoxCollider, SwordSlotStation]  위치 (2.3, 0, -1.6)
└─ Slot_0 ~ Slot_2           회전 (0, 0, 90)  ← 검을 세워 둔다
```

연결할 칸:

| 컴포넌트 | 칸 | 넣을 것 |
| --- | --- | --- |
| SwordSlotStation (TributeAltar) | View / Kind | **Tribute / Tribute** |
| | Slots | Slot_0 ~ Slot_5 |
| BellStation | View | **Tribute** |
| | Bell Pivot | BellPivot |
| SwordSlotStation (Vault) | View / Kind | **Tribute / Vault** |
| | Slots | Slot_0 ~ Slot_2 |
| TributeSystem (Systems) | Altar | TributeAltar |
| | Tax Collector | TaxCollector |
| | Collect Point | CollectPoint |

---

## 3. 유물 에셋 만들기 (ScriptableObject)

1. Project 창의 `Assets/Data/Relics` 폴더에서 우클릭하고 **Create → Smithy → Relic Data**를 고릅니다.
2. 이름, 설명, 희귀도, **Price**(자판기 진열 가격 = 필요한 검 가치)를 채웁니다.
3. **Effects** 목록의 `+`로 효과를 추가합니다. 한 유물에 여러 효과를 넣을 수 있습니다.

| Type | Value | 그 밖의 칸 | 예시 |
| --- | --- | --- | --- |
| GreatChanceAdd | 대성공 +%p | Hot Zone Only, Frenzy Only로 조건 걸기 | 장인의 눈: 10 |
| SuccessChanceAdd | 성공 +%p | | |
| DamageChanceAdd | 손상 +%p (음수면 감소) | | 고운 숫돌: -2 |
| BreakChanceMultiply | 파괴 확률 배수 | | 운석 모루: 0.5 |
| BreakGuard | (안 씀) | **Chance**: 파괴를 유지로 바꿀 확률 | 수호 룬: Chance 0.5 |
| DamageGuard | (안 씀) | **Chance**, Frenzy Only | 끓는 피: Chance 1 + Frenzy Only |
| FrenzyDurationAdd | 광열 지속 +초 | | 불꽃 심장: 2 |
| FrenzyRequiredReduce | 광열 필요 게이지 − | | |
| FrenzyGaugeOnGreat | 대성공 때 게이지 + | | 연타의 북: 3 |
| MilestoneValueMultiply | 가치 배수 | **Levels**: 발동 단계들 | 이정표 각인: 2, Levels [5, 10, 20, 30] |
| GreatChainExtraLevel | 추가 강화 단계 | **Min Streak**: 대성공 연속 횟수 | 연쇄 망치: 1, Min Streak 2 |
| ValueMultiply | 모든 검 가치 배수 | | 1.1 |
| TributeMultiply | 정산 때 상납대 가치 배수 | | 장부 위조: 1.25 |
| CoalPerDay | 매일 석탄 + | | 2 |
| QuenchQualityAdd | 담금질 품질 + (0.1 = 10%) | Hot Zone Only 가능 | 0.1 |

4. `Systems → RelicManager → Relic Pool`에 만든 에셋을 끌어다 넣습니다. 목록에 있는 것만 자판기에 나옵니다.
5. 특정 유물을 바로 시험하려면 **Starting Relics**에 넣습니다. 런 시작부터 가지고 있습니다.

뽑기 희귀도는 RelicManager의 **Gacha Value Steps**(가치 경계)와 **Gacha Weights**(구간별 일반·희귀·전설 가중치)로 조절합니다.

---

## 4. 테스트 순서

1. ▶ 시작 → 화면 위에 "1일차 — 할당량 250"이 뜨는지 확인합니다.
2. 대장간: 철괴 상자 → 화덕(석탄 −1) → 풀무를 누르고 있기 → 모루에 올리기 → 클릭으로 두드리기 → 담금질통.
3. **3**(또는 D)으로 상납 구역에 갑니다. 완성된 검을 들고 상납대를 클릭하면 놓이고, 왼쪽 위 "상납대 합계"가 오릅니다.
4. **1**(또는 A)로 자판기에 갑니다. 진열 카드 위에 마우스를 올리면 가격과 효과가 보입니다.
   - 가격 이상의 완성된 검을 들고 카드를 클릭 → 검이 투입구로 들어가고, 자판기가 흔들리며 카드가 튀어나옵니다.
   - 투입구(CoinSlot)에 검을 넣으면 무작위 뽑기입니다.
   - 오른쪽 위 유물 목록에 추가되는지 확인합니다.
5. 유물 효과를 확인합니다. 예를 들어 이정표 각인은 +5에 닿을 때 "가치 ×2" 알림이 뜨고, 모루 패널의 가치 옆에 ×2가 붙습니다.
6. 종을 클릭 → 정산 창 → **정산하기(Enter)**.
   - 통과: 검이 창살 너머로 빨려 들어가고 징세관이 끄덕인 뒤 "다음 날" 창이 뜹니다. 할당량은 매일 1.32배입니다.
   - 미달: 징세관이 고개를 젓고 **패배** 창이 뜹니다. R 또는 Enter를 누르면 1일차부터 다시 합니다.
7. 빠르게 패배 화면을 보려면 상납대를 비운 채 종을 치고 정산하면 됩니다.

### 자주 나는 문제

| 증상 | 원인과 해결 |
| --- | --- |
| 한글이 네모로 나옴 | HUD의 Font에 한글 TMP 폰트 에셋 연결 (0장 3번) |
| A/D를 눌러도 상점·상납으로 안 감 | CameraViewController Views에 Shop·Tribute 앵커 없음 (2-2) |
| 자판기·종을 클릭해도 반응 없음 | 해당 컴포넌트의 View가 Shop/Tribute로 맞는지, 루트(또는 그 오브젝트)에 콜라이더가 있는지 확인 |
| 상납대 합계가 계속 0 | 상납대 SwordSlotStation의 Kind가 Tribute인지, TributeSystem의 Altar 칸 확인 |
| 카드·검이 찌그러져 보임 | 스케일을 바꾼 도형 밑에 슬롯·앵커를 둔 경우. 빈 오브젝트 밑으로 옮기기 |
| 호버해도 안 빛남 | 머티리얼 Emission 끔. Emission 켜고 색 검정 |

---

## 5. 아직 없는 것

- 영주와의 결전: 마지막 날을 통과하면 "계약 완수" 창만 뜹니다.
- 유물의 트리거–조건–효과 조합형 구조(`[SerializeReference]`)는 효과 종류 목록(enum)으로 단순화했습니다. 효과 종류를 늘리려면 `RelicEffectType`에 항목을 더하고 `RelicManager`에 처리 코드를 추가합니다.
