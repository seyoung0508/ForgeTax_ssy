# 타격감 · 사운드 · 결전 세팅 가이드

`GameFeelManager`, `AudioManager`, `EndgameManager`는 **씬에 없어도 GameLoopManager가 실행 중에 자동으로 붙입니다.**
그래서 아무것도 하지 않아도 기본 파티클, 합성 효과음, 기본 도형 영주로 동작합니다.
아래 설정은 모양과 소리를 바꾸고 싶을 때 하는 작업입니다.

---

## 0. 한 번에 붙이기

메뉴 **Smithy → 4. 타격감·사운드·결전 매니저 추가**를 누르면 `Systems` 오브젝트에 세 컴포넌트가 붙습니다.
이렇게 하면 Inspector에서 값을 보고 바꿀 수 있습니다.

```text
Systems
├─ GameLoopManager
├─ RelicManager
├─ DayCycleManager
├─ TributeSystem
├─ GameFeelManager   ← 파티클 프리팹 5칸, 히트스톱·플래시·흔들림·글자 값
├─ AudioManager      ← 효과음 4칸, 피치 상승 값
└─ EndgameManager    ← 마지막 밤 석탄, 영주 체력, 결전 판정, 무대, 크레딧
```

---

## 1. 파티클 프리팹 1분 만에 만들기 (코드 없이)

GameFeelManager의 파티클 칸을 비워 두면 코드로 만든 기본 파티클(네모 입자)을 씁니다.
직접 만든 프리팹을 넣으면 그쪽을 씁니다. URP 프로젝트에서는 새 파티클에 URP 기본 파티클 머티리얼(ParticlesUnlit)이 자동으로 붙어서 동그란 입자로 나옵니다.

### 공통 순서

1. Hierarchy에서 우클릭 → **Effects → Particle System**.
2. Inspector 맨 위 메인 모듈에서:
   - **Looping** 끄기
   - **Play On Awake** 끄기 (GameFeelManager가 필요할 때 재생합니다)
   - **Simulation Space**: World
3. **Emission** 모듈: Rate over Time **0**, Bursts의 `+`를 눌러 Time 0에 Count를 적습니다 (아래 표).
4. 다 만들면 Hierarchy에서 Project 창의 `Assets/Prefabs` 폴더로 끌어 프리팹으로 만들고, 씬에 있는 것은 지웁니다.
5. `Systems → GameFeelManager`의 해당 칸에 프리팹을 끌어다 넣습니다.

> 숫자 두 개를 넣는 칸은 칸 오른쪽 ▼ 버튼에서 **Random Between Two Constants**를 고르면 됩니다.

### 불꽃 (Sparks Prefab)

| 위치 | 값 |
| --- | --- |
| Duration | 0.5 |
| Start Lifetime | 0.25 ~ 0.55 |
| Start Speed | 1.5 ~ 4 |
| Start Size | 0.015 ~ 0.03 |
| Start Color | 노랑 ~ 주황 (Random Between Two Colors) |
| Gravity Modifier | 1.2 |
| Emission → Bursts | Count 24 |
| Shape | Cone, Angle 35, Radius 0.03, Rotation X −90 (위로 뿜기) |
| Color over Lifetime | 켜기, 흰색 → 주황, 알파 255 → 0 |
| Renderer → Render Mode | **Stretched Billboard**, Speed Scale 0.04 |

### 대성공 폭발 (Great Burst Prefab)

불꽃 프리팹을 복제(Ctrl+D)한 뒤 아래만 바꿉니다.
Bursts Count **60**, Start Speed **2 ~ 5.5**, Start Size **0.02 ~ 0.05**, Shape **Sphere**(Radius 0.05), Gravity **0.6**.

### 연기 (Smoke Prefab)

| 위치 | 값 |
| --- | --- |
| Duration | 1 |
| Start Lifetime | 0.8 ~ 1.4 |
| Start Speed | 0.2 ~ 0.6 |
| Start Size | 0.15 ~ 0.35 |
| Start Rotation | 0 ~ 360 |
| Start Color | 회색, 알파 150 |
| Gravity Modifier | −0.05 (살짝 떠오름) |
| Emission → Bursts | Count 8 |
| Size over Lifetime | 켜기, 곡선을 0.6 → 1.6으로 커지게 |
| Color over Lifetime | 알파 255 → 0 |
| Renderer → Render Mode | Billboard |

