using UnityEngine;

namespace Smithy
{
    /// <summary>판정 확률 계산. 씬과 무관한 순수 계산이라 어디서든 호출할 수 있다.</summary>
    public static class ForgeRules
    {
        /// <summary>
        /// 기획서의 보정 순서: 기본 확률 → 온도 구간 → 유물 덧셈(조건은 RelicManager가 이미 걸러 줌) → 유물 곱셈 → 광열(파괴 0) → 0 미만 자르기 → 유지로 나머지 맞추기 → 정규화.
        /// </summary>
        public static OutcomeChances Resolve(BalanceConfig cfg, int level, float heat, in ChanceMods mods, bool inFrenzy)
        {
            OutcomeChances c = cfg.BaseChances(level);
            float brk = c.Break, dmg = c.Damage, suc = c.Success, grt = c.Great;

            switch (cfg.ZoneOf(heat))
            {
                case HeatZone.Hot:
                    grt += cfg.hotGreatBonus;
                    if (level >= cfg.breakStartLevel) brk += cfg.hotBreakBonus;
                    break;
                case HeatZone.Cool:
                case HeatZone.Cold:
                    suc -= cfg.coolSuccessPenalty;
                    dmg += cfg.coolDamageBonus;
                    break;
            }

            dmg += mods.damageAdd;
            suc += mods.successAdd;
            grt += mods.greatAdd;

            brk *= mods.breakMul;
            if (inFrenzy) brk = 0f;

            brk = Mathf.Max(0f, brk);
            dmg = Mathf.Max(0f, dmg);
            suc = Mathf.Max(0f, suc);
            grt = Mathf.Max(0f, grt);

            float hold = 100f - brk - dmg - suc - grt;
            if (hold < 0f)
            {
                suc = Mathf.Max(0f, suc + hold);
                hold = 0f;
            }

            float total = brk + dmg + hold + suc + grt;
            float k = total > 0f ? 100f / total : 0f;
            return new OutcomeChances
            {
                Break = brk * k,
                Damage = dmg * k,
                Hold = hold * k,
                Success = suc * k,
                Great = grt * k
            };
        }

        public static string NameOf(Outcome o)
        {
            switch (o)
            {
                case Outcome.Break: return "파괴";
                case Outcome.Damage: return "손상";
                case Outcome.Hold: return "유지";
                case Outcome.Success: return "성공";
                default: return "대성공";
            }
        }

        public static Color ColorOf(Outcome o)
        {
            switch (o)
            {
                case Outcome.Break: return new Color(0.85f, 0.15f, 0.15f);
                case Outcome.Damage: return new Color(0.95f, 0.45f, 0.35f);
                case Outcome.Hold: return new Color(0.75f, 0.75f, 0.78f);
                case Outcome.Success: return new Color(0.45f, 0.75f, 1f);
                default: return new Color(1f, 0.8f, 0.2f);
            }
        }

        public static string ZoneName(HeatZone z)
        {
            switch (z)
            {
                case HeatZone.Hot: return "고온";
                case HeatZone.Warm: return "적정";
                case HeatZone.Cool: return "미온";
                default: return "냉각";
            }
        }
    }
}
