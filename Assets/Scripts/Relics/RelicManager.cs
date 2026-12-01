using System;
using System.Collections.Generic;
using UnityEngine;

namespace Smithy
{
    /// <summary>판정 확률에 더해지는 유물 보정 (조건까지 걸러진 값).</summary>
    public struct ChanceMods
    {
        public float breakMul;
        public float damageAdd;
        public float successAdd;
        public float greatAdd;

        public static ChanceMods None => new ChanceMods { breakMul = 1f };
    }

    /// <summary>
    /// 보유 유물과 유물 효과의 실제 적용을 맡는다.
    /// - 확률 보정: ChanceModsFor()
    /// - 판정 변환(파괴·손상 방어): ConvertOutcome()
    /// - 타격 후 시너지(연쇄, 이정표, 게이지): AfterStrike()
    /// - 상시 수치(가치·상납 배수, 석탄, 광열): 속성들
    /// - 자판기 진열·뽑기: RollOffers(), RollGacha()
    /// </summary>
    public sealed class RelicManager : MonoBehaviour
    {
        [Tooltip("자판기에 나올 수 있는 유물. 비워 두면 샘플 12종을 쓴다")]
        [SerializeField] List<RelicData> relicPool = new List<RelicData>();
        [Tooltip("테스트용: 런 시작 때 바로 가지고 시작할 유물")]
        [SerializeField] List<RelicData> startingRelics = new List<RelicData>();

        [Header("뽑기 희귀도 (넣은 검의 가치 기준)")]
        [Tooltip("가치 경계값. 예: 200, 1000, 5000 → 4구간")]
        [SerializeField] long[] gachaValueSteps = { 200, 1000, 5000 };
        [Tooltip("구간별 (일반, 희귀, 전설) 가중치. 구간 수 = 경계값 수 + 1")]
        [SerializeField] Vector3[] gachaWeights =
        {
            new Vector3(80, 18, 2),
            new Vector3(60, 33, 7),
            new Vector3(40, 45, 15),
            new Vector3(20, 50, 30),
        };

        readonly List<RelicData> _owned = new List<RelicData>();

        public IReadOnlyList<RelicData> Owned => _owned;
        public IReadOnlyList<RelicData> Pool => relicPool;

        public event Action<RelicData> Acquired;
        /// <summary>유물 효과가 발동했을 때 (HUD 알림용).</summary>
        public event Action<RelicData, string> Triggered;

        void Awake()
        {
            if (relicPool == null || relicPool.Count == 0) relicPool = RelicData.CreateSamples();
        }

        // ───────── 보유 ─────────

        public void ResetRun()
        {
            _owned.Clear();
            foreach (RelicData r in startingRelics)
                if (r != null && !_owned.Contains(r)) _owned.Add(r);
        }

        public bool Owns(RelicData relic) => relic != null && _owned.Contains(relic);

        public void Add(RelicData relic)
        {
            if (relic == null || _owned.Contains(relic)) return;
            _owned.Add(relic);
            Acquired?.Invoke(relic);
            GameLoopManager.Instance?.NotifyStateChanged();
        }

        // ───────── 효과 조회 ─────────

        IEnumerable<(RelicData relic, RelicEffect effect)> All(RelicEffectType type)
        {
            foreach (RelicData r in _owned)
            {
                if (r == null || r.effects == null) continue;
                foreach (RelicEffect e in r.effects)
                    if (e != null && e.type == type) yield return (r, e);
            }
        }

        float Sum(RelicEffectType type, HeatZone zone, bool frenzy)
        {
            float s = 0f;
            foreach (var (_, e) in All(type))
                if (e.AppliesTo(zone, frenzy)) s += e.value;
            return s;
        }

        float Product(RelicEffectType type)
        {
            float p = 1f;
            foreach (var (_, e) in All(type)) p *= e.value;
            return p;
        }

        float SumUnconditional(RelicEffectType type)
        {
            float s = 0f;
            foreach (var (_, e) in All(type)) s += e.value;
            return s;
        }

        public ChanceMods ChanceModsFor(HeatZone zone, bool frenzy)
        {
            float breakMul = 1f;
            foreach (var (_, e) in All(RelicEffectType.BreakChanceMultiply))
                if (e.AppliesTo(zone, frenzy)) breakMul *= e.value;

            return new ChanceMods
            {
                breakMul = breakMul,
                damageAdd = Sum(RelicEffectType.DamageChanceAdd, zone, frenzy),
                successAdd = Sum(RelicEffectType.SuccessChanceAdd, zone, frenzy),
                greatAdd = Sum(RelicEffectType.GreatChanceAdd, zone, frenzy)
            };
        }

        public float ValueMultiplier => Product(RelicEffectType.ValueMultiply);
        public float TributeMultiplier => Product(RelicEffectType.TributeMultiply);
        public int CoalPerDay => Mathf.RoundToInt(SumUnconditional(RelicEffectType.CoalPerDay));
        public float FrenzyDurationAdd => SumUnconditional(RelicEffectType.FrenzyDurationAdd);
        public float FrenzyRequiredReduce => SumUnconditional(RelicEffectType.FrenzyRequiredReduce);
        public float QuenchQualityAdd(HeatZone zone) => Sum(RelicEffectType.QuenchQualityAdd, zone, false);

        // ───────── 판정 변환 ─────────

