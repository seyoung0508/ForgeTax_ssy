# 3D 모델 교체 · 조명 · 타이틀 · 빌드 가이드

---

## 1. 3D 모델 교체 (Visual Swap)

### 원칙

**루트 오브젝트(콜라이더 + 스크립트)는 그대로 두고, 그 아래 '모양' 자식만 바꿉니다.**

```text
Anvil                          ← 그대로: AnvilController, BoxCollider, 위치
├─ (지울 것) Base / Waist / Top / Horn   ← 기본 도형
├─ (넣을 것) Anvil_Model (외부 프리팹)
├─ SwordSlot                   ← 그대로 (검이 놓이는 자리)
├─ HammerPivot                 ← 그대로 (회전축) → 안에 망치 모델
└─ SparkPoint                  ← 그대로 (불꽃이 튀는 자리)
```

- 하이라이트(마우스를 올리면 빛남)는 `RendererGroup`이 **자식의 모든 MeshRenderer / SkinnedMeshRenderer를 자동으로 찾아** 처리합니다. 모델을 바꿔도 코드를 고칠 필요가 없습니다.
- 외부 모델 머티리얼은 Emission이 꺼져 있는 경우가 많습니다. 처음 하이라이트될 때 그 렌더러의 머티리얼 복사본을 만들어 Emission을 켭니다. 텍스처와 원래 색은 그대로 둡니다.
- 모델 안에 콜라이더가 있어도 클릭은 됩니다(부모의 스크립트를 찾아 올라감). 다만 **Rigidbody는 지우세요.**
- 모델을 바꾼 뒤 **루트 콜라이더 크기를 모델에 맞게** 조절하세요. 클릭 영역이 됩니다.
- 모델이 놓일 자리(SwordSlot, Slot_n, CardAnchor, HandAnchor)는 **크기를 바꾼(Scale ≠ 1) 오브젝트 밑에 두지 마세요.** 검과 카드가 찌그러집니다.

### 오브젝트별 교체 방법

| 오브젝트 | 모델을 넣을 곳 | 주의 |
| --- | --- | --- |
| 모루 (AnvilController) | 루트 아래 아무 자식 | SwordSlot 높이를 모루 윗면에 맞추기 |
| 망치 | **HammerPivot 아래** | HammerPivot = 손잡이 끝(회전축). 망치는 HammerPivot의 로컬 X축으로 회전합니다. 대기 −35°, 들기 −75°, 타격 +4° (AnvilController에서 조정) |
| 화덕 (FurnaceController) | 루트 아래 | 화구·숯·불꽃 메쉬를 **Glow Objects**에 넣으면 불빛에 맞춰 함께 빛남. **Fire Light**에 Point Light 연결 |
| 풀무 (BellowsHandle) | 풀무 오브젝트 아래 | 눌릴 때 찌그러질 부분을 **Squash Target**에 연결 |
| 담금질통, 철괴 상자 | 루트 아래 | 담금질통의 물 표면을 **Water**에 연결하면 출렁임 |
| 자판기 (RelicVendingMachine) | **ShakeBody** 아래 | 흔들림이 ShakeBody에 걸리므로 모델은 그 아래에. Offer_0~2·CoinSlot 위치를 모델의 진열창·투입구에 맞추기 |
| 상납대·보관대·거치대 | 루트 아래 | Slot_n 위치·회전을 모델 윗면에 맞추기 (검은 칸의 +X 방향으로 놓임) |
| 종 (BellStation) | **BellPivot** 아래 | BellPivot = 종이 매달린 점 |
| 징세관 | TaxCollector 아래 | 결전 때 이 오브젝트가 작아지며 사라짐 |
| 영주 | EndgameManager의 **Lord**에 직접 연결 | 피벗은 발밑, 앞면(+Z)이 플레이어를 보게 |

### 검 모델 (등급별)

검은 강화 단계에 따라 등급(9개)이 바뀌므로 **등급마다 모델을 지정**합니다.

1. `Smithy → 2. BalanceConfig 에셋 만들기`로 에셋을 만들고 선택합니다.
2. **Tiers** 목록의 각 등급에서:
   - **Model Prefab**: 검 프리팹
   - **Model Offset / Model Euler / Model Scale**: 위치·회전·크기 보정
