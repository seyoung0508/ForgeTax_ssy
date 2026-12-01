using System;
using System.Collections.Generic;
using UnityEngine;

namespace Smithy
{
    public enum RelicRarity { Common, Rare, Legendary }

    /// <summary>유물 효과 종류. 하나의 유물에 여러 효과를 섞어 넣을 수 있다.</summary>
    public enum RelicEffectType
    {
        [Tooltip("대성공 확률 +value %p")] GreatChanceAdd,
        [Tooltip("성공 확률 +value %p (유지에서 차감)")] SuccessChanceAdd,
        [Tooltip("손상 확률 +value %p (음수면 감소)")] DamageChanceAdd,
        [Tooltip("파괴 확률 ×value")] BreakChanceMultiply,
        [Tooltip("파괴가 나오면 chance 확률로 유지로 바뀜")] BreakGuard,
        [Tooltip("손상이 나오면 chance 확률로 유지로 바뀜")] DamageGuard,
        [Tooltip("광열 지속 +value 초")] FrenzyDurationAdd,
        [Tooltip("광열 필요 게이지 −value")] FrenzyRequiredReduce,
        [Tooltip("대성공 때 광열 게이지 +value 추가")] FrenzyGaugeOnGreat,
        [Tooltip("levels의 단계에 처음 도달할 때마다 그 검의 가치 ×value")] MilestoneValueMultiply,
        [Tooltip("대성공이 minStreak번 이상 연속이면 강화 단계 +value 추가")] GreatChainExtraLevel,
        [Tooltip("모든 검 가치 ×value")] ValueMultiply,
        [Tooltip("정산 때 상납대 가치 ×value")] TributeMultiply,
        [Tooltip("매일 석탄 +value")] CoalPerDay,
        [Tooltip("담금질 때 품질 +value (0.1 = +10%)")] QuenchQualityAdd
    }

    [Serializable]
    public sealed class RelicEffect
    {
        public RelicEffectType type;
        [Tooltip("효과 크기. 종류마다 뜻이 다르다 (마우스를 종류 위에 올리면 설명)")]
        public float value = 1f;
        [Tooltip("BreakGuard / DamageGuard의 발동 확률 (0~1)")]
        [Range(0f, 1f)] public float chance = 1f;
        [Tooltip("MilestoneValueMultiply가 발동하는 강화 단계들")]
        public int[] levels = new int[0];
        [Tooltip("GreatChainExtraLevel에 필요한 대성공 연속 횟수")]
        [Min(1)] public int minStreak = 2;
        [Tooltip("광열 중에만 적용")]
        public bool frenzyOnly;
        [Tooltip("고온 구간(85 이상)에서만 적용")]
        public bool hotZoneOnly;

        public bool AppliesTo(HeatZone zone, bool inFrenzy)
        {
            if (frenzyOnly && !inFrenzy) return false;
            if (hotZoneOnly && zone != HeatZone.Hot) return false;
            return true;
        }

        public static RelicEffect Of(RelicEffectType type, float value, float chance = 1f)
        {
            return new RelicEffect { type = type, value = value, chance = chance };
        }
    }

    /// <summary>
    /// 유물 에셋. Project 창에서 우클릭 → Create → Smithy → Relic Data로 만든다.
    /// RelicManager의 Relic Pool 목록에 넣으면 자판기에 나온다.
    /// </summary>
    [CreateAssetMenu(menuName = "Smithy/Relic Data", fileName = "NewRelic", order = 0)]
    public sealed class RelicData : ScriptableObject
    {
        [Tooltip("저장·중복 판별용 고유 이름 (비우면 파일 이름)")]
        public string id;
        public string displayName = "새 유물";
        [TextArea(2, 4)] public string description = "";
        public Sprite icon;
        public RelicRarity rarity = RelicRarity.Common;
        [Tooltip("자판기 진열 가격. 이 값 이상의 가치를 가진 완성된 검으로 산다")]
        [Min(0)] public long price = 200;
        public List<RelicEffect> effects = new List<RelicEffect>();

        public string Id => string.IsNullOrEmpty(id) ? name : id;

        public Color RarityColor
        {
            get
            {
                switch (rarity)
                {
                    case RelicRarity.Legendary: return new Color(1f, 0.72f, 0.2f);
                    case RelicRarity.Rare: return new Color(0.35f, 0.6f, 1f);
                    default: return new Color(0.72f, 0.72f, 0.72f);
                }
            }
        }