### 파편 (Debris Prefab, 파괴 때)

| 위치 | 값 |
| --- | --- |
| Duration | 1.5 |
| Start Lifetime | 1 ~ 1.8 |
| Start Speed | 1.5 ~ 4 |
| 3D Start Size | 체크, X 0.02~0.06 / Y 0.01 / Z 0.02~0.05 |
| 3D Start Rotation | 체크, 0 ~ 360 |
| Gravity Modifier | 2 |
| Emission → Bursts | Count 30 |
| Shape | Sphere, Radius 0.1 |
| Rotation over Lifetime | 켜기, Separate Axes, −8 ~ 8 |
| Collision | 켜기, Type **World**, Dampen 0.4, Bounce 0.3 (바닥에서 튐) |
| Renderer → Render Mode | **Mesh**, Mesh에 **Cube** 선택 |

### 광열 (Frenzy Prefab)

불꽃과 같고 Start Color를 빨강~주황, Gravity −0.2, Bursts Count 50, Start Size 0.05~0.12로 바꿉니다.

---

## 2. AudioManager 연결

1. `Systems`에 AudioManager가 있는지 확인합니다 (0장 메뉴 또는 Add Component).
2. 효과음 칸 (비우면 코드로 합성한 소리를 씁니다):

| 칸 | 쓰이는 곳 |
| --- | --- |
| Hammer Clip | 모든 망치질. **이 클립 하나의 피치만 바꿔서** 단계·콤보에 따라 올라가는 소리를 냅니다 |
| Break Clip | 파괴, 손상의 덜컥 소리, 결전 피격 |
| Quench Clip | 담금질 '치익' |
| Bell Clip | 종, 하루 시작, 마지막 밤, 승리 화음 |

3. 피치 값 조정:

| 칸 | 기본값 | 뜻 |
| --- | --- | --- |
| Semitones Per Level | 0.25 | 강화 4단계마다 반음씩 올라감 |
| Max Level Semitones | 12 | 강화 단계로는 최대 한 옥타브까지 |
| Combo Scale | 0,2,4,5,7,9,11,12… | 콤보 n번째 타격의 음 (장음계). 손상·파괴가 나오면 처음으로 |
| Max Pitch | 2.6 | 너무 높아지지 않게 하는 상한 |
| Pitch Jitter | 0.015 | 같은 음이 기계적으로 들리지 않게 섞는 흔들림 |

피치 = 2^((단계 반음 + 콤보 음) / 12). 대성공은 한 옥타브 위 소리를 겹치고 짧은 화음을 더합니다. 손상은 낮게, 파괴는 Break Clip으로 냅니다.

---

## 3. EndgameManager 연결

### 흐름

1. 마지막 계약일(**BalanceConfig → Days**, 기본 15) 상납을 통과하면 **마지막 밤**이 됩니다. 석탄 +12개를 받고, 대장간·자판기를 평소처럼 쓸 수 있습니다.
2. 결전용 검을 담금질해서 **상납대에 올리고 종을 칩니다**. 상납대에서 가장 가치가 높은 완성품이 결전의 검이 됩니다.
3. 결전: 징세관이 물러나고, 카메라가 창살 앞으로 날아가고, 영주가 바닥에서 솟아오릅니다.
   - 합마다 검의 강화 단계로 판정을 굴립니다. 피해 = 20 × 단계 × (1 + 품질) × 판정 배수 (대성공 3, 성공 1.5, 유지 1, 손상 0.5)
   - 유지·손상이 나오면 영주의 반격으로 체력 −1, 성공·대성공이면 막아냅니다(PARRY).
   - 플레이어 체력은 3 + 보관대의 검 수 (최대 5)입니다.
   - 합마다 2% 확률로 검이 부러집니다 (수호 룬 같은 유물이 막아 줄 수 있음).
   - 검에 광열 게이지가 차 있으면 처음 3합은 부러지지 않고 피해 ×1.5입니다.
   - 클릭이나 Enter를 누르면 빨리 감기됩니다.
