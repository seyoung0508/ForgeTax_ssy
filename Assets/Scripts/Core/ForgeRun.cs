using System;
using System.Collections.Generic;

namespace Smithy.Core
{
    public struct EnhanceResult
    {
        public EnhanceOutcome Outcome;
        public int LevelBefore;
        public int LevelAfter;
        public long Cost;
        public float QualityDelta;
        /// <summary>손상이 유물 효과로 유지로 바뀌었는지.</summary>
        public bool Rescued;
    }

    public struct SaleResult
    {
        public int LevelSold;
        public long Price;
        public long Interest;
    }

    /// <summary>
    /// 한 판(최대 200회 강화)의 게임 상태와 규칙. Unity에 의존하지 않는 순수 C# 클래스.
    /// </summary>
    public sealed class ForgeRun
    {
        readonly Random _rng;
        readonly List<Relic> _owned = new List<Relic>();
        readonly Relic[] _shop = new Relic[GameBalance.ShopSlots];

        public long Gold { get; private set; }
        public int Level { get; private set; }
        /// <summary>품질(%). 판매가에 (1 + 품질/100)으로 곱해진다.</summary>
        public float Quality { get; private set; }
        public int AttemptsUsed { get; private set; }
        public int SwordsSold { get; private set; }
        public int HighestLevel { get; private set; }
        public bool IsOver { get; private set; }
        public bool IsBankrupt { get; private set; }

        public int AttemptsLeft => GameBalance.MaxAttempts - AttemptsUsed;
        public IReadOnlyList<Relic> OwnedRelics => _owned;
        public IReadOnlyList<Relic> ShopOffers => _shop;
        public long FinalScore => Gold;

        public ForgeRun(int? seed = null)
        {
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
            Gold = GameBalance.StartingGold;
            RefreshShop();
        }

        // ───────── 계산 값 ─────────

        public OutcomeChances CurrentChances
        {
            get
            {
                OutcomeChances c = GameBalance.BaseChances(Level);
                float damage = c.Damage, success = c.Success, great = c.Great;
                foreach (Relic r in _owned)
                {
                    damage += r.DamageChanceDelta;
                    success += r.SuccessChanceDelta;
                    great += r.GreatChanceDelta;
                }
                damage = Math.Max(0f, damage);
                great = Math.Max(0f, great);
                success = Math.Max(0f, success);
                float maintain = 100f - damage - success - great;
                if (maintain < 0f)
                {
                    // 유지 확률이 바닥나면 성공 확률에서 깎는다.
                    success = Math.Max(0f, success + maintain);
                    maintain = 0f;
                }
                float total = damage + maintain + success + great;
                float k = total > 0f ? 100f / total : 0f;
                return new OutcomeChances
                {
                    Damage = damage * k,
                    Maintain = maintain * k,
                    Success = success * k,
                    Great = great * k
                };
            }
        }

        public long EnhanceCost
        {
            get
            {
                float discount = 0f;
                foreach (Relic r in _owned) discount += r.CostDiscount;
                discount = Math.Min(discount, 0.9f);
                return Math.Max(1L, (long)Math.Round(GameBalance.BaseEnhanceCost(Level) * (1f - discount)));
            }
        }

        public float SellMultiplier
        {
            get
            {
                float m = 1f;
                foreach (Relic r in _owned) m += r.SellBonus + r.SellBonusPerSale * SwordsSold;
                return m;
            }
        }

        public long SwordValue
        {
            get
            {
                double v = GameBalance.BaseSwordValue(Level) * (1f + Quality / 100f) * SellMultiplier;
                return (long)Math.Round(Math.Max(0d, v));
            }
        }

        public bool CanEnhance => !IsOver && Gold >= EnhanceCost;
        public bool CanSell => !IsOver && Level > 0;
        public bool CanReroll => !IsOver && Gold >= GameBalance.RerollCost;

        public bool CanBuy(int slot)
        {
            return !IsOver && slot >= 0 && slot < _shop.Length && _shop[slot] != null && Gold >= _shop[slot].Price;
        }

        // ───────── 행동 ─────────

