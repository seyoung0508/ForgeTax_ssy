using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>종. 울리면 정산 확인 창이 뜬다.</summary>
    public sealed class BellStation : InteractableBase
    {
        [Tooltip("흔들릴 종 몸체의 회전축 (선택)")]
        [SerializeField] Transform bellPivot;

        void Reset() => view = ViewId.Tribute;

        public override bool CanInteract(PlayerInteraction p) => Game != null && Game.Phase == GamePhase.Work;

        public override string GetPrompt(PlayerInteraction p)
        {
            if (Game == null) return "종";
            return $"종 울리기 — {Game.Day}일차 정산 (상납대 {Game.TributeTotal:N0} / 할당량 {Game.Quota:N0})";
        }

        public override void Interact(PlayerInteraction p, InteractionKind kind)
        {
            if (kind == InteractionKind.Secondary || !CanInteract(p)) return;
            Ring();
            Game.Tribute.RequestSettlement();
        }

        public void Ring()
        {
            if (bellPivot == null) return;
            bellPivot.DOKill(true);
            bellPivot.DOPunchRotation(new Vector3(0f, 0f, 28f), 0.9f, 7, 0.6f).SetUpdate(true).SetLink(gameObject);
        }
    }
}
