using UnityEngine;

namespace Smithy
{
    /// <summary>자판기 투입구. 완성된 검을 넣으면 무작위 유물을 뽑는다. 콜라이더가 있는 자식 오브젝트에 붙인다.</summary>
    public sealed class VendingCoinSlot : InteractableBase
    {
        [SerializeField] RelicVendingMachine machine;

        void Reset() => view = ViewId.Shop;

        void Awake()
        {
            if (machine == null) machine = GetComponentInParent<RelicVendingMachine>();
        }

        public override bool CanInteract(PlayerInteraction p) =>
            machine != null && !machine.Busy && p.Held != null && p.Held.IsFinished;

        public override string GetPrompt(PlayerInteraction p)
        {
            if (machine == null) return "투입구 (자판기 연결 안 됨)";
            string min = $"최소 가치 {machine.GachaMinValue:N0}";
            if (p.Held == null) return $"투입구 — 완성된 검을 넣으면 유물 뽑기 ({min})";
            if (!p.Held.IsFinished) return "담금질로 완성한 검만 넣을 수 있습니다";
            long v = Game.ValueOf(p.Held);
            if (v < machine.GachaMinValue) return $"가치 {v:N0} — {min}";
            return $"검({v:N0})을 넣고 뽑기\n{Game.Relics.GachaOddsText(v)}";
        }

        public override void Interact(PlayerInteraction p, InteractionKind kind)
        {
            if (kind == InteractionKind.Secondary || !CanInteract(p)) return;
            machine.TryGacha(p);
        }
    }
}