        /// <summary>파괴 → 유지(BreakGuard), 손상 → 유지(DamageGuard). 한 번에 하나만 적용한다.</summary>
        public Outcome ConvertOutcome(Outcome outcome, HeatZone zone, bool frenzy, System.Random rng, out bool converted)
        {
            converted = false;
            RelicEffectType guard;
            if (outcome == Outcome.Break) guard = RelicEffectType.BreakGuard;
            else if (outcome == Outcome.Damage) guard = RelicEffectType.DamageGuard;
            else return outcome;

            foreach (var (relic, e) in All(guard))
            {
                if (!e.AppliesTo(zone, frenzy)) continue;
                if (rng.NextDouble() >= e.chance) continue;
                converted = true;
                Triggered?.Invoke(relic, outcome == Outcome.Break ? "파괴를 막았다! → 유지" : "손상을 막았다! → 유지");
                return Outcome.Hold;
            }
            return outcome;
        }

        // ───────── 타격 후 시너지 ─────────

        /// <summary>
        /// 판정이 검에 적용된 직후 호출한다. 연쇄 추가 강화 → 이정표 가치 배수 → 광열 게이지 보너스 순서.
        /// 반환값은 이 단계에서 추가로 오른 강화 단계 수.
        /// </summary>
        public int AfterStrike(SwordObject sword, Outcome outcome, int levelBefore, bool frenzy)
        {
            if (sword == null) return 0;
            int extra = 0;

            // 1) 연쇄 망치: 대성공 연속이면 추가 강화
            if (outcome == Outcome.Great)
            {
                foreach (var (relic, e) in All(RelicEffectType.GreatChainExtraLevel))
                {
                    if (sword.GreatStreak < e.minStreak) continue;
                    int add = Mathf.Max(1, Mathf.RoundToInt(e.value));
                    sword.AddLevel(add);
                    extra += add;
                    Triggered?.Invoke(relic, $"대성공 {sword.GreatStreak}연속! 강화 +{add}");
                }
            }

            // 2) 이정표 각인: 이번 타격으로 넘은 단계마다 가치 배수 (검마다 단계별 1회)
            int levelAfter = sword.Level;
            if (levelAfter > levelBefore)
            {
                foreach (var (relic, e) in All(RelicEffectType.MilestoneValueMultiply))
                {
                    if (e.levels == null) continue;
                    foreach (int milestone in e.levels)
                    {
                        if (milestone <= levelBefore || milestone > levelAfter) continue;
                        if (!sword.MarkMilestone($"{relic.Id}:{milestone}")) continue;
                        sword.MultiplyValue(e.value);
                        Triggered?.Invoke(relic, $"+{milestone} 도달! 가치 ×{e.value:0.##}");
                    }
                }
            }

            // 3) 연타의 북: 대성공 때 광열 게이지 추가 (광열 중에는 게이지를 쌓지 않음)
            if (outcome == Outcome.Great && !frenzy)
            {
                float bonus = SumUnconditional(RelicEffectType.FrenzyGaugeOnGreat);
                if (bonus > 0f) sword.FrenzyGauge += bonus;
            }

            return extra;
        }

        // ───────── 자판기 ─────────

        /// <summary>아직 없는 유물 중 count개를 무작위로 고른다 (중복 없음). 부족하면 null로 채운다.</summary>
        public RelicData[] RollOffers(int count, System.Random rng)
        {
            var pool = new List<RelicData>();
            foreach (RelicData r in relicPool)
                if (r != null && !_owned.Contains(r)) pool.Add(r);

            var offers = new RelicData[count];
            for (int i = 0; i < count; i++)
            {
                if (pool.Count == 0) break;
                int pick = rng.Next(pool.Count);
                offers[i] = pool[pick];
                pool.RemoveAt(pick);
            }
            return offers;
        }

        /// <summary>넣은 검의 가치로 희귀도를 정하고, 그 희귀도에서 아직 없는 유물 하나를 뽑는다.</summary>
        public RelicData RollGacha(long insertedValue, System.Random rng, IEnumerable<RelicData> exclude = null)
        {
            var excluded = exclude != null ? new HashSet<RelicData>(exclude) : new HashSet<RelicData>();
            int band = 0;
            while (band < gachaValueSteps.Length && insertedValue >= gachaValueSteps[band]) band++;
            Vector3 w = gachaWeights.Length > 0 ? gachaWeights[Mathf.Min(band, gachaWeights.Length - 1)] : new Vector3(1, 1, 1);

            double roll = rng.NextDouble() * (w.x + w.y + w.z);
            RelicRarity rarity = roll < w.x ? RelicRarity.Common : roll < w.x + w.y ? RelicRarity.Rare : RelicRarity.Legendary;

            // 그 희귀도에 남은 게 없으면 한 단계씩 낮춰 보고, 그래도 없으면 높여 본다.
            RelicRarity[] order =
            {
                rarity,
                rarity == RelicRarity.Common ? RelicRarity.Rare : RelicRarity.Common,
                RelicRarity.Legendary,
                RelicRarity.Rare,
                RelicRarity.Common
            };
            foreach (RelicRarity r in order)
            {
                var candidates = new List<RelicData>();
                foreach (RelicData d in relicPool)
                    if (d != null && d.rarity == r && !_owned.Contains(d) && !excluded.Contains(d)) candidates.Add(d);
                if (candidates.Count > 0) return candidates[rng.Next(candidates.Count)];
            }
            return null;
        }

        /// <summary>희귀도별 뽑기 확률 (안내 문구용).</summary>
        public string GachaOddsText(long insertedValue)
        {
            int band = 0;
            while (band < gachaValueSteps.Length && insertedValue >= gachaValueSteps[band]) band++;
            Vector3 w = gachaWeights.Length > 0 ? gachaWeights[Mathf.Min(band, gachaWeights.Length - 1)] : new Vector3(1, 1, 1);
            float t = w.x + w.y + w.z;
            return $"일반 {w.x / t * 100f:0}% · 희귀 {w.y / t * 100f:0}% · 전설 {w.z / t * 100f:0}%";
        }
    }
}
