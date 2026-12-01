using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 검 한 자루. 상태(강화 단계, 품질, 온도, 광열 게이지)와 외형(모델, 달아오름, 튕김, 파괴 파편)을 함께 가진다.
    ///
    /// 외형은 두 가지 방식:
    ///  - 기본 도형: 등급(SwordTier)에 모델 프리팹이 없으면 Cube·Cylinder·Sphere로 조립한다.
    ///  - 외부 모델: SwordTier.modelPrefab에 넣은 프리팹을 자식으로 붙인다. 프리팹 안의 콜라이더는 지우고,
    ///    모든 MeshRenderer를 찾아 달아오름·번쩍임을 입힌다 (텍스처와 원래 색은 보존).
    ///    달아오르는 부분은 SwordGlowPart가 붙은 메쉬 → 이름에 "blade"가 든 메쉬 → 전체 순서로 정한다.
    ///
    /// 검은 손잡이(가드) 위치가 원점이고 +X 방향으로 날이 뻗는다. 모델도 이 방향에 맞춘다 (SwordTier의 오프셋·회전으로 보정 가능).
    /// </summary>
    public sealed class SwordObject : MonoBehaviour
    {
        static int _nextId;
        // Unity는 컴포넌트 생성 중(정적·필드 초기화)에 네이티브 객체를 만들 수 없으므로 처음 쓸 때 만든다.
        static MaterialPropertyBlock _block;
        static MaterialPropertyBlock Block => _block ??= new MaterialPropertyBlock();

        BalanceConfig _cfg;
        Transform _model;              // 튕김 연출이 걸리는 부모
        Transform _primitiveRoot;      // 기본 도형 모음
        Renderer _blade, _tip, _guard, _grip, _pommel;
        GameObject _modelInstance;     // 외부 모델 (있을 때)
        BoxCollider _collider;

        readonly List<Renderer> _allParts = new List<Renderer>();
        readonly List<Renderer> _glowParts = new List<Renderer>();
        readonly Dictionary<Renderer, Color> _baseColors = new Dictionary<Renderer, Color>();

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
        public bool UsesModel => _modelInstance != null;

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
            _primitiveRoot = new GameObject("Primitive").transform;
            _primitiveRoot.SetParent(_model, false);
            _blade = RuntimeMaterials.Primitive(PrimitiveType.Cube, "Blade", _primitiveRoot).GetComponent<Renderer>();
            _tip = RuntimeMaterials.Primitive(PrimitiveType.Cube, "Tip", _primitiveRoot).GetComponent<Renderer>();
            _guard = RuntimeMaterials.Primitive(PrimitiveType.Cube, "Guard", _primitiveRoot).GetComponent<Renderer>();
            _grip = RuntimeMaterials.Primitive(PrimitiveType.Cylinder, "Grip", _primitiveRoot).GetComponent<Renderer>();
            _pommel = RuntimeMaterials.Primitive(PrimitiveType.Sphere, "Pommel", _primitiveRoot).GetComponent<Renderer>();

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
            // 매 프레임 이벤트를 쏘지 않도록 구간이 바뀌거나 5의 배수를 지날 때만 알린다.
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
            _model.localRotation = Quaternion.identity;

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

        /// <summary>
        /// 히트 플래시: 검 전체가 순간 하얗게 번쩍였다가 원래 색으로 돌아온다.
        /// </summary>
        public void PlayHitFlash(Color flashColor, float intensity, float duration)
        {
            _flash?.Kill();
            float k = 1f;
            _flash = DOTween.To(() => k, v =>
                {
                    k = v;
                    Color heat = CurrentHeatEmission();
                    foreach (Renderer r in _allParts)
                    {
                        if (r == null) continue;
                        Color rest = _glowParts.Contains(r) ? heat : Color.black;
                        RendererGroup.SetColors(r, Color.Lerp(BaseOf(r), Color.white, k), Color.Lerp(rest, flashColor * intensity, k));
                    }
                }, 0f, duration)
                .SetEase(Ease.InQuad)
                .SetLink(gameObject)
                .OnComplete(RestoreColors);
        }

        /// <summary>파괴: 파편으로 흩어지고 검 오브젝트는 사라진다.</summary>
        public void Shatter(Vector3 impactPoint, bool whiteFlash = false)
        {
            transform.DOKill();
            _model.DOKill();

            Renderer glow = _glowParts.Count > 0 ? _glowParts[0] : null;
            Color baseColor = glow != null ? BaseOf(glow) : Color.gray;
            Color emission = CurrentHeatEmission();

            // 파편이 흩어질 범위 = 검 콜라이더 길이
            float minX = _collider.center.x - _collider.size.x * 0.5f;
            float maxX = _collider.center.x + _collider.size.x * 0.5f;

            const int shardCount = 11;
            for (int i = 0; i < shardCount; i++)
            {
                GameObject shard = RuntimeMaterials.Primitive(PrimitiveType.Cube, "Shard", null, keepCollider: true);
                Transform t = shard.transform;
                float along = Mathf.Lerp(minX, maxX, i / (float)(shardCount - 1));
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

        // ───────── 외형 구성 ─────────

        /// <summary>등급에 맞춰 외형을 바꾼다 (모델 프리팹 또는 기본 도형). 등급이 오를 때는 살짝 커졌다 돌아온다.</summary>
        void ApplyTierVisual(bool force)
        {
            int tierIndex = TierIndex;
            if (!force && tierIndex == _shownTier) return;
            bool upgraded = !force && tierIndex > _shownTier;
            _shownTier = tierIndex;

            SwordTier tier = Tier ?? new SwordTier();
            _flash?.Kill();
            _allParts.Clear();
            _glowParts.Clear();
            _baseColors.Clear();

            if (_modelInstance != null)
            {
                Destroy(_modelInstance);
                _modelInstance = null;
            }

            if (tier.modelPrefab != null) BuildModel(tier);
            else BuildPrimitive(tier);

            FitCollider(tier);
            _shownHeat = -1f; // 날 색을 다시 칠하도록

            if (upgraded)
            {
                _model.DOKill(true);
                _model.localScale = Vector3.one;
                _model.DOPunchScale(Vector3.one * 0.35f, 0.5f, 6, 0.4f).SetLink(gameObject);
                FlashEmission(tier.bladeColor * 4f, 0.5f);
            }
        }

        void BuildPrimitive(SwordTier tier)
        {
            _primitiveRoot.gameObject.SetActive(true);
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

            AddPart(_blade, tier.bladeColor, glow: true);
            AddPart(_tip, tier.bladeColor, glow: true);
            AddPart(_guard, tier.guardColor, glow: false);
            AddPart(_grip, tier.gripColor, glow: false);
            AddPart(_pommel, tier.guardColor, glow: false);

            RuntimeMaterials.Apply(_guard, Block, tier.guardColor, Color.black);
            RuntimeMaterials.Apply(_grip, Block, tier.gripColor, Color.black);
            RuntimeMaterials.Apply(_pommel, Block, tier.guardColor, Color.black);
        }

        void BuildModel(SwordTier tier)
        {
            _primitiveRoot.gameObject.SetActive(false);
            _modelInstance = Instantiate(tier.modelPrefab, _model);
            _modelInstance.name = $"Model ({tier.name})";
            Transform mt = _modelInstance.transform;
            mt.localPosition = tier.modelOffset;
            mt.localRotation = Quaternion.Euler(tier.modelEuler);
            mt.localScale = tier.modelPrefab.transform.localScale * Mathf.Max(0.0001f, tier.modelScale);

            // 모델 안 콜라이더는 지운다: 클릭은 검 루트의 BoxCollider 하나로 받는다.
            foreach (Collider c in _modelInstance.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (Rigidbody rb in _modelInstance.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
            _modelInstance.layer = gameObject.layer;
            foreach (Transform t in _modelInstance.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;

            RendererGroup group = RendererGroup.Collect(_modelInstance.transform, enableEmission: true, skipNestedSwords: false);
            var marked = new List<Renderer>();
            var named = new List<Renderer>();
            foreach (Renderer r in group.Renderers)
            {
                if (r.GetComponentInParent<SwordGlowPart>() != null) marked.Add(r);
                else if (r.name.ToLowerInvariant().Contains("blade")) named.Add(r);
            }
            List<Renderer> glow = marked.Count > 0 ? marked : named.Count > 0 ? named : null;

            foreach (Renderer r in group.Renderers)
            {
                bool isGlow = glow == null || glow.Contains(r);
                AddPart(r, group.BaseColorOf(r), isGlow);
            }
        }

        void AddPart(Renderer r, Color baseColor, bool glow)
        {
            if (r == null) return;
            _allParts.Add(r);
            _baseColors[r] = baseColor;
            if (glow) _glowParts.Add(r);
        }

        Color BaseOf(Renderer r) => r != null && _baseColors.TryGetValue(r, out Color c) ? c : Color.white;

        void FitCollider(SwordTier tier)
        {
            if (UsesModel)
            {
                var group = new RendererGroup();
                foreach (Renderer r in _allParts) group.Add(r, enableEmission: false);
                if (group.TryGetLocalBounds(transform, out Bounds b))
                {
                    _collider.center = b.center;
                    _collider.size = Vector3.Max(b.size + Vector3.one * 0.02f, new Vector3(0.1f, 0.05f, 0.08f));
                    return;
                }
            }
            float len = tier.bladeLength;
            _collider.center = new Vector3((len + 0.02f - 0.23f) * 0.5f, 0f, 0f);
            _collider.size = new Vector3(len + 0.3f, 0.06f, Mathf.Max(tier.guardWidth, 0.08f));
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

            Color emission = Color.black;
            Color heatTint = Color.black;
            float t = shown / 100f;
            if (_cfg != null)
            {
                emission = _cfg.heatGradient.Evaluate(t) * _cfg.heatIntensity.Evaluate(t);
                heatTint = _cfg.heatGradient.Evaluate(t);
            }

            foreach (Renderer r in _glowParts)
            {
                if (r == null) continue;
                if (UsesModel)
                {
                    // 외부 모델: 텍스처·원래 색은 두고 발광만 바꾼다
                    r.GetPropertyBlock(Block);
                    Block.SetColor(RendererGroup.EmissionColorId, emission);
                    r.SetPropertyBlock(Block);
                }
                else
                {
                    // 기본 도형: 달아오를수록 쇠 색도 붉게 물든다
                    Color b = Color.Lerp(BaseOf(r), heatTint, Mathf.Clamp01(t * 1.2f) * 0.6f);
                    RendererGroup.SetColors(r, b, emission);
                }
            }
        }

        /// <summary>날(달아오르는 부분)만 잠깐 특정 색으로 빛났다가 원래대로.</summary>
        void FlashEmission(Color flash, float duration)
        {
            float k = 1f;
            _flash?.Kill();
            _flash = DOTween.To(() => k, v =>
                {
                    k = v;
                    Color e = Color.Lerp(CurrentHeatEmission(), flash, k);
                    foreach (Renderer r in _glowParts)
                    {
                        if (r == null) continue;
                        r.GetPropertyBlock(Block);
                        Block.SetColor(RendererGroup.EmissionColorId, e);
                        r.SetPropertyBlock(Block);
                    }
                }, 0f, duration)
                .SetLink(gameObject)
                .OnComplete(RestoreColors);
        }

        /// <summary>번쩍임이 끝나면 원래 색으로 되돌린다.</summary>
        void RestoreColors()
        {
            foreach (Renderer r in _allParts)
            {
                if (r == null) continue;
                if (UsesModel)
                {
                    Block.Clear();
                    r.SetPropertyBlock(Block); // 덮어쓴 값 제거 → 머티리얼 원래 색
                }
                else
                {
                    RendererGroup.SetColors(r, BaseOf(r), Color.black);
                }
            }
            _shownHeat = -1f; // 다음 프레임에 날 발광을 다시 칠함
        }
    }
}
