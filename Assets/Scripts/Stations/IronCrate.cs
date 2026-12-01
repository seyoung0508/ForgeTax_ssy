using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>철괴 상자. 손이 비어 있으면 새 검(+0)을 꺼낸다. 철괴는 무제한.</summary>
    public sealed class IronCrate : InteractableBase
    {
        [Tooltip("새 검이 나타나는 위치 (비우면 상자 위)")]
        [SerializeField] Transform spawnPoint;

        void Reset() => view = ViewId.Forge;

        public override bool CanInteract(PlayerInteraction p) => HandsEmpty(p) && Game != null;

        public override string GetPrompt(PlayerInteraction p) =>
            HandsEmpty(p) ? "철괴 상자 — 새 검 꺼내기" : "철괴 상자 — 손이 찼습니다";

        public override void Interact(PlayerInteraction p, InteractionKind kind)
        {
            if (kind == InteractionKind.Secondary || !CanInteract(p)) return;
            Vector3 at = spawnPoint != null ? spawnPoint.position : transform.position + Vector3.up * 0.5f;
            SwordObject sword = SwordObject.Create(Game.Balance, at, transform.rotation);
            p.TakeIntoHand(sword);
            transform.DOPunchScale(Vector3.one * 0.05f, 0.2f, 5, 0.5f).SetLink(gameObject);
        }
    }
}