3. 검의 기준: **원점 = 손잡이와 날이 만나는 곳(가드), 날은 +X 방향.** 모델이 다르게 누워 있으면 Model Euler로 돌립니다. 흔히 날이 +Y로 서 있는 모델은 (0, 0, −90)입니다.
4. **달아오르는 부분 지정**: 날 메쉬 오브젝트에 `SwordGlowPart` 컴포넌트를 붙입니다. 없으면 이름에 `blade`가 든 메쉬, 그것도 없으면 검 전체가 달아오릅니다.
5. 모델 안의 콜라이더는 자동으로 지워지고, 검 루트의 BoxCollider가 모델 크기에 맞춰집니다.
6. Model Prefab이 빈 등급은 지금처럼 기본 도형 검으로 나옵니다. 그래서 한 등급씩 바꿔 가며 확인할 수 있습니다.

---

## 2. 대장간 조명

### 한 번에 적용

메뉴 **Smithy → 5. 대장간 조명 연출 적용**은 아래 설정을 한 번에 합니다.

| 항목 | 값 | 이유 |
| --- | --- | --- |
| 환경광 (Lighting → Environment) | Trilight, 하늘 (26,23,28) / 가운데 (18,13,11) / 바닥 (8,5,5) | 거의 꺼진 어둠. 불빛이 닿는 곳만 살아남 |
| 안개 | Exponential Squared, 밀도 0.07, 색 (9,6,5) | 방 구석이 어둠에 묻혀 공간이 깊어 보임 |
| Directional Light | 밝기 0.12, 푸른 달빛 | 따뜻한 불빛과 차가운 그림자의 대비 |
| 카메라 배경 | Solid Color, 거의 검정 | 하늘이 보이지 않게 |
| 화덕 Point Light | 주황 (255,115,30), 밝기 2.2, 범위 7, 부드러운 그림자 + **FireLightFlicker** | 주 조명. DOTween으로 일렁임 |
| 모루 보조광 | 연주황, 밝기 0.6, 범위 3, 그림자 없음 | 작업하는 손과 검을 살짝 비춤 |
| Global Volume | SampleSceneProfile (Bloom · Vignette · Tonemapping) | 달군 검과 불빛이 번지게 |

### FireLightFlicker (불빛 일렁임)

Point Light에 붙이는 컴포넌트입니다. DOTween으로 0.07~0.2초마다 밝기·색·위치를 무작위 목표로 부드럽게 옮기는 것을 반복합니다. 위치가 조금씩 움직여서 그림자도 살아 움직입니다.

| 칸 | 기본값 | 뜻 |
| --- | --- | --- |
| Base Intensity | −1 (Light의 원래 Intensity 사용) | 기준 밝기 |
| Flicker Amount | 0.3 | ±30% 일렁임 |
| Boost Multiplier | 2.3 | 풀무를 밟을 때 밝기 배수 |
| Step Time | 0.07 ~ 0.2초 | 작을수록 빠르게 흔들림 |
| Color A / B | 주황 ~ 연주황 | 이 사이에서 색이 바뀜 |
| Position Wobble | 0.03m | 그림자가 흔들리는 정도 |

화덕의 Glow Objects(화구, 숯)는 불빛의 실제 밝기를 따라 함께 빛납니다.

### 손으로 더 다듬기

1. **URP 그림자**: `Assets/Settings/PC_RPAsset` → Lighting → Additional Lights를 **Per Pixel**, **Cast Shadows** 켜기. Shadows → Max Distance 15 정도. 그래야 화덕 Point Light가 그림자를 만듭니다.
2. **카메라 후처리**: Main Camera → Rendering → **Post Processing 켜기**. 꺼져 있으면 Bloom이 안 보입니다.
3. **Bloom**: Global Volume 프로필에서 Threshold 0.9, Intensity 0.6~1.2. 달군 검이 너무 하얗게 번지면 Intensity를 낮춥니다.
4. **Vignette** 0.3, **Tonemapping** ACES, **Color Adjustments**: Post Exposure −0.3, Saturation −10. 어둡고 묵직한 느낌이 납니다.
5. 벽에 걸린 횃불은 작은 Point Light(밝기 0.8, 범위 2.5)에 FireLightFlicker를 붙이면 됩니다. Step Time을 화덕과 다르게 하면 따로 흔들려서 자연스럽습니다.
6. Point Light는 많을수록 무겁습니다. 그림자를 켜는 불빛은 화덕 하나만 두고, 나머지는 그림자를 끄세요.

