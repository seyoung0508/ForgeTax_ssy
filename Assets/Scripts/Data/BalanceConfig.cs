using System;
using UnityEngine;

namespace Smithy
{
    [Serializable]
    public sealed class SwordTier
    {
        public string name = "검";
        public int minLevel;
        [Header("모양 (m)")]
        public float bladeLength = 0.6f;
        public float bladeWidth = 0.05f;
        public float guardWidth = 0.16f;
        [Header("색")]
        public Color bladeColor = new Color(0.7f, 0.7f, 0.72f);
        public Color guardColor = new Color(0.3f, 0.3f, 0.32f);
        public Color gripColor = new Color(0.35f, 0.22f, 0.12f);

        [Header("외부 3D 모델 (선택)")]
        [Tooltip("이 등급에서 쓸 검 모델 프리팹. 비우면 위 수치로 기본 도형 검을 만든다")]
        public GameObject modelPrefab;
        [Tooltip("모델 위치 보정. 검 원점 = 손잡이와 날이 만나는 곳, 날은 +X 방향")]
        public Vector3 modelOffset;
        [Tooltip("모델 회전 보정 (도). 날이 +X를 향하도록 맞춘다")]
        public Vector3 modelEuler;
        [Min(0.0001f)] public float modelScale = 1f;

        public SwordTier() { }

        public SwordTier(string name, int minLevel, float length, float width, float guard, Color blade, Color guardColor, Color grip)
        {
            this.name = name;
            this.minLevel = minLevel;
            bladeLength = length;
            bladeWidth = width;
            guardWidth = guard;
            bladeColor = blade;
            this.guardColor = guardColor;
            gripColor = grip;
        }
    }

    /// <summary>
    /// 게임의 모든 수치. 기획서(족쇄의 모루 — 게임 기획서)의 값이 기본값이다.
    /// 에셋이 없으면 GameLoopManager가 기본값으로 하나 만들어 쓴다.
    /// </summary>
    [CreateAssetMenu(menuName = "Smithy/Balance Config", fileName = "BalanceConfig")]
    public sealed class BalanceConfig : ScriptableObject
    {
        [Header("확률 (단위 %)")]
        public int breakStartLevel = 5;
        public float breakBase = 1f;
        public float breakPerLevel = 0.10f;
        public float breakMax = 18f;
        public float damageBase = 6f;
        public float damagePerLevel = 0.08f;
        public float damageMax = 22f;
        public float greatBase = 8f;
        public float greatPerLevel = 0.02f;
        public float greatMin = 3f;
        public float successBase = 46f;
        public float successPerLevel = 0.12f;
        public float successMin = 18f;
        public int maxLevel = 299;

        [Header("온도")]
        public float hotZoneMin = 85f;
        public float warmZoneMin = 50f;
        public float coolZoneMin = 25f;
        public float hotGreatBonus = 2f;
        public float hotBreakBonus = 1f;
        public float coolSuccessPenalty = 10f;
        public float coolDamageBonus = 4f;
        [Tooltip("풀무를 누르고 있을 때 초당 온도 상승")]
        public float bellowsHeatPerSecond = 50f;
        [Tooltip("화덕 안에 넣어만 두었을 때 초당 온도 상승")]
        public float furnaceIdleHeatPerSecond = 8f;
        public float heatLossPerStrike = 15f;
        [Tooltip("화덕 밖에서 자연히 식는 속도 (초당)")]
        public float ambientCoolingPerSecond = 1.5f;
        public float quenchMinHeatForBonus = 50f;
        public float quenchQualityBonus = 0.05f;

        [Header("품질 변화")]
        public float qualityGreat = 0.10f;
        public float qualitySuccess = 0.02f;
        public float qualityHold = 0f;
        public float qualityDamage = -0.05f;
        public float minQuality = -0.5f;

        [Header("광열")]
        [Tooltip("k번째 광열에 필요한 게이지 = 이 값 × k")]
        public float frenzyGaugeStep = 10f;
        public float gaugeGreat = 2f;
        public float gaugeSuccessOrHold = 1f;
        public float gaugeDamage = -3f;
        public float frenzyDuration = 5f;
        public float frenzyEndHeat = 50f;
        public float strikeCooldown = 0.55f;
        public float frenzyStrikeCooldown = 0.2f;

        [Header("가치: round(valueBase × L × valueGrowth^L × (1+Q))")]
        public float valueBase = 8f;
        public float valueGrowth = 1.03f;

        [Header("진행")]
        public int days = 15;
        public int coalPerDay = 10;
        public float quotaBase = 250f;
        public float quotaGrowth = 1.32f;
        public int surplusCoalMax = 5;

        [Header("검 등급")]
        public SwordTier[] tiers = DefaultTiers();

