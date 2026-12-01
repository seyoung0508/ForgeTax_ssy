using System.Collections.Generic;

namespace Smithy.Core
{
    /// <summary>
    /// 유물 정의. 효과는 모두 수치 필드로 표현하고, ForgeRun이 보유 유물의 값을 합산해서 쓴다.
    /// 파괴 관련 유물은 없다 (파괴 결과 자체가 없음).
    /// </summary>
    public sealed class Relic
    {
        public string Id;
        public string Name;
        public string Description;
        public long Price;

        // 확률 보정 (%p)
        public float DamageChanceDelta;
        public float SuccessChanceDelta;
        public float GreatChanceDelta;

        /// <summary>강화 비용 할인율 (0.25 = 25% 할인).</summary>
        public float CostDiscount;
        /// <summary>판매가 보너스 (0.15 = +15%).</summary>
        public float SellBonus;
        /// <summary>검을 팔 때마다 누적되는 판매가 보너스.</summary>
        public float SellBonusPerSale;
        /// <summary>판매 직후 보유 골드에 붙는 이자 비율.</summary>
        public float SaleInterest;
        /// <summary>손상이 유지로 바뀔 확률 (0~1).</summary>
        public float DamageRescueChance;
        /// <summary>유지 시 추가 품질.</summary>
        public float MaintainQualityBonus;
        /// <summary>대성공 품질 보너스 배수 (1이면 변화 없음, 보유 시 곱해진다).</summary>
        public float GreatQualityMultiplier = 1f;
        /// <summary>손상 시 품질이 깎이지 않는다.</summary>
        public bool PreventQualityLoss;
    }

    public static class RelicDatabase
    {
        public static readonly IReadOnlyList<Relic> All = new List<Relic>
        {
            new Relic
            {
                Id = "whetstone", Name = "고운 숫돌", Price = 400,
                Description = "손상 확률 -3%p", DamageChanceDelta = -3f
            },
            new Relic
            {
                Id = "bellows", Name = "대형 풀무", Price = 600,
                Description = "대성공 확률 +2%p", GreatChanceDelta = 2f
            },
            new Relic
            {
                Id = "master_hammer", Name = "장인의 망치", Price = 500,
                Description = "성공 확률 +6%p (유지 확률에서 차감)", SuccessChanceDelta = 6f
            },
            new Relic
            {
                Id = "meteor_anvil", Name = "운석 모루", Price = 900,
                Description = "손상 확률 -2%p, 성공 확률 +3%p", DamageChanceDelta = -2f, SuccessChanceDelta = 3f
            },
            new Relic
            {
                Id = "regular", Name = "단골 손님", Price = 450,
                Description = "검 판매가 +15%", SellBonus = 0.15f
            },
            new Relic
            {
                Id = "coal", Name = "질 좋은 석탄", Price = 350,
                Description = "강화 비용 -25%", CostDiscount = 0.25f
            },
            new Relic
            {
                Id = "horseshoe", Name = "행운의 편자", Price = 700,
                Description = "손상이 나와도 30% 확률로 유지로 바뀜", DamageRescueChance = 0.3f
            },
            new Relic
            {
                Id = "gold_leaf", Name = "금박 장식", Price = 550,
                Description = "대성공 품질 보너스 2배", GreatQualityMultiplier = 2f
            },
            new Relic
            {
                Id = "apprentice", Name = "성실한 견습생", Price = 400,
                Description = "유지 시 품질 +2%", MaintainQualityBonus = 2f
            },
            new Relic
            {
                Id = "quench_oil", Name = "담금질 기름", Price = 300,
                Description = "손상 시 품질이 떨어지지 않음", PreventQualityLoss = true
            },
            new Relic
            {
                Id = "signboard", Name = "대장간 간판", Price = 650,
                Description = "검을 팔 때마다 이후 판매가 +3% 누적", SellBonusPerSale = 0.03f
            },
            new Relic
            {
                Id = "piggy_bank", Name = "돼지 저금통", Price = 500,
                Description = "검을 판 직후 보유 골드의 5%를 이자로 받음", SaleInterest = 0.05f
            },
        };
    }
}