---

## 3. 타이틀 · 일시정지 · 행동 가이드

세 가지 모두 **씬에 없으면 GameLoopManager가 자동으로 붙입니다.** 따로 할 일은 없고, 바꾸고 싶을 때만 `Systems`에 직접 붙여 값을 조정합니다.

| 컴포넌트 | 하는 일 | 조정할 수 있는 것 |
| --- | --- | --- |
| TitleMenu | 시작 화면: 로고, 게임 시작 / 조작법 안내 / 게임 종료. 카메라가 대장간을 비스듬히 내려다보며 천천히 흔들림 | 제목·부제·문구·버전 글자, Title Camera Anchor(카메라 자리), 흔들림 폭·주기 |
| PauseMenu | ESC: 계속하기, 전체 볼륨, 효과음 볼륨, 행동 가이드 켜기/끄기, 조작법, 타이틀로, 게임 종료 | 볼륨·가이드 설정은 PlayerPrefs에 저장 |
| TutorialGuide | 화면 위쪽에 지금 할 일 한 줄 + 대상 작업대 위에 빛나는 마름모 | 표시 색·크기·높이 |

- 행동 가이드는 상황을 보고 다음 할 일을 고릅니다. 예: "철괴 상자를 클릭해 새 검을 꺼내세요", "풀무를 누르고 있으면 빨리 달궈집니다 (온도 40 / 85)", "식었습니다 — 우클릭으로 집어 화덕에 다시 넣으세요". 대상이 다른 구역에 있으면 "(D 또는 3: 상납대로)"처럼 이동 키를 붙입니다.
- 빠른 테스트 때는 `Systems → GameLoopManager → Show Title Screen`을 끄면 바로 1일차부터 시작합니다.
- 일시정지 중에는 시간이 멈추고(히트스톱·결전 대기 포함) 소리가 멈춥니다. 정산 확인 창에서는 ESC가 '취소'라 일시정지가 열리지 않습니다.

---

## 4. 무료 3D 에셋 찾기

에셋 스토어에서 **Pricing: Free**로 거르고, 아래 키워드로 검색하세요. 에셋 목록과 라이선스는 자주 바뀌므로, 받기 전에 페이지에서 **지원 렌더 파이프라인(URP)**과 **라이선스**를 확인하세요.

| 필요한 것 | 검색 키워드 |
| --- | --- |
| 대장간 전체 | `blacksmith`, `medieval blacksmith`, `forge`, `smithy`, `workshop` |
| 모루·화덕·도구 | `anvil`, `furnace`, `blacksmith tools`, `hammer`, `tongs`, `bellows` |
| 검 | `fantasy sword`, `medieval weapons`, `sword pack`, `low poly weapons` |
| 방·소품 | `medieval interior`, `dungeon`, `tavern props`, `fantasy props`, `barrel crate` |
| 영주·징세관 | `medieval character`, `king`, `knight`, `noble` (애니메이션이 없어도 됨) |
| 불·연기 | `fire particle`, `torch`, `smoke VFX` |
| 스타일 통일 | `low poly medieval`, `stylized fantasy` (한 제작자의 팩으로 맞추면 어울림) |

에셋 스토어 밖에서 무료(CC0)로 받을 수 있는 곳도 있습니다: **Kenney**(로우폴리 키트), **Quaternius**(로우폴리 무기·캐릭터), **Poly Haven**(사실적 소품·텍스처·HDRI).

**받은 에셋이 분홍색으로 보이면** Built-in 렌더러용 머티리얼입니다. `Window → Rendering → Render Pipeline Converter`에서 **Built-in to URP**를 고르고, **Material Upgrade**에 체크한 뒤 Initialize And Convert를 누르세요.

---

## 5. PC용 .exe 빌드

### 빌드 전 점검