        public EnhanceResult Enhance()
        {
            if (!CanEnhance) throw new InvalidOperationException("강화할 수 없는 상태입니다.");

            var result = new EnhanceResult { LevelBefore = Level, Cost = EnhanceCost };
            Gold -= result.Cost;

            EnhanceOutcome outcome = Roll(CurrentChances);
            if (outcome == EnhanceOutcome.Damage)
            {
                float rescue = 0f;
                foreach (Relic r in _owned) rescue = 1f - (1f - rescue) * (1f - r.DamageRescueChance);
                if (rescue > 0f && _rng.NextDouble() < rescue)
                {
                    outcome = EnhanceOutcome.Maintain;
                    result.Rescued = true;
                }
            }
            result.Outcome = outcome;

            Level = Math.Max(0, Level + GameBalance.LevelDelta(outcome));
            HighestLevel = Math.Max(HighestLevel, Level);

            float before = Quality;
            Quality = Math.Max(GameBalance.MinQuality, Quality + QualityDelta(outcome));
            result.QualityDelta = Quality - before;
            result.LevelAfter = Level;

            AttemptsUsed++;
            if (AttemptsUsed >= GameBalance.MaxAttempts) Finish();
            else CheckBankrupt();
            return result;
        }

        public SaleResult Sell()
        {
            if (!CanSell) throw new InvalidOperationException("판매할 수 없는 상태입니다.");
            SaleResult sale = SellInternal();
            RefreshShop();
            CheckBankrupt();
            return sale;
        }

        public bool Buy(int slot)
        {
            if (!CanBuy(slot)) return false;
            Relic relic = _shop[slot];
            Gold -= relic.Price;
            _owned.Add(relic);
            _shop[slot] = null;
            CheckBankrupt();
            return true;
        }

        public bool Reroll()
        {
            if (!CanReroll) return false;
            Gold -= GameBalance.RerollCost;
            RefreshShop();
            CheckBankrupt();
            return true;
        }

        // ───────── 내부 ─────────

        SaleResult SellInternal()
        {
            var sale = new SaleResult { LevelSold = Level, Price = SwordValue };
            Gold += sale.Price;

            float interest = 0f;
            foreach (Relic r in _owned) interest += r.SaleInterest;
            sale.Interest = (long)Math.Floor(Gold * interest);
            Gold += sale.Interest;

            SwordsSold++;
            Level = 0;
            Quality = 0f;
            return sale;
        }

        float QualityDelta(EnhanceOutcome outcome)
        {
            switch (outcome)
            {
                case EnhanceOutcome.Damage:
                    foreach (Relic r in _owned)
                        if (r.PreventQualityLoss) return 0f;
                    return GameBalance.QualityOnDamage;
                case EnhanceOutcome.Maintain:
                {
                    float q = GameBalance.QualityOnMaintain;
                    foreach (Relic r in _owned) q += r.MaintainQualityBonus;
                    return q;
                }
                case EnhanceOutcome.Success:
                    return GameBalance.QualityOnSuccess;
                default:
                {
                    float q = GameBalance.QualityOnGreat;
                    foreach (Relic r in _owned) q *= r.GreatQualityMultiplier;
                    return q;
                }
            }
        }

        EnhanceOutcome Roll(OutcomeChances c)
        {
            double r = _rng.NextDouble() * 100d;
            if (r < c.Damage) return EnhanceOutcome.Damage;
            r -= c.Damage;
            if (r < c.Maintain) return EnhanceOutcome.Maintain;
            r -= c.Maintain;
            if (r < c.Success) return EnhanceOutcome.Success;
            return EnhanceOutcome.Great;
        }

        void RefreshShop()
        {
            var pool = new List<Relic>();
            foreach (Relic r in RelicDatabase.All)
                if (!_owned.Contains(r)) pool.Add(r);

            for (int i = 0; i < _shop.Length; i++)
            {
                if (pool.Count == 0) { _shop[i] = null; continue; }
                int pick = _rng.Next(pool.Count);
                _shop[i] = pool[pick];
                pool.RemoveAt(pick);
            }
        }

        /// <summary>+0 검이고 강화할 돈도 없으면 더 진행할 수 없으므로 파산으로 끝낸다.</summary>
        void CheckBankrupt()
        {
            if (!IsOver && Level <= 0 && Gold < EnhanceCost)
            {
                IsBankrupt = true;
                Finish();
            }
        }

        /// <summary>판 종료. 들고 있던 검은 자동으로 판매된다.</summary>
        void Finish()
        {
            if (IsOver) return;
            if (Level > 0) SellInternal();
            IsOver = true;
        }
    }
}
