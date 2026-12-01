using System;

namespace Smithy.Core
{
    /// <summary>강화 결과 4종. 파괴는 존재하지 않는다.</summary>
    public enum EnhanceOutcome
    {
        Damage,   // 손상: 강화 단계 -1
        Maintain, // 유지: 강화 단계 +1
        Success,  // 성공: 강화 단계 +1
        Great     // 대성공: 강화 단계 +1
    }

    /// <summary>결과별 확률(%). 네 값의 합은 항상 100.</summary>
    public struct OutcomeChances
    {
        public float Damage;
        public float Maintain;
        public float Success;
        public float Great;

        public float Get(EnhanceOutcome outcome)
        {
            switch (outcome)
            {
                case EnhanceOutcome.Damage: return Damage;
                case EnhanceOutcome.Maintain: return Maintain;
                case EnhanceOutcome.Success: return Success;
                default: return Great;
            }
        }
    }

    /// <summary>
    /// 게임 밸런스 수치를 한 곳에 모아 둔다. 숫자를 조정할 때는 이 파일만 고치면 된다.
    /// </summary>
    public static class GameBalance
    {
        /// <summary>한 판에 할 수 있는 최대 강화 횟수 (고정).</summary>
        public const int MaxAttempts = 200;

        public const long StartingGold = 300;
        public const int ShopSlots = 3;
        public const long RerollCost = 100;

        // 결과별 강화 단계 변화
        public const int LevelDeltaOnDamage = -1;
        public const int LevelDeltaOnMaintain = 1;
        public const int LevelDeltaOnSuccess = 1;
        public const int LevelDeltaOnGreat = 1;

        // 결과별 품질(판매가 보너스 %) 변화 — 유지/성공/대성공의 차이는 여기서 난다.
        public const float QualityOnDamage = -5f;
        public const float QualityOnMaintain = 0f;
        public const float QualityOnSuccess = 3f;
        public const float QualityOnGreat = 15f;
        public const float MinQuality = -50f;

        public static int LevelDelta(EnhanceOutcome outcome)
        {
            switch (outcome)
            {
                case EnhanceOutcome.Damage: return LevelDeltaOnDamage;
                case EnhanceOutcome.Maintain: return LevelDeltaOnMaintain;
                case EnhanceOutcome.Success: return LevelDeltaOnSuccess;
                default: return LevelDeltaOnGreat;
            }
        }

        /// <summary>강화 단계별 기본 확률. 단계가 오를수록 손상 확률이 커진다.</summary>
        public static OutcomeChances BaseChances(int level)
        {
            float damage = Math.Min(5f + level * 0.5f, 45f);
            float great = 5f;
            float success = Math.Max(50f - level * 0.4f, 20f);
            return new OutcomeChances
            {
                Damage = damage,
                Great = great,
                Success = success,
                Maintain = 100f - damage - great - success
            };
        }

        /// <summary>강화 1회 비용 (유물 할인 적용 전).</summary>
        public static double BaseEnhanceCost(int level) => 10 + 4 * level;

        /// <summary>검 기본 가치 (품질/판매 보너스 적용 전). +0 검은 팔 수 없다.</summary>
        public static double BaseSwordValue(int level) => level <= 0 ? 0 : 20 * Math.Pow(level, 1.6);
    }
}