1. **메뉴 Smithy → 6. 빌드 설정 적용 (PC .exe)** 을 누릅니다.
   - 지금 열린 씬을 빌드 목록 **0번**으로 등록합니다. 게임은 이 씬 하나에서 타이틀부터 엔딩까지 진행됩니다.
   - 1920×1080, Fullscreen Window, 창 크기 조절 가능으로 설정합니다.
   - `Assets/Resources`에 머티리얼 2개를 만듭니다. 코드가 런타임에 쓰는 **URP Lit(Emission 켬)** 과 **URP Particles/Unlit** 셰이더가 빌드에서 빠지지 않게 하는 용도입니다. 이게 없으면 에디터에서는 보이던 검·불꽃이 빌드에서 분홍색이 되거나 사라질 수 있습니다.
2. **테스트용 설정 되돌리기**
   - BalanceConfig **Days**를 원래 값(15)으로
   - GameLoopManager **Show Title Screen** 켜기
   - RelicManager **Starting Relics** 비우기
3. **한글 폰트**: HUD의 Font에 넣은 TMP 폰트 에셋이 Dynamic이면, 원본 `.ttf`가 함께 빌드에 들어가야 글자가 만들어집니다. 폰트 에셋 Inspector에서 **Source Font File**이 연결되어 있는지 확인하세요.
4. **DOTween**: `Tools → Demigiant → DOTween Utility Panel → Setup DOTween`을 한 번 더 눌러 두면 안전합니다.

### Build Profiles (Unity 6)

1. **File → Build Profiles** → 왼쪽에서 **Windows**를 고릅니다. 처음이면 **Switch Platform**을 누릅니다.
2. **Scene List**에서 게임 씬이 체크되어 있고 0번인지 확인합니다. SampleScene 같은 쓰지 않는 씬은 체크를 끕니다.
3. **Player Settings** 버튼:
   - **Company Name / Product Name**: 창 제목과 저장 경로에 쓰입니다. 6번 메뉴는 Product Name을 `Shackled Anvil`로 둡니다. 영문을 권장하고, 화면에 보이는 제목은 타이틀 화면이 맡습니다.
   - **Icon**: 대표 아이콘 텍스처 지정
   - **Resolution and Presentation**: Fullscreen Mode = Fullscreen Window, Default 1920×1080, Resizable Window 켬
   - **Other Settings**:
     - Color Space = **Linear**
     - Active Input Handling = **Input System Package** (이미 그렇게 되어 있음)
     - Scripting Backend는 **Mono** 권장. IL2CPP는 Visual Studio C++ 빌드 도구가 따로 필요합니다.
     - Api Compatibility Level = .NET Standard 2.1
4. **Quality**(Project Settings → Quality): PC 기본 품질이 `PC_RPAsset`을 쓰는지 확인합니다.
5. **Development Build**는 끕니다. 문제를 찾을 때만 켜면 화면에 오류 로그가 보입니다.
6. **Build** → 출력 폴더는 **프로젝트 폴더 밖**의 빈 폴더(예: `D:\Builds\ShackledAnvil`)로 합니다. `Assets` 안에 만들면 다음 임포트 때 문제가 생깁니다.

### 빌드 후 확인

- 폴더에 `.exe`, `_Data` 폴더, `UnityPlayer.dll`, `MonoBleedingEdge` 폴더가 생깁니다. 배포할 때는 **폴더째** 압축하세요. exe만 보내면 실행되지 않습니다.
- 에디터가 없는 다른 PC에서 실행해 봅니다:
  - 타이틀 → 게임 시작
  - 한글 표시, 불꽃 파티클, 달군 검 발광, 소리
  - ESC 일시정지와 볼륨, 결전, 엔딩
  - '게임 종료' 버튼 (에디터에서는 플레이만 멈추고, 빌드에서만 실제로 꺼집니다)
- 문제가 생기면 로그를 봅니다: `%USERPROFILE%\AppData\LocalLow\<Company Name>\<Product Name>\Player.log`
- 빌드에서만 분홍색이면 위 1번(Resources 머티리얼)이나 Render Pipeline Converter를 다시 확인합니다. 빌드에서만 한글이 네모면 3번(Source Font File)을 확인합니다.
