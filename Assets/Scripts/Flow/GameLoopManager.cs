using System;
using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 게임 전체의 연결 허브. 씬에 하나만 둔다.
    /// 실제 일은 하위 매니저가 한다:
    ///  - DayCycleManager : 일차, 석탄, 할당량, 단계(Work / 정산 / 게임 오버)
    ///  - TributeSystem   : 상납대 합계, 종 → 정산 연출 → 통과/패배 판정
    ///  - RelicManager    : 보유 유물과 효과, 자판기 진열·뽑기
    /// 하위 매니저가 씬에 없으면 이 오브젝트에 자동으로 붙인다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameLoopManager : MonoBehaviour
    {
        public static GameLoopManager Instance { get; private set; }

        [Header("데이터 (비워 두면 기본값)")]
        [SerializeField] BalanceConfig balance;
        [Tooltip("0이면 매번 무작위")]
        [SerializeField] int seed;

        [Header("시작")]
        [Tooltip("켜면 타이틀 화면에서 시작. 끄면 바로 1일차부터 (빠른 테스트용)")]
        [SerializeField] bool showTitleScreen = true;

        [Header("씬 참조 (비워 두면 자동으로 찾음)")]
        [SerializeField] CameraViewController views;
        [SerializeField] PlayerInteraction player;
        [SerializeField] AnvilController anvil;
        [SerializeField] DayCycleManager dayCycle;
        [SerializeField] TributeSystem tribute;
        [SerializeField] RelicManager relics;
        [SerializeField] EndgameManager endgame;
        [SerializeField] GameFeelManager feel;
        [SerializeField] AudioManager audioManager;
        [SerializeField] TitleMenu titleMenu;
        [SerializeField] PauseMenu pauseMenu;
        [SerializeField] TutorialGuide tutorialGuide;

        public BalanceConfig Balance => balance;
        public CameraViewController Views => views;
        public PlayerInteraction Player => player;
        public AnvilController Anvil => anvil;
        public DayCycleManager Days => dayCycle;
        public TributeSystem Tribute => tribute;
        public RelicManager Relics => relics;
        public EndgameManager Endgame => endgame;
        public GameFeelManager Feel => feel;
        public AudioManager Audio => audioManager;
        public TitleMenu Title => titleMenu;
        public PauseMenu Pause => pauseMenu;
        public bool IsPaused { get; private set; }
        public System.Random Rng { get; private set; }

        // ───────── 자주 쓰는 값 (하위 매니저로 전달) ─────────

        public GamePhase Phase => dayCycle != null ? dayCycle.Phase : GamePhase.Work;
        /// <summary>자유 행동(제련·거래·이동)이 가능한 단계: 평소 일과 + 마지막 밤.</summary>
        public bool IsFreePlay => !IsPaused && (Phase == GamePhase.Work || Phase == GamePhase.FinalForge);
        public bool InputLocked => !IsFreePlay;
        public int Day => dayCycle != null ? dayCycle.Day : 1;
        public int Coal => dayCycle != null ? dayCycle.Coal : 0;
        public long Quota => dayCycle != null ? dayCycle.Quota : 0;
        public long TributeTotal => tribute != null ? tribute.Total : 0;
        public bool TryUseCoal() => dayCycle != null && dayCycle.TryUseCoal();

        /// <summary>유물 보정까지 적용한 검의 실제 가치 (자판기·상납 모두 이 값).</summary>
        public long ValueOf(SwordObject sword)
        {
            if (sword == null) return 0;
            float mul = relics != null ? relics.ValueMultiplier : 1f;
            return (long)Math.Round(sword.BaseValue * (double)mul);
        }

        // ───────── 이벤트 (HUD 등이 구독) ─────────

        /// <summary>숫자 표시가 바뀔 수 있는 모든 순간.</summary>
        public event Action StateChanged;
        public event Action<GamePhase> PhaseChanged;
        public event Action<int> DayStarted;
        public event Action<string> ToastRaised;
        public event Action<StrikeResult> StrikeHappened;
        public event Action<SettlementResult> Settled;
        public event Action<SwordObject> SwordFinished;
        public event Action<bool> PausedChanged;

        // ───────── 수명 주기 ─────────

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("GameLoopManager가 두 개 있습니다. 나중 것을 지웁니다.", this);
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DOTween.Init();

            if (balance == null) balance = BalanceConfig.CreateDefault();
            Rng = seed != 0 ? new System.Random(seed) : new System.Random();

            if (views == null) views = FindAnyObjectByType<CameraViewController>();
            if (player == null) player = FindAnyObjectByType<PlayerInteraction>();
            if (anvil == null) anvil = FindAnyObjectByType<AnvilController>();
            if (relics == null) relics = FindOrAdd<RelicManager>();
            if (dayCycle == null) dayCycle = FindOrAdd<DayCycleManager>();
            if (tribute == null) tribute = FindOrAdd<TributeSystem>();
            if (endgame == null) endgame = FindOrAdd<EndgameManager>();
            if (feel == null) feel = FindOrAdd<GameFeelManager>();
            if (audioManager == null) audioManager = FindOrAdd<AudioManager>();
            if (titleMenu == null && showTitleScreen) titleMenu = FindOrAdd<TitleMenu>();
            if (pauseMenu == null) pauseMenu = FindOrAdd<PauseMenu>();
            if (tutorialGuide == null) tutorialGuide = FindOrAdd<TutorialGuide>();

            if (views == null) Debug.LogError("CameraViewController가 씬에 없습니다 (CameraRig에 붙이세요).", this);
            if (player == null) Debug.LogError("PlayerInteraction이 씬에 없습니다 (Main Camera에 붙이세요).", this);
        }

        T FindOrAdd<T>() where T : Component
        {
            T found = FindAnyObjectByType<T>();
            return found != null ? found : gameObject.AddComponent<T>();
        }

        void Start()
        {
            if (Instance != this) return;
            if (showTitleScreen && titleMenu != null) ShowTitle();
            else dayCycle.StartRun();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            HitStop.Reset();
        }

        /// <summary>씬을 다시 불러오지 않고 1일차부터 다시. 씬에 남은 검은 모두 지운다.</summary>
        public void RestartRun()
        {
            SetPaused(false);
            CleanupWorld();
            if (titleMenu != null) titleMenu.Hide();
            dayCycle.StartRun();
        }

        /// <summary>타이틀 화면의 '게임 시작'.</summary>
        public void StartNewGame() => RestartRun();

        /// <summary>타이틀 화면으로 (일시정지 메뉴의 '타이틀로').</summary>
        public void ShowTitle()
        {
            SetPaused(false);
            CleanupWorld();
            if (endgame != null) endgame.ResetEndgame();
            dayCycle.SetPhase(GamePhase.Title);
            if (titleMenu != null) titleMenu.Show();
        }

        void CleanupWorld()
        {
            HitStop.Reset();
            foreach (SwordSlotStation st in FindObjectsByType<SwordSlotStation>(FindObjectsSortMode.None)) st.TakeAll();
            foreach (SwordObject s in FindObjectsByType<SwordObject>(FindObjectsSortMode.None)) Destroy(s.gameObject);
            // 모루·화덕·손의 검 참조는 파괴된 오브젝트가 되어 Unity의 null 비교에서 null로 취급된다.
            if (views != null) views.Locked = false;
            Rng = seed != 0 ? new System.Random(seed) : new System.Random();
        }

        /// <summary>일시정지: 시간 0, 소리 멈춤, 입력 잠금. 카메라·UI 트윈(unscaled)은 계속 움직인다.</summary>
        public void SetPaused(bool paused)
        {
            if (IsPaused == paused) return;
            IsPaused = paused;
            HitStop.SetPaused(paused);
            AudioListener.pause = paused;
            PausedChanged?.Invoke(paused);
            StateChanged?.Invoke();
        }

        /// <summary>게임 종료 (에디터에서는 플레이 모드 종료).</summary>
        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ───────── 알림 (하위 매니저와 작업대가 호출) ─────────

        public void Toast(string message) => ToastRaised?.Invoke(message);
        public void NotifyStateChanged() => StateChanged?.Invoke();
        public void NotifyAnvilChanged() => StateChanged?.Invoke();

        public void NotifyStrike(StrikeResult result)
        {
            StrikeHappened?.Invoke(result);
            StateChanged?.Invoke();
        }

        public void RaisePhaseChanged(GamePhase phase)
        {
            PhaseChanged?.Invoke(phase);
            StateChanged?.Invoke();
        }

        public void RaiseDayStarted(int day)
        {
            DayStarted?.Invoke(day);
            StateChanged?.Invoke();
        }

        public void NotifySwordFinished(SwordObject sword) => SwordFinished?.Invoke(sword);

        public void RaiseSettled(SettlementResult result)
        {
            Settled?.Invoke(result);
            StateChanged?.Invoke();
        }
    }
}
