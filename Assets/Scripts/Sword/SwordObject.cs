using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 검 한 자루. 상태(강화 단계, 품질, 온도, 광열 게이지)와 외형(기본 도형 모델, 달아오름, 튕김, 파괴 파편)을 함께 가진다.
    /// 프리팹 없이 SwordObject.Create()로 기본 도형을 조립해서 만든다.
    /// 검은 손잡이(가드) 위치가 원점이고 +X 방향으로 날이 뻗는다. 슬롯 Transform의 +X가 날 방향이 된다.
    /// </summary>
    public sealed class SwordObject : MonoBehaviour
    {
        static int _nextId;
        static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

        BalanceConfig _cfg;
        Transform _model;
        Renderer _blade, _tip, _guard, _grip, _pommel;
        BoxCollider _collider;
        int _shownTier = -1;
        float _shownHeat = -1f;
        Tween _flash;
        readonly HashSet<string> _milestones = new HashSet<string>();

        // ───────── 상태 ─────────

        public int Id { get; private set; }
        public int Level { get; private set; }
        public int HighestLevel { get; private set; }
        public float Quality { get; private set; }
        public float Heat { get; private set; }
        public float FrenzyGauge { get; set; }
        public int FrenzyCount { get; set; }
        public int GreatStreak { get; set; }
        public bool IsFinished { get; private set; }
        public bool BreakShieldUsed { get; set; }
        public SwordLocation Location { get; private set; }
        /// <summary>유물(이정표 각인 등)이 이 검에만 곱한 가치 배수.</summary>
        public float ValueMultiplier { get; private set; } = 1f;

        public int TierIndex => _cfg != null ? _cfg.TierIndexFor(Level) : 0;
        public SwordTier Tier => _cfg != null ? _cfg.TierFor(Level) : null;
        public string DisplayName => $"+{Level} {(Tier != null ? Tier.name : "검")}";
        public HeatZone Zone => _cfg != null ? _cfg.ZoneOf(Heat) : HeatZone.Cold;

        /// <summary>유물 보정 전 가치. 실제 거래·정산 가치는 GameLoopManager.ValueOf()를 쓴다.</summary>
        public long BaseValue => _cfg != null ? (long)Math.Round(_cfg.SwordValue(Level, Quality) * (double)ValueMultiplier) : 0;

        /// <summary>단계·품질·온도·완성 여부가 바뀔 때마다 호출된다 (HUD 갱신용).</summary>
        public event Action<SwordObject> Changed;

        // ───────── 생성 ─────────

        public static SwordObject Create(BalanceConfig cfg, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("Sword");
            go.transform.SetPositionAndRotation(position, rotation);
            var sword = go.AddComponent<SwordObject>();
            sword.Init(cfg);
            return sword;
        }

        void Init(BalanceConfig cfg)
        {
            _cfg = cfg;
            Id = ++_nextId;
            name = $"Sword #{Id}";

            _model = new GameObject("Model").transform;
            _model.SetParent(transform, false);
            _blade = RuntimeMaterials.Primitive(PrimitiveType.Cube, "Blade", _model).GetComponent<Renderer>();
            _tip = RuntimeMaterials.Primitive(PrimitiveType.Cube, "Tip", _model).GetComponent<Renderer>();
            _guard = RuntimeMaterials.Primitive(PrimitiveType.Cube, "Guard", _model).GetComponent<Renderer>();
            _grip = RuntimeMaterials.Primitive(PrimitiveType.Cylinder, "Grip", _model).GetComponent<Renderer>();
            _pommel = RuntimeMaterials.Primitive(PrimitiveType.Sphere, "Pommel", _model).GetComponent<Renderer>();

            // 슬롯에 놓인 검을 클릭하면 이 콜라이더에 맞고, GetComponentInParent로 슬롯의 작업대를 찾는다.
            _collider = gameObject.AddComponent<BoxCollider>();

            ApplyTierVisual(force: true);
            ApplyHeatVisual(force: true);
        }

        void Update()
        {
            // 화덕 밖에서는 천천히 식는다. 화덕 안의 온도는 FurnaceController가 올린다.
            if (Location != SwordLocation.Furnace && Heat > 0f && _cfg != null)
                SetHeat(Heat - _cfg.ambientCoolingPerSecond * Time.deltaTime);

            if (_flash == null || !_flash.IsActive()) ApplyHeatVisual(force: false);
        }

        // ───────── 상태 변경 (규칙은 AnvilController가 정하고, 여기서는 값만 바꾼다) ─────────

        public void SetLocation(SwordLocation location)
        {
            Location = location;
            Changed?.Invoke(this);
        }

        public void SetHeat(float value)
        {
            float v = Mathf.Clamp(value, 0f, 100f);
            if (Mathf.Approximately(v, Heat)) return;
            bool zoneChanged = _cfg != null && _cfg.ZoneOf(v) != _cfg.ZoneOf(Heat);
            Heat = v;
            // 매 프레임 이벤트를 쏘지 않도록 구간이 바뀌거나 정수 단위가 바뀔 때만 알린다.
            if (zoneChanged || Mathf.FloorToInt(v) % 5 == 0) Changed?.Invoke(this);
        }

        /// <summary>강화 단계 변경. 등급이 바뀌었으면 true.</summary>
        public bool AddLevel(int delta)
        {
            int before = TierIndex;
            int max = _cfg != null ? _cfg.maxLevel : 299;
            Level = Mathf.Clamp(Level + delta, 0, max);
            HighestLevel = Mathf.Max(HighestLevel, Level);
            bool tierChanged = TierIndex != before;
            if (tierChanged) ApplyTierVisual(force: false);
            Changed?.Invoke(this);
            return tierChanged;
        }

        public float AddQuality(float delta)
        {
            float before = Quality;
            float min = _cfg != null ? _cfg.minQuality : -0.5f;
            Quality = Mathf.Max(min, Quality + delta);
            Changed?.Invoke(this);
            return Quality - before;
        }

        public void MultiplyValue(float factor)
        {
            if (factor <= 0f) return;
            ValueMultiplier *= factor;
            Changed?.Invoke(this);
        }

        /// <summary>같은 이정표가 두 번 발동하지 않도록 기록한다. 처음이면 true.</summary>
        public bool MarkMilestone(string key) => _milestones.Add(key);

        /// <summary>담금질로 완성. 이후 강화 불가.</summary>
        public void Finish(float qualityBonus)
        {
            if (IsFinished) return;
            if (qualityBonus != 0f) AddQuality(qualityBonus);
            IsFinished = true;
            SetHeat(0f);
            Changed?.Invoke(this);
        }

        // ───────── 이동 ─────────

        /// <summary>슬롯(Transform)으로 날아가 붙는다. 슬롯의 자식이 된다.</summary>
        public void MoveTo(Transform slot, float duration = 0.22f)
        {
            if (slot == null) return;
            transform.DOKill();
            transform.SetParent(slot, true);
            transform.DOLocalMove(Vector3.zero, duration).SetEase(Ease.OutCubic).SetLink(gameObject);
            transform.DOLocalRotateQuaternion(Quaternion.identity, duration).SetEase(Ease.OutCubic).SetLink(gameObject);
            transform.DOScale(Vector3.one, duration).SetLink(gameObject);
        }

        public void SetLayerRecursive(int layer)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
        }

        // ───────── 연출 ─────────

        /// <summary>망치가 닿은 순간의 반응. DOPunchScale로 튕기고, 판정에 따라 세기와 흔들림이 다르다.</summary>
        public void PlayStrikeReaction(Outcome outcome, bool withFlash = true)
        {
            _model.DOKill(true);
            _model.localScale = Vector3.one;
            _model.localPosition = Vector3.zero;

            float k;
            switch (outcome)
            {
                case Outcome.Great: k = 1.6f; break;
                case Outcome.Success: k = 1.0f; break;
                case Outcome.Hold: k = 0.6f; break;
                default: k = 0.8f; break;
            }

            _model.DOPunchScale(new Vector3(0.10f, 0.9f, 0.10f) * k, 0.25f, 8, 0.6f).SetLink(gameObject);
            _model.DOPunchPosition(Vector3.up * 0.025f * k, 0.25f, 6, 0.5f).SetLink(gameObject);

            if (outcome == Outcome.Damage)
            {
                // 손상: 좌우로 덜컥거리고 붉게 번쩍
                _model.DOShakeRotation(0.3f, new Vector3(0f, 12f, 4f), 18, 90f, true).SetLink(gameObject);
                if (withFlash) FlashEmission(new Color(1f, 0.15f, 0.1f) * 2f, 0.25f);
            }
            else if (outcome == Outcome.Great && withFlash)
            {
                FlashEmission(new Color(1f, 0.85f, 0.4f) * 5f, 0.35f);
            }
        }

        /// <summary>파괴: 파편으로 흩어지고 검 오브젝트는 사라진다.</summary>
        public void Shatter(Vector3 impactPoint, bool whiteFlash = false)
        {
            transform.DOKill();
            _model.DOKill();

            SwordTier tier = Tier;
            Color baseColor = tier != null ? tier.bladeColor : Color.gray;
            Color emission = CurrentHeatEmission();
            float length = tier != null ? tier.bladeLength : 0.6f;

            const int shardCount = 11;
            for (int i = 0; i < shardCount; i++)
            {
                GameObject shard = RuntimeMaterials.Primitive(PrimitiveType.Cube, "Shard", null, keepCollider: true);
                Transform t = shard.transform;
                float along = Mathf.Lerp(-0.15f, length, i / (float)(shardCount - 1));
                t.position = transform.TransformPoint(new Vector3(along, 0f, 0f));
                t.rotation = transform.rotation * Quaternion.Euler(0f, UnityEngine.Random.Range(-30f, 30f), 0f);
                t.localScale = new Vector3(UnityEngine.Random.Range(0.04f, 0.09f), 0.012f, UnityEngine.Random.Range(0.03f, 0.05f));
                Renderer shardRenderer = shard.GetComponent<Renderer>();
                RuntimeMaterials.Apply(shardRenderer, Block, baseColor, emission);
                if (whiteFlash)
                {
                    // 깨지는 순간 하얗게 번쩍였다가 원래 색으로
                    float k = 1f;
                    var block = new MaterialPropertyBlock();
                    DOTween.To(() => k, v =>
                        {
                            k = v;
                            RuntimeMaterials.Apply(shardRenderer, block, Color.Lerp(baseColor, Color.white, k), Color.Lerp(emission, Color.white * 4f, k));
                        }, 0f, 0.25f).SetLink(shard);
                }

                var rb = shard.AddComponent<Rigidbody>();
                rb.mass = 0.05f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.AddExplosionForce(4f, impactPoint, 0.8f, 0.4f, ForceMode.Impulse);
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * 0.02f, ForceMode.Impulse);

                shard.transform.DOScale(0f, 0.4f).SetDelay(2.2f).SetEase(Ease.InQuad).SetLink(shard)
                    .OnComplete(() => Destroy(shard));
            }

            SparkBurst.Emit(impactPoint, new Color(1f, 0.5f, 0.2f), 30, 2f, 0.025f);
            Destroy(gameObject);
        }

        /// <summary>등급에 맞춰 날 길이·폭·색을 바꾼다. 등급이 오를 때는 살짝 커졌다 돌아온다.</summary>
        void ApplyTierVisual(bool force)
        {
            int tierIndex = TierIndex;
            if (!force && tierIndex == _shownTier) return;
            bool upgraded = !force && tierIndex > _shownTier;
            _shownTier = tierIndex;

            SwordTier tier = Tier ?? new SwordTier();
            float len = tier.bladeLength;
            float w = tier.bladeWidth;
            const float thick = 0.012f;

            _blade.transform.localPosition = new Vector3(0.02f + len * 0.5f, 0f, 0f);
            _blade.transform.localScale = new Vector3(len, thick, w);
            _blade.transform.localRotation = Quaternion.identity;

            _tip.transform.localPosition = new Vector3(0.02f + len, 0f, 0f);
            _tip.transform.localScale = new Vector3(w * 0.72f, thick, w * 0.72f);
            _tip.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);

            _guard.transform.localPosition = Vector3.zero;
            _guard.transform.localScale = new Vector3(0.03f, 0.03f, tier.guardWidth);
            _guard.transform.localRotation = Quaternion.identity;

            _grip.transform.localPosition = new Vector3(-0.1f, 0f, 0f);
            _grip.transform.localScale = new Vector3(0.032f, 0.085f, 0.032f);
            _grip.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            _pommel.transform.localPosition = new Vector3(-0.2f, 0f, 0f);
            _pommel.transform.localScale = Vector3.one * 0.045f;

            float total = len + 0.25f;
            _collider.center = new Vector3((len + 0.02f - 0.23f) * 0.5f, 0f, 0f);
            _collider.size = new Vector3(total + 0.05f, 0.06f, Mathf.Max(tier.guardWidth, 0.08f));

            RuntimeMaterials.Apply(_guard, Block, tier.guardColor, Color.black);
            RuntimeMaterials.Apply(_grip, Block, tier.gripColor, Color.black);
            RuntimeMaterials.Apply(_pommel, Block, tier.guardColor, Color.black);
            _shownHeat = -1f; // 날 색을 다시 칠하도록

            if (upgraded)
            {
                _model.DOKill(true);
                _model.localScale = Vector3.one;
                _model.DOPunchScale(Vector3.one * 0.35f, 0.5f, 6, 0.4f).SetLink(gameObject);
                FlashEmission(tier.bladeColor * 4f, 0.5f);
            }
        }

        Color CurrentHeatEmission()
        {
            if (_cfg == null) return Color.black;
            float t = Heat / 100f;
            return _cfg.heatGradient.Evaluate(t) * _cfg.heatIntensity.Evaluate(t);
        }

        /// <summary>온도 → 날 발광. 표시 온도는 실제 온도를 부드럽게 따라간다.</summary>
        void ApplyHeatVisual(bool force)
        {
            float target = Heat;
            float shown = force || _shownHeat < 0f ? target : Mathf.MoveTowards(_shownHeat, target, 120f * Time.deltaTime);
            if (!force && Mathf.Approximately(shown, _shownHeat)) return;
            _shownHeat = shown;

            Color baseColor = Tier != null ? Tier.bladeColor : Color.gray;
            Color emission = Color.black;
            if (_cfg != null)
            {
                float t = shown / 100f;
                emission = _cfg.heatGradient.Evaluate(t) * _cfg.heatIntensity.Evaluate(t);
                // 달아오를수록 쇠 색도 붉게 물든다
                baseColor = Color.Lerp(baseColor, _cfg.heatGradient.Evaluate(t), Mathf.Clamp01(t * 1.2f) * 0.6f);
            }
            RuntimeMaterials.Apply(_blade, Block, baseColor, emission);
            RuntimeMaterials.Apply(_tip, Block, baseColor, emission);
        }

        /// <summary>
        /// 히트 플래시: 검 전체(날·가드·손잡이)가 순간 하얗게 번쩍였다가 원래 색으로 돌아온다.
        /// </summary>
        public void PlayHitFlash(Color flashColor, float intensity, float duration)
        {
            _flash?.Kill();
            SwordTier tier = Tier ?? new SwordTier();
            Renderer[] parts = { _blade, _tip, _guard, _grip, _pommel };
            Color[] bases = { tier.bladeColor, tier.bladeColor, tier.guardColor, tier.gripColor, tier.guardColor };
            float k = 1f;
            _flash = DOTween.To(() => k, v =>
                {
                    k = v;
                    Color heat = CurrentHeatEmission();
                    for (int i = 0; i < parts.Length; i++)
                    {
                        bool blade = i < 2;
                        Color e = Color.Lerp(blade ? heat : Color.black, flashColor * intensity, k);
                        RuntimeMaterials.Apply(parts[i], Block, Color.Lerp(bases[i], Color.white, k), e);
                    }
                }, 0f, duration)
                .SetEase(Ease.InQuad)
                .SetLink(gameObject)
                .OnComplete(() => _shownHeat = -1f);
        }

        void FlashEmission(Color flash, float duration)
        {
            float k = 1f;
            _flash?.Kill();
            _flash = DOTween.To(() => k, v =>
                {
                    k = v;
                    Color baseColor = Tier != null ? Tier.bladeColor : Color.gray;
                    Color e = Color.Lerp(CurrentHeatEmission(), flash, k);
                    RuntimeMaterials.Apply(_blade, Block, baseColor, e);
                    RuntimeMaterials.Apply(_tip, Block, baseColor, e);
                }, 0f, duration)
                .SetLink(gameObject)
                .OnComplete(() => _shownHeat = -1f);
        }
    }
}
