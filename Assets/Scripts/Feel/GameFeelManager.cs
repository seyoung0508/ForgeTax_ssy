using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 망치질 손맛 연출 담당. 모루의 Impacted 이벤트(망치가 닿는 순간)를 받아
    /// 판정별 파티클 · 3D 플로팅 텍스트 · 히트스톱 · 히트 플래시 · 카메라 흔들림 · 효과음을 한꺼번에 낸다.
    /// 씬에 없으면 GameLoopManager가 자동으로 붙인다. 프리팹을 비워 두면 코드로 만든 기본 파티클을 쓴다.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class GameFeelManager : MonoBehaviour
    {
        public static GameFeelManager Instance { get; private set; }

        [Header("파티클 프리팹 (비우면 기본 파티클 자동 생성)")]
        [SerializeField] ParticleSystem sparksPrefab;
        [SerializeField] ParticleSystem greatBurstPrefab;
        [SerializeField] ParticleSystem smokePrefab;
        [SerializeField] ParticleSystem debrisPrefab;
        [SerializeField] ParticleSystem frenzyPrefab;

        [Header("히트스톱 (초, Time.timeScale을 잠깐 0.05로)")]
        [SerializeField] float hitStopGreat = 0.05f;
        [SerializeField] float hitStopBreak = 0.07f;
        [SerializeField] float hitStopDamage = 0.02f;
        [SerializeField] float hitStopSuccess = 0f;

        [Header("히트 플래시 (검이 하얗게 번쩍)")]
        [SerializeField] Color flashColor = Color.white;
        [SerializeField] float flashIntensityGreat = 4f;
        [SerializeField] float flashIntensitySuccess = 1.5f;
        [SerializeField] float flashDuration = 0.1f;

        [Header("카메라 흔들림 (세기 m)")]
        [SerializeField] float shakeGreat = 0.06f;
        [SerializeField] float shakeBreak = 0.15f;
        [SerializeField] float shakeDamage = 0.03f;
        [SerializeField] float shakeFrenzy = 0.08f;

        [Header("플로팅 텍스트")]
        [SerializeField] float textSize = 2.2f;
        [SerializeField] float textRise = 0.35f;
        [SerializeField] float textDuration = 0.9f;
        [SerializeField] Vector3 textOffset = new Vector3(0f, 0.25f, 0f);

        readonly Dictionary<FeelParticle, ParticleSystem> _templates = new Dictionary<FeelParticle, ParticleSystem>();
        readonly Dictionary<FeelParticle, Stack<ParticleSystem>> _pool = new Dictionary<FeelParticle, Stack<ParticleSystem>>();
        AnvilController _anvil;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;

            var templateRoot = new GameObject("FeelParticleTemplates").transform;
            templateRoot.SetParent(transform, false);
            Register(FeelParticle.Sparks, sparksPrefab, templateRoot);
            Register(FeelParticle.GreatBurst, greatBurstPrefab, templateRoot);
            Register(FeelParticle.Smoke, smokePrefab, templateRoot);
            Register(FeelParticle.Debris, debrisPrefab, templateRoot);
            Register(FeelParticle.Frenzy, frenzyPrefab, templateRoot);
        }

        void Register(FeelParticle kind, ParticleSystem prefab, Transform root)
        {
            _templates[kind] = prefab != null ? prefab : ParticleFactory.Create(kind, root);
            _pool[kind] = new Stack<ParticleSystem>();
        }

        void Start()
        {
            GameLoopManager game = GameLoopManager.Instance;
            _anvil = game != null ? game.Anvil : FindAnyObjectByType<AnvilController>();
            if (_anvil != null) _anvil.Impacted += OnImpact;
        }

        void OnDestroy()
        {
            if (_anvil != null) _anvil.Impacted -= OnImpact;
            if (Instance == this) Instance = null;
        }

        // ───────── 망치 타격 ─────────

        void OnImpact(StrikeResult r, Vector3 point, SwordObject sword)
        {
            CameraViewController views = GameLoopManager.Instance != null ? GameLoopManager.Instance.Views : null;
            Vector3 textAt = point + textOffset;
            string level = r.Outcome == Outcome.Break ? "" : $"+{r.LevelAfter} ";

            switch (r.Outcome)
            {
                case Outcome.Great:
                    Play(FeelParticle.GreatBurst, point);
                    Play(FeelParticle.Sparks, point);
                    if (sword != null) sword.PlayHitFlash(flashColor, flashIntensityGreat, flashDuration * 1.5f);
                    HitStop.Play(hitStopGreat);
                    if (views != null) views.Shake(shakeGreat, 0.3f);
                    FloatingText.Spawn(textAt, $"{level}GREAT!", new Color(1f, 0.82f, 0.25f), textSize * 1.3f, textRise * 1.3f, textDuration);
                    break;

                case Outcome.Success:
                    Play(FeelParticle.Sparks, point);
                    if (sword != null) sword.PlayHitFlash(flashColor, flashIntensitySuccess, flashDuration);
                    HitStop.Play(hitStopSuccess);
                    FloatingText.Spawn(textAt, $"{level}SUCCESS", new Color(0.5f, 0.8f, 1f), textSize, textRise, textDuration);
                    break;

                case Outcome.Hold:
                    Play(FeelParticle.Sparks, point, 0.5f);
                    FloatingText.Spawn(textAt, $"{level}HOLD", new Color(0.8f, 0.8f, 0.82f), textSize * 0.85f, textRise, textDuration);
                    break;

                case Outcome.Damage:
                    Play(FeelParticle.Smoke, point);
                    Play(FeelParticle.Sparks, point, 0.3f);
                    HitStop.Play(hitStopDamage);
                    if (views != null) views.Shake(shakeDamage, 0.25f);
                    FloatingText.Spawn(textAt, $"{level}DAMAGE", new Color(1f, 0.45f, 0.35f), textSize, textRise * 0.6f, textDuration);
                    break;

                case Outcome.Break:
                    Play(FeelParticle.Debris, point);
                    Play(FeelParticle.Smoke, point);
                    Play(FeelParticle.Sparks, point);
                    HitStop.Play(hitStopBreak);
                    if (views != null) views.Shake(shakeBreak, 0.5f, 30);
                    FloatingText.Spawn(textAt, "BREAK!", new Color(1f, 0.2f, 0.15f), textSize * 1.6f, textRise * 0.5f, textDuration * 1.3f);
                    break;
            }

            if (r.Converted)
                FloatingText.Spawn(textAt + Vector3.up * 0.12f, "GUARD!", new Color(0.55f, 0.75f, 1f), textSize * 0.8f, textRise, textDuration);

            if (r.FrenzyStarted)
            {
                Play(FeelParticle.Frenzy, point);
                if (views != null) views.Shake(shakeFrenzy, 0.5f, 15);
                FloatingText.Spawn(textAt + Vector3.up * 0.25f, "FRENZY!", new Color(1f, 0.45f, 0.15f), textSize * 1.5f, textRise * 1.5f, textDuration * 1.4f);
            }

            if (AudioManager.Instance != null) AudioManager.Instance.PlayHammer(r);
        }

        // ───────── 공용 API (결전 연출에서도 사용) ─────────

        /// <summary>파티클을 한 번 터뜨린다. countScale로 개수를 줄이거나 늘린다.</summary>
        public void Play(FeelParticle kind, Vector3 position, float countScale = 1f)
        {
            if (!_templates.TryGetValue(kind, out ParticleSystem template) || template == null) return;
            Stack<ParticleSystem> pool = _pool[kind];
            ParticleSystem ps = null;
            while (pool.Count > 0 && ps == null) ps = pool.Pop();
            if (ps == null)
            {
                ps = Instantiate(template, transform);
                ps.name = template.name + " (pooled)";
            }

            ps.transform.position = position;
            ps.gameObject.SetActive(true);
            ps.Clear(true);
            // 버스트 개수를 템플릿 기준으로 다시 맞춘다 (이전 재생에서 줄였을 수 있으므로 매번).
            ParticleSystem.EmissionModule em = ps.emission;
            ParticleSystem.EmissionModule templateEm = template.emission;
            var bursts = new ParticleSystem.Burst[templateEm.burstCount];
            templateEm.GetBursts(bursts);
            for (int i = 0; i < bursts.Length; i++)
                bursts[i].count = new ParticleSystem.MinMaxCurve(Mathf.Max(1f, Mathf.Round(bursts[i].count.constantMax * countScale)));
            em.SetBursts(bursts);
            ps.Play(true);

            float life = ps.main.duration + ps.main.startLifetime.constantMax + 0.2f;
            DOVirtual.DelayedCall(life, () =>
            {
                if (ps == null) return;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.gameObject.SetActive(false);
                pool.Push(ps);
            }, false).SetLink(ps.gameObject);
        }

        public void Text(Vector3 position, string text, Color color, float sizeScale = 1f)
        {
            FloatingText.Spawn(position, text, color, textSize * sizeScale, textRise, textDuration);
        }
    }
}
