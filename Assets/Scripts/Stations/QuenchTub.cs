using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>담금질통. 손에 든 미완성 검을 완성품으로 만든다. 온도 50 이상이면 품질 +5%.</summary>
    public sealed class QuenchTub : InteractableBase
    {
        [Tooltip("물 표면 (출렁임 연출, 선택)")]
        [SerializeField] Transform water;

        void Reset() => view = ViewId.Forge;

        public override bool CanInteract(PlayerInteraction p) => p.Held != null && !p.Held.IsFinished && p.Held.Level > 0;

        public override string GetPrompt(PlayerInteraction p)
        {
            if (p.Held == null) return "담금질통 — 완성할 검을 들고 오세요";
            if (p.Held.IsFinished) return "이미 완성된 검입니다";
            if (p.Held.Level <= 0) return "+0 검은 완성할 수 없습니다";
            BalanceConfig cfg = Balance;
            bool bonus = cfg != null && p.Held.Heat >= cfg.quenchMinHeatForBonus;
            long value = Game != null ? Game.ValueOf(p.Held) : p.Held.BaseValue;
            return $"담금질로 완성 — {p.Held.DisplayName}, 가치 {value:N0}{(bonus ? " (뜨거워서 품질 +5%)" : "")}";
        }

        public override void Interact(PlayerInteraction p, InteractionKind kind)
        {
            if (kind == InteractionKind.Secondary || !CanInteract(p)) return;

            SwordObject s = p.Held;
            BalanceConfig cfg = Balance;
            float bonus = cfg != null && s.Heat >= cfg.quenchMinHeatForBonus ? cfg.quenchQualityBonus : 0f;
            if (cfg != null) bonus += Game.Relics.QuenchQualityAdd(cfg.ZoneOf(s.Heat));
            Vector3 steamAt = water != null ? water.position : transform.position + Vector3.up * 0.6f;
            bool wasHot = s.Heat > 30f;

            s.Finish(bonus);
            Game.NotifySwordFinished(s);
            Game.Toast($"완성! {s.DisplayName} — 가치 {Game.ValueOf(s):N0}");

            if (water != null) water.DOPunchScale(new Vector3(0.08f, 0f, 0.08f), 0.5f, 6, 0.5f).SetLink(gameObject);
            if (wasHot) SparkBurst.Emit(steamAt, new Color(0.9f, 0.9f, 0.95f), 14, 0.6f, 0.03f);
        }
    }
}
