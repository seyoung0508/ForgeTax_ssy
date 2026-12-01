using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 효과음. 망치 소리 클립 하나만으로도 경쾌하게 들리도록 피치를 음계에 맞춰 올린다:
    ///  - 강화 단계가 오를수록 반음씩 천천히 상승 (기본 4단계마다 반음, 최대 한 옥타브)
    ///  - 콤보(손상 없이 이어진 타격, 광열 중 연타)가 쌓일수록 장음계를 한 칸씩 올라감
    ///  - 판정별로 소리를 덧입힘 (대성공은 한 옥타브 위 소리를 겹침, 손상은 낮게, 파괴는 파괴음)
    /// 클립 칸을 비워 두면 코드로 합성한 소리를 쓴다. 씬에 없으면 GameLoopManager가 자동으로 붙인다.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("클립 (비우면 합성음)")]
        [SerializeField] AudioClip hammerClip;
        [SerializeField] AudioClip breakClip;
        [SerializeField] AudioClip quenchClip;
        [SerializeField] AudioClip bellClip;

        [Header("볼륨")]
        [Range(0f, 1f)] [SerializeField] float masterVolume = 0.8f;
        [Range(0f, 1f)] [SerializeField] float hammerVolume = 0.8f;

        [Header("피치 상승")]
        [Tooltip("강화 1단계당 올라가는 반음 수 (0.25 = 4단계마다 반음)")]
        [SerializeField] float semitonesPerLevel = 0.25f;
        [SerializeField] float maxLevelSemitones = 12f;
        [Tooltip("콤보 n번째 타격의 음 (장음계 반음 단위). 끝에 닿으면 마지막 값 유지")]
        [SerializeField] int[] comboScale = { 0, 2, 4, 5, 7, 9, 11, 12, 14, 16, 17, 19, 21, 23, 24 };
        [Tooltip("피치 상한 (너무 높으면 귀가 아픔)")]
        [SerializeField] float maxPitch = 2.6f;
        [Tooltip("같은 피치가 기계적으로 들리지 않게 섞는 작은 흔들림")]
        [SerializeField] float pitchJitter = 0.015f;

        [SerializeField] int voices = 10;

        AudioSource[] _sources;
        int _next;
        GameLoopManager _game;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;

            if (hammerClip == null) hammerClip = ProceduralClips.AnvilClang();
            if (breakClip == null) breakClip = ProceduralClips.Crash();
            if (quenchClip == null) quenchClip = ProceduralClips.Hiss();
            if (bellClip == null) bellClip = ProceduralClips.Bell();

            _sources = new AudioSource[Mathf.Max(2, voices)];
            for (int i = 0; i < _sources.Length; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f; // 2D: 1인칭 고정 시점이라 위치감보다 선명함이 중요
                _sources[i] = src;
            }
        }

        void Start()
        {
            _game = GameLoopManager.Instance;
            if (_game == null) return;
            _game.PhaseChanged += OnPhaseChanged;
            _game.Settled += OnSettled;
            _game.SwordFinished += OnSwordFinished;
            _game.DayStarted += OnDayStarted;
            if (_game.Relics != null) _game.Relics.Acquired += OnRelicAcquired;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_game == null) return;
            _game.PhaseChanged -= OnPhaseChanged;
            _game.Settled -= OnSettled;
            _game.SwordFinished -= OnSwordFinished;
            _game.DayStarted -= OnDayStarted;
            if (_game.Relics != null) _game.Relics.Acquired -= OnRelicAcquired;
        }

        // ───────── 망치 ─────────

        /// <summary>판정·강화 단계·콤보에 맞춘 망치 소리.</summary>
        public void PlayHammer(StrikeResult r)
        {
            float pitch = HammerPitch(r.LevelAfter, r.Combo);
            float vol = hammerVolume;

            switch (r.Outcome)
            {
                case Outcome.Great:
                    Play(hammerClip, pitch, vol);
                    Play(hammerClip, Mathf.Min(maxPitch, pitch * 2f), vol * 0.45f); // 반짝이는 옥타브
                    PlayArpeggio(new[] { 0, 4, 7, 12 }, 0.05f, pitch, vol * 0.25f);
                    break;
                case Outcome.Success:
                    Play(hammerClip, pitch, vol);
                    break;
                case Outcome.Hold:
                    Play(hammerClip, pitch * 0.94f, vol * 0.7f);
                    break;
                case Outcome.Damage:
                    Play(hammerClip, pitch * 0.7f, vol * 0.8f);
                    Play(breakClip, 1.8f, vol * 0.25f);
                    break;
                case Outcome.Break:
                    Play(breakClip, 1f, 1f);
                    Play(hammerClip, 0.5f, vol * 0.7f);
                    break;
            }

            if (r.FrenzyStarted) PlayArpeggio(new[] { 0, 4, 7, 12, 16, 19, 24 }, 0.04f, 1f, 0.35f);
        }

        /// <summary>단계(반음 천천히) + 콤보(장음계 한 칸씩)를 합친 피치. 2^(반음/12).</summary>
        public float HammerPitch(int level, int combo)
        {
            float levelSemis = Mathf.Min(maxLevelSemitones, Mathf.Max(0, level) * semitonesPerLevel);
            int idx = Mathf.Clamp(combo - 1, 0, comboScale.Length - 1);
            float comboSemis = comboScale.Length > 0 ? comboScale[idx] : 0f;
            float pitch = Mathf.Pow(2f, (levelSemis + comboSemis) / 12f);
            pitch *= 1f + Random.Range(-pitchJitter, pitchJitter);
            return Mathf.Clamp(pitch, 0.3f, maxPitch);
        }

        // ───────── 그 밖의 소리 ─────────

        void OnPhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.SettlementConfirm) Play(bellClip, 1f, 0.6f);
            if (phase == GamePhase.FinalForge) PlayArpeggio(new[] { 0, 3, 7, 10, 12 }, 0.12f, 0.8f, 0.4f, bellClip);
        }

        void OnSettled(SettlementResult r)
        {
            if (r.Passed) PlayArpeggio(new[] { 0, 4, 7, 12 }, 0.09f, 1f, 0.45f);
            else
            {
                Play(breakClip, 0.6f, 0.6f);
                PlayArpeggio(new[] { 0, -3, -6 }, 0.18f, 0.7f, 0.4f);
            }
        }

        void OnSwordFinished(SwordObject s) => Play(quenchClip, Random.Range(0.95f, 1.05f), 0.7f);
        void OnDayStarted(int day) => Play(bellClip, 1.5f, 0.25f);
        void OnRelicAcquired(RelicData r)
        {
            int[] notes = r.rarity == RelicRarity.Legendary ? new[] { 0, 4, 7, 11, 14, 19 } : new[] { 0, 7, 12 };
            PlayArpeggio(notes, 0.06f, 1.2f, 0.4f);
        }

        // ───────── 결전용 ─────────

        public void PlayDuelHit(Outcome outcome, int round) =>
            PlayHammer(new StrikeResult { Outcome = outcome, LevelAfter = 0, Combo = round });

        public void PlayBell(float pitch = 1f, float volume = 0.6f) => Play(bellClip, pitch, volume);
        public void PlayCrash(float pitch = 1f, float volume = 1f) => Play(breakClip, pitch, volume);

        public void PlayVictory() => PlayArpeggio(new[] { 0, 4, 7, 12, 16, 19, 24 }, 0.11f, 1f, 0.5f, bellClip);
        public void PlayDefeat()
        {
            Play(breakClip, 0.5f, 0.8f);
            PlayArpeggio(new[] { 0, -2, -5, -9 }, 0.25f, 0.6f, 0.45f, bellClip);
        }

        // ───────── 재생 ─────────

        /// <summary>효과음 볼륨 (0~1). 일시정지 메뉴의 슬라이더가 바꾸고 PlayerPrefs에 저장한다.</summary>
        public float SfxVolume
        {
            get => masterVolume;
            set => masterVolume = Mathf.Clamp01(value);
        }

        public void Play(AudioClip clip, float pitch, float volume)
        {
            if (clip == null || _sources == null) return;
            AudioSource src = _sources[_next];
            _next = (_next + 1) % _sources.Length;
            src.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
            src.PlayOneShot(clip, Mathf.Clamp01(volume) * masterVolume);
        }

        /// <summary>같은 클립으로 음을 차례로 낸다 (반음 단위). 히트스톱과 무관하게 실제 시간으로 진행.</summary>
        public void PlayArpeggio(int[] semitones, float interval, float basePitch, float volume, AudioClip clip = null)
        {
            AudioClip c = clip != null ? clip : hammerClip;
            for (int i = 0; i < semitones.Length; i++)
            {
                float p = basePitch * Mathf.Pow(2f, semitones[i] / 12f);
                if (i == 0) Play(c, p, volume);
                else DOVirtual.DelayedCall(interval * i, () => Play(c, p, volume), true).SetLink(gameObject);
            }
        }
    }
}