4. 승리하면 슬로모션 속에서 영주가 쓰러지고 창살이 물리로 날아갑니다. 패배하면 시점이 바닥으로 무너지며 화면이 붉게 물듭니다. 그 뒤 엔딩 크레딧이 흐르고 **R** 또는 버튼으로 처음부터 시작합니다.

### 무대 연결 (모두 선택 사항)

| 칸 | 비워 두면 | 직접 넣을 때 |
| --- | --- | --- |
| Lord | 기본 도형 영주(붉은 망토, 왕관, 큰 검)를 자동 생성 | 직접 만든 영주 오브젝트. 피벗은 발밑, 앞면(+Z)이 플레이어를 보게 |
| Lord Spawn | 징세관(TributeSystem의 Tax Collector) 위치 | 영주가 설 빈 오브젝트 |
| Duel Camera Anchor | 영주 앞 2.4m, 높이 1.45m에 자동 생성 | 결전 카메라 위치·방향을 정한 빈 오브젝트 |
| Bars | `CollectorBooth` 오브젝트의 `Bar_`로 시작하는 자식 | 승리 때 날아갈 창살들 |

메뉴 **Smithy → 3**으로 상납 구역을 만들었다면 이름이 맞으므로 아무것도 연결하지 않아도 됩니다.

### 수치 조정

| 칸 | 기본값 | 효과 |
| --- | --- | --- |
| Final Forge Coal | 12 | 마지막 밤에 더 받는 석탄 |
| Lord Max Hp | 12000 | 아래 승률표의 기준 |
| Base Hearts / Max Hearts | 3 / 5 | 플레이어 체력 |
| Break Chance Percent | 2 | 합마다 검이 부러질 확률 |
| Credits | 크레딧 문구 | 엔딩에서 흐르는 글 (리치 텍스트 사용 가능) |

참고 승률 (품질 +30%, 유물 없음, 시뮬레이션 4,000회):

| 결전의 검 | 체력 3 | 체력 4 | 체력 5 |
| --- | --- | --- | --- |
| +30 | 5% | 13% | 24% |
| +40 | 15% | 28% | 44% |
| +60 | 33% | 55% | 70% |
| +80 | 51% | 70% | 83% |
| +100 | 58% | 79% | 88% |

---

## 4. 빠른 테스트

엔드게임을 바로 보려면 마지막 날을 1일차로 당깁니다.

1. 메뉴 **Smithy → 2. BalanceConfig 에셋 만들기**를 누르고, 만들어진 에셋에서 **Days를 1**로 바꿉니다.
2. ▶ → 검 하나를 담금질해서 상납대에 올리고 → 종 → 정산하기. 할당량 250을 넘기면 마지막 밤이 됩니다.
3. 결전용 검을 상납대에 올리고 다시 종 → 결전.
4. 확인할 것:
   - 망치질마다 판정별 파티클과 `+15 GREAT!` 같은 3D 글자가 뜨는지
   - 콤보가 이어질수록 망치 소리가 음계를 따라 올라가는지
   - 대성공·파괴 때 화면이 잠깐 멈칫하고(히트스톱) 검이 하얗게 번쩍이는지
   - 결전 등장 → 합 → 승리/패배 → 크레딧 → R로 처음부터
5. 테스트가 끝나면 Days를 원래 값으로 되돌립니다.

### 자주 나는 문제

| 증상 | 원인과 해결 |
| --- | --- |
| 파티클이 분홍색 | 프리팹 Renderer의 Material이 비었거나 URP용이 아님 → ParticlesUnlit 지정 |
| 빌드에서만 기본 파티클이 안 보임 | 코드가 `Shader.Find`로 URP 파티클 셰이더를 찾는데, 빌드에 셰이더가 빠짐 → 파티클 프리팹을 넣거나 Graphics 설정의 Always Included Shaders에 `Universal Render Pipeline/Particles/Unlit` 추가 |
| 소리가 안 남 | 씬에 AudioListener 없음 (Main Camera에 기본으로 있음) |
| 3D 글자가 네모 | HUD의 Font에 한글 TMP 폰트 지정 (`+15 GREAT!`는 영문이라 기본 폰트로도 보입니다) |
| 결전 카메라가 벽 안에 들어감 | Duel Camera Anchor를 직접 만들어 연결 |
