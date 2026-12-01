using System;
using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 모루. 달군 검을 올리고 망치로 두드린다.
    /// - 5종 판정(파괴/손상/유지/성공/대성공) 확률 계산과 결과 적용
    /// - 광열(신들림) 게이지와 버스트 모드: 게이지가 차면 일정 시간 파괴 없음 + 고속 연타(누르고 있으면 자동)
    /// - 망치 DORotate, 검 DOPunchScale, 대성공·파괴 시 카메라 DOShakePosition
    /// 판정은 클릭 즉시 확정되고, 연출은 망치가 닿는 순간(Impact)에 맞춰 보여준다.
    /// </summary>
    public sealed class AnvilController : InteractableBase
    {
        [Header("위치")]
        [SerializeField] Transform swordSlot;
        [Tooltip("망치 자루 끝(회전축). 이 Transform의 로컬 X축으로 회전한다.")]
        [SerializeField] Transform hammerPivot;
        [Tooltip("불꽃이 튀는 위치 (비우면 swordSlot)")]
        [SerializeField] Transform sparkPoint;

        [Header("망치 각도 (로컬 오일러)")]
        [SerializeField] Vector3 hammerIdle = new Vector3(-35f, 0f, 0f);
        [SerializeField] Vector3 hammerRaised = new Vector3(-75f, 0f, 0f);
        [SerializeField] Vector3 hammerFrenzyRaised = new Vector3(-55f, 0f, 0f);
        [SerializeField] Vector3 hammerImpact = new Vector3(4f, 0f, 0f);

        [Header("망치 타이밍 (초)")]
        [SerializeField] float raiseTime = 0.08f;
        [SerializeField] float dropTime = 0.06f;
        [SerializeField] float recoverTime = 0.18f;
        [SerializeField] float frenzyTimeScale = 0.45f;

        [Header("타격감")]
        [SerializeField] float shakeGreat = 0.06f;
        [SerializeField] float shakeBreak = 0.14f;
        [SerializeField] float shakeFrenzyStart = 0.08f;
        [SerializeField] float hitStopGreat = 0.07f;
        [SerializeField] float hitStopBreak = 0.25f;
        [SerializeField] float hitStopNormal = 0.02f;

        float _cooldown;
        float _frenzyLeft;
        int _combo;
        bool _autoStrike;
        Sequence _hammerSeq;

        public SwordObject Sword { get; private set; }
        public bool InFrenzy => _frenzyLeft > 0f;
        public float FrenzyTimeLeft => _frenzyLeft;
        public float FrenzyDuration { get; private set; }
        public float CooldownLeft => Mathf.Max(0f, _cooldown);

        /// <summary>타격 결과 (HUD, 사운드 등이 구독). 판정 즉시 발행된다.</summary>
        public event Action<StrikeResult> Struck;
        public event Action<bool> FrenzyChanged;
        /// <summary>망치가 검에 닿는 순간 (판정, 타격 지점, 맞은 검). 파괴면 이 직후 검이 부서진다.</summary>
        public event Action<StrikeResult, Vector3, SwordObject> Impacted;

        public override bool SupportsHold => true;

        void Reset() => view = ViewId.Forge;

        void Awake()
        {
            if (swordSlot == null) swordSlot = transform;
            if (sparkPoint == null) sparkPoint = swordSlot;
            if (hammerPivot != null) hammerPivot.localEulerAngles = hammerIdle;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_cooldown > 0f) _cooldown -= dt;

            if (_frenzyLeft > 0f)
            {
                _frenzyLeft -= dt;
                if (_frenzyLeft <= 0f) EndFrenzy();
                else if (_autoStrike && _cooldown <= 0f) TryStrike();
            }
        }

        // ───────── 상호작용 ─────────

        public override bool CanInteract(PlayerInteraction p)
        {
            if (Sword == null) return p.Held != null && !p.Held.IsFinished && Balance != null && p.Held.Heat >= Balance.coolZoneMin;
            return true;
        }

        public override string GetPrompt(PlayerInteraction p)
        {
            BalanceConfig cfg = Balance;
            if (Sword == null)
            {
                if (p.Held == null) return "모루 — 달군 검을 들고 오세요";
                if (p.Held.IsFinished) return "완성된 검은 두드릴 수 없습니다";
                if (cfg != null && p.Held.Heat < cfg.coolZoneMin) return $"너무 식었습니다 (온도 {p.Held.Heat:0}) — 화덕에서 달구세요";
                return "모루에 올리기";
            }
            if (InFrenzy) return $"광열! 누르고 있으면 연타 — 남은 시간 {_frenzyLeft:0.0}초";
            if (cfg != null && Sword.Heat < cfg.coolZoneMin) return "식었습니다 — 우클릭으로 집어 화덕으로";
            return $"두드리기 (좌클릭) · 집기 (우클릭) — {Sword.DisplayName}";
        }

        public override void Interact(PlayerInteraction p, InteractionKind kind)
        {
            switch (kind)
            {
                case InteractionKind.Secondary:
                    if (Sword != null && !InFrenzy && HandsEmpty(p)) PickUp(p);
                    break;

                case InteractionKind.HoldStart:
                case InteractionKind.Click:
                    if (Sword == null)
                    {
                        Place(p);
                    }
                    else
                    {
                        TryStrike();
                        _autoStrike = kind == InteractionKind.HoldStart;
                    }
                    break;

                case InteractionKind.HoldEnd:
                    _autoStrike = false;
                    break;
            }
        }

        void Place(PlayerInteraction p)
        {
            if (!CanInteract(p)) return;
            Sword = p.ReleaseFromHand();
            _combo = 0;
            Sword.SetLocation(SwordLocation.Anvil);
            Sword.MoveTo(swordSlot, 0.15f);
            Game.NotifyAnvilChanged();
        }

        void PickUp(PlayerInteraction p)
        {
            SwordObject s = Sword;
            Sword = null;
            _autoStrike = false;
            p.TakeIntoHand(s);
            Game.NotifyAnvilChanged();
        }

        // ───────── 판정 ─────────

        /// <summary>현재 모루 위 검 기준 확률 (HUD 표시용).</summary>
        public OutcomeChances CurrentChances
        {
            get
            {
                if (Sword == null || Game == null) return default;
                ChanceMods mods = Game.Relics.ChanceModsFor(Game.Balance.ZoneOf(Sword.Heat), InFrenzy);
                return ForgeRules.Resolve(Game.Balance, Sword.Level, Sword.Heat, mods, InFrenzy);
            }
        }

        public float FrenzyRequired
        {
            get
            {
                if (Sword == null || Game == null) return 0f;
                return Game.Balance.FrenzyRequired(Sword.FrenzyCount + 1, Game.Relics.FrenzyRequiredReduce);
            }
        }

        void TryStrike()
        {
            if (Sword == null || Game == null || _cooldown > 0f) return;
            BalanceConfig cfg = Game.Balance;
            RelicManager relics = Game.Relics;
            bool frenzy = InFrenzy;
            HeatZone zone = cfg.ZoneOf(Sword.Heat);

            if (!frenzy && Sword.Heat < cfg.coolZoneMin)
            {
                Game.Toast("검이 식었습니다. 화덕에서 다시 달구세요.");
                return;
            }

            // 1) 확률 → 2) 난수 → 3) 유물 변환 (파괴·손상 방어, 하나만)
            ChanceMods mods = relics.ChanceModsFor(zone, frenzy);
            OutcomeChances chances = ForgeRules.Resolve(cfg, Sword.Level, Sword.Heat, mods, frenzy);
            Outcome outcome = chances.Roll(Game.Rng.NextDouble() * 100d);
            outcome = relics.ConvertOutcome(outcome, zone, frenzy, Game.Rng, out bool converted);

            var result = new StrikeResult
            {
                Outcome = outcome,
                Converted = converted,
                LevelBefore = Sword.Level,
                InFrenzy = frenzy
            };

            _cooldown = frenzy ? cfg.frenzyStrikeCooldown : cfg.strikeCooldown;
            SwordObject struckSword = Sword;
            _combo = outcome == Outcome.Break || outcome == Outcome.Damage ? 0 : _combo + 1;
            result.Combo = _combo;

            if (outcome == Outcome.Break)
            {
                // 상태는 즉시 정리하고, 검이 부서지는 모습은 망치가 닿을 때 보여준다.
                Sword = null;
                _autoStrike = false;
                result.LevelAfter = 0;
                result.TierName = "";
                PlayHammer(result, struckSword);
                Struck?.Invoke(result);
                Game.NotifyStrike(result);
                Game.NotifyAnvilChanged();
                return;
            }

            // 4) 결과 적용: 손상 -1, 나머지 +1
            int levelDelta = outcome == Outcome.Damage ? -1 : 1;
            int tierBefore = Sword.TierIndex;
            Sword.AddLevel(levelDelta);
            result.QualityDelta = Sword.AddQuality(cfg.QualityDeltaFor(outcome));
            Sword.GreatStreak = outcome == Outcome.Great ? Sword.GreatStreak + 1 : 0;
            if (!frenzy) Sword.SetHeat(Sword.Heat - cfg.heatLossPerStrike);

            // 4-1) 유물 시너지: 연쇄 추가 강화, 이정표 가치 배수, 대성공 게이지 보너스
            relics.AfterStrike(Sword, outcome, result.LevelBefore, frenzy);
            result.TierChanged = Sword.TierIndex != tierBefore;

            // 5) 광열 게이지 (광열 중에는 충전하지 않는다)
            if (!frenzy)
            {
                float gauge = outcome == Outcome.Great ? cfg.gaugeGreat
                    : outcome == Outcome.Damage ? cfg.gaugeDamage
                    : cfg.gaugeSuccessOrHold;
                Sword.FrenzyGauge = Mathf.Max(0f, Sword.FrenzyGauge + gauge);
                if (Sword.FrenzyGauge >= FrenzyRequired)
                {
                    result.FrenzyStarted = true;
                }
            }

            result.LevelAfter = Sword.Level;
            result.TierName = Sword.Tier != null ? Sword.Tier.name : "";
            result.ValueAfter = Game.ValueOf(Sword);

            PlayHammer(result, struckSword);
            if (result.FrenzyStarted) StartFrenzy();

            Struck?.Invoke(result);
            Game.NotifyStrike(result);
        }

        // ───────── 광열 ─────────

        void StartFrenzy()
        {
            BalanceConfig cfg = Game.Balance;
            FrenzyDuration = cfg.frenzyDuration + Game.Relics.FrenzyDurationAdd;
            _frenzyLeft = FrenzyDuration;
            Sword.FrenzyCount++;
            Sword.FrenzyGauge = 0f;
            if (Game.Views != null)
            {
                Game.Views.Locked = true;
                Game.Views.Shake(shakeFrenzyStart, 0.5f, 15);
            }
            Game.Toast("광열! 누르고 있으면 연타합니다");
            FrenzyChanged?.Invoke(true);
        }

        void EndFrenzy()
        {
            _frenzyLeft = 0f;
            _autoStrike = false;
            if (Sword != null) Sword.SetHeat(Game.Balance.frenzyEndHeat);
            if (Game.Views != null) Game.Views.Locked = false;
            FrenzyChanged?.Invoke(false);
            Game.NotifyAnvilChanged();
        }

        // ───────── 연출 ─────────

        void PlayHammer(StrikeResult result, SwordObject sword)
        {
            float k = result.InFrenzy ? frenzyTimeScale : 1f;
            Vector3 raised = result.InFrenzy ? hammerFrenzyRaised : hammerRaised;

            if (hammerPivot == null)
            {
                Impact(result, sword);
                return;
            }

            _hammerSeq?.Kill();
            _hammerSeq = DOTween.Sequence().SetLink(gameObject);
            _hammerSeq.Append(hammerPivot.DOLocalRotate(raised, raiseTime * k).SetEase(Ease.OutQuad));
            _hammerSeq.Append(hammerPivot.DOLocalRotate(hammerImpact, dropTime * k).SetEase(Ease.InQuad));
            _hammerSeq.AppendCallback(() => Impact(result, sword));
            _hammerSeq.Append(hammerPivot.DOLocalRotate(hammerIdle, recoverTime * k).SetEase(Ease.OutBack));
        }

        void Impact(StrikeResult result, SwordObject sword)
        {
            Vector3 at = sparkPoint != null ? sparkPoint.position : transform.position;

            // 연출 매니저가 있으면 파티클·글자·소리·히트스톱·흔들림은 그쪽에 맡기고, 검의 물리 반응만 여기서 한다.
            Impacted?.Invoke(result, at, sword);
            if (GameFeelManager.Instance != null)
            {
                if (sword == null) return;
                if (result.Outcome == Outcome.Break) sword.Shatter(at, whiteFlash: true);
                else sword.PlayStrikeReaction(result.Outcome, withFlash: false);
                return;
            }

            Color color = ForgeRules.ColorOf(result.Outcome);
            CameraViewController views = Game != null ? Game.Views : null;

            switch (result.Outcome)
            {
                case Outcome.Break:
                    if (sword != null) sword.Shatter(at);
                    views?.Shake(shakeBreak, 0.45f, 30);
                    HitStop.Play(hitStopBreak);
                    break;

                case Outcome.Great:
                    if (sword != null) sword.PlayStrikeReaction(result.Outcome);
                    SparkBurst.Emit(at, new Color(1f, 0.8f, 0.3f), 26, 1.6f);
                    views?.Shake(shakeGreat, 0.3f, 25);
                    HitStop.Play(hitStopGreat);
                    break;

                case Outcome.Damage:
                    if (sword != null) sword.PlayStrikeReaction(result.Outcome);
                    SparkBurst.Emit(at, color, 6, 0.8f);
                    HitStop.Play(hitStopNormal * 2f);
                    break;

                default:
                    if (sword != null) sword.PlayStrikeReaction(result.Outcome);
                    SparkBurst.Emit(at, new Color(1f, 0.6f, 0.2f), result.Outcome == Outcome.Success ? 14 : 8, 1.1f);
                    if (!result.InFrenzy) HitStop.Play(hitStopNormal);
                    break;
            }
        }
    }
}