        [Header("달아오름 연출")]
        public Gradient heatGradient = DefaultHeatGradient();
        [Tooltip("x = 온도/100, y = HDR 발광 강도")]
        public AnimationCurve heatIntensity = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.25f, 0f), new Keyframe(0.5f, 1.2f), new Keyframe(1f, 4f));

        // ───────── 공식 ─────────

        public OutcomeChances BaseChances(int level)
        {
            float brk = level < breakStartLevel ? 0f : Mathf.Min(breakBase + breakPerLevel * (level - breakStartLevel), breakMax);
            float dmg = Mathf.Min(damageBase + damagePerLevel * level, damageMax);
            float grt = Mathf.Max(greatBase - greatPerLevel * level, greatMin);
            float suc = Mathf.Max(successBase - successPerLevel * level, successMin);
            return new OutcomeChances
            {
                Break = brk,
                Damage = dmg,
                Great = grt,
                Success = suc,
                Hold = 100f - brk - dmg - grt - suc
            };
        }

        public HeatZone ZoneOf(float heat)
        {
            if (heat >= hotZoneMin) return HeatZone.Hot;
            if (heat >= warmZoneMin) return HeatZone.Warm;
            if (heat >= coolZoneMin) return HeatZone.Cool;
            return HeatZone.Cold;
        }

        public long SwordValue(int level, float quality)
        {
            if (level <= 0) return 0;
            double v = valueBase * level * Math.Pow(valueGrowth, level) * (1f + quality);
            return (long)Math.Round(Math.Max(0d, v));
        }

        public long Quota(int day) => (long)Math.Round(quotaBase * Math.Pow(quotaGrowth, day - 1));

        public float FrenzyRequired(int frenzyIndex, float reduce)
        {
            return Mathf.Max(5f, frenzyGaugeStep * frenzyIndex - reduce);
        }

        public int TierIndexFor(int level)
        {
            int index = 0;
            if (tiers == null) return 0;
            for (int i = 0; i < tiers.Length; i++)
                if (level >= tiers[i].minLevel) index = i;
            return index;
        }

        public SwordTier TierFor(int level)
        {
            if (tiers == null || tiers.Length == 0) tiers = DefaultTiers();
            return tiers[TierIndexFor(level)];
        }

        public float QualityDeltaFor(Outcome o)
        {
            switch (o)
            {
                case Outcome.Great: return qualityGreat;
                case Outcome.Success: return qualitySuccess;
                case Outcome.Hold: return qualityHold;
                case Outcome.Damage: return qualityDamage;
                default: return 0f;
            }
        }

        // ───────── 기본값 ─────────

        public static BalanceConfig CreateDefault()
        {
            var cfg = CreateInstance<BalanceConfig>();
            cfg.name = "BalanceConfig (기본값)";
            return cfg;
        }

        static SwordTier[] DefaultTiers()
        {
            Color iron = new Color(0.30f, 0.30f, 0.32f);
            Color gold = new Color(0.85f, 0.68f, 0.25f);
            Color wood = new Color(0.35f, 0.22f, 0.12f);
            return new[]
            {
                new SwordTier("녹슨 철검", 0, 0.50f, 0.045f, 0.14f, new Color(0.45f, 0.36f, 0.30f), iron, wood),
                new SwordTier("무쇠 장검", 10, 0.56f, 0.048f, 0.15f, new Color(0.55f, 0.55f, 0.58f), iron, wood),
                new SwordTier("강철 기사검", 25, 0.62f, 0.050f, 0.18f, new Color(0.80f, 0.82f, 0.86f), gold, new Color(0.45f, 0.12f, 0.12f)),
                new SwordTier("서리날 검", 45, 0.66f, 0.060f, 0.19f, new Color(0.60f, 0.82f, 0.95f), new Color(0.75f, 0.85f, 0.95f), new Color(0.20f, 0.28f, 0.45f)),
                new SwordTier("화염 대검", 70, 0.72f, 0.075f, 0.22f, new Color(0.95f, 0.45f, 0.20f), new Color(0.25f, 0.15f, 0.12f), new Color(0.20f, 0.10f, 0.08f)),
                new SwordTier("그림자 검", 100, 0.76f, 0.070f, 0.22f, new Color(0.45f, 0.30f, 0.70f), new Color(0.15f, 0.10f, 0.22f), new Color(0.10f, 0.08f, 0.14f)),
                new SwordTier("룬각 드워프검", 150, 0.80f, 0.075f, 0.24f, new Color(0.55f, 0.75f, 0.70f), gold, new Color(0.25f, 0.18f, 0.10f)),
                new SwordTier("해방의 검", 220, 0.86f, 0.080f, 0.26f, new Color(1.00f, 0.82f, 0.35f), new Color(0.95f, 0.95f, 1.00f), new Color(0.25f, 0.30f, 0.65f)),
                new SwordTier("족쇄끊이", 299, 0.92f, 0.085f, 0.28f, new Color(0.95f, 0.95f, 1.00f), new Color(1.00f, 0.70f, 0.90f), new Color(0.25f, 0.20f, 0.45f)),
            };
        }

        static Gradient DefaultHeatGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.black, 0f),
                    new GradientColorKey(new Color(0.55f, 0.05f, 0.02f), 0.25f),
                    new GradientColorKey(new Color(1.0f, 0.35f, 0.05f), 0.5f),
                    new GradientColorKey(new Color(1.0f, 0.80f, 0.20f), 0.85f),
                    new GradientColorKey(new Color(1.0f, 0.95f, 0.75f), 1f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }
    }
}