        public string RarityName
        {
            get
            {
                switch (rarity)
                {
                    case RelicRarity.Legendary: return "전설";
                    case RelicRarity.Rare: return "희귀";
                    default: return "일반";
                }
            }
        }

        void OnValidate()
        {
            if (string.IsNullOrEmpty(id)) id = name;
        }

        // ───────── 샘플 ─────────

        /// <summary>
        /// 에셋이 없을 때 쓰는 샘플 유물. 메뉴 Smithy → 샘플 유물 에셋 만들기로 같은 내용을 에셋으로 저장할 수 있다.
        /// </summary>
        public static List<RelicData> CreateSamples()
        {
            var list = new List<RelicData>();

            RelicData Make(string id, string name, string desc, RelicRarity rarity, long price, params RelicEffect[] effects)
            {
                RelicData r = CreateInstance<RelicData>();
                r.name = id;
                r.id = id;
                r.displayName = name;
                r.description = desc;
                r.rarity = rarity;
                r.price = price;
                r.effects = new List<RelicEffect>(effects);
                list.Add(r);
                return r;
            }

            Make("artisan_eye", "장인의 눈", "대성공 확률 +10%p", RelicRarity.Rare, 400,
                RelicEffect.Of(RelicEffectType.GreatChanceAdd, 10f));

            Make("guard_rune", "수호 룬", "파괴가 나오면 50% 확률로 막고 유지", RelicRarity.Rare, 600,
                RelicEffect.Of(RelicEffectType.BreakGuard, 0f, 0.5f));

            Make("fire_heart", "불꽃 심장", "광열 지속 +2초", RelicRarity.Rare, 500,
                RelicEffect.Of(RelicEffectType.FrenzyDurationAdd, 2f));

            RelicData milestone = Make("milestone_mark", "이정표 각인", "검이 +5, +10, +20, +30에 처음 닿을 때마다 그 검의 가치 ×2",
                RelicRarity.Legendary, 1500, RelicEffect.Of(RelicEffectType.MilestoneValueMultiply, 2f));
            milestone.effects[0].levels = new[] { 5, 10, 20, 30 };

            Make("war_drum", "연타의 북", "대성공 때 광열 게이지 +3, 광열 필요량 −2", RelicRarity.Common, 200,
                RelicEffect.Of(RelicEffectType.FrenzyGaugeOnGreat, 3f),
                RelicEffect.Of(RelicEffectType.FrenzyRequiredReduce, 2f));

            RelicData blood = Make("boiling_blood", "끓는 피", "광열 중에는 손상이 모두 유지로 바뀜", RelicRarity.Rare, 700,
                RelicEffect.Of(RelicEffectType.DamageGuard, 0f, 1f));
            blood.effects[0].frenzyOnly = true;

            RelicData chain = Make("chain_hammer", "연쇄 망치", "대성공이 2번 이상 연속되면 강화 +1 추가", RelicRarity.Legendary, 1200,
                RelicEffect.Of(RelicEffectType.GreatChainExtraLevel, 1f));
            chain.effects[0].minStreak = 2;

            RelicData bellows = Make("great_bellows", "대형 풀무", "고온(85 이상)에서 대성공 +6%p", RelicRarity.Common, 150,
                RelicEffect.Of(RelicEffectType.GreatChanceAdd, 6f));
            bellows.effects[0].hotZoneOnly = true;

            Make("meteor_anvil", "운석 모루", "파괴 확률 ×0.5", RelicRarity.Legendary, 2500,
                RelicEffect.Of(RelicEffectType.BreakChanceMultiply, 0.5f));

            Make("forged_ledger", "장부 위조", "정산 때 상납대 가치 +25%", RelicRarity.Rare, 800,
                RelicEffect.Of(RelicEffectType.TributeMultiply, 1.25f));

            Make("good_coal", "질 좋은 석탄", "매일 석탄 +2", RelicRarity.Common, 150,
                RelicEffect.Of(RelicEffectType.CoalPerDay, 2f));

            Make("cold_spring", "얼음 샘물", "담금질 때 품질 +10%", RelicRarity.Common, 250,
                RelicEffect.Of(RelicEffectType.QuenchQualityAdd, 0.10f));

            return list;
        }
    }
}
