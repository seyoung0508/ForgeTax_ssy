using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>풀무. 누르고 있는 동안 화덕 온도가 빨리 오른다.</summary>
    public sealed class BellowsHandle : InteractableBase
    {
        [SerializeField] FurnaceController furnace;
        [Tooltip("눌릴 때 찌그러지는 부분 (비우면 자기 자신)")]
        [SerializeField] Transform squashTarget;

        Vector3 _baseScale;
        Tween _pump;

        public override bool SupportsHold => true;

        void Reset() => view = ViewId.Forge;

        void Awake()
        {
            if (furnace == null) furnace = GetComponentInParent<FurnaceController>();
            if (squashTarget == null) squashTarget = transform;
            _baseScale = squashTarget.localScale;
        }

        public override bool CanInteract(PlayerInteraction p) => furnace != null && furnace.Sword != null;

        public override string GetPrompt(PlayerInteraction p)
        {
            if (furnace == null) return "풀무 (화덕 연결 안 됨)";
            if (furnace.Sword == null) return "풀무 — 화덕에 검이 없습니다";
            return $"누르고 있으면 가열 — 온도 {furnace.Sword.Heat:0}";
        }

        public override void Interact(PlayerInteraction p, InteractionKind kind)
        {
            if (furnace == null) return;
            if (kind == InteractionKind.HoldStart)
            {
                furnace.Blowing = true;
                if (Game != null && Game.Views != null) Game.Views.Locked = true;
                _pump?.Kill();
                squashTarget.localScale = _baseScale;
                _pump = squashTarget.DOScaleY(_baseScale.y * 0.55f, 0.22f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetLink(gameObject);
            }
            else if (kind == InteractionKind.HoldEnd)
            {
                Stop();
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Stop();
        }

        void Stop()
        {
            if (furnace != null) furnace.Blowing = false;
            if (Game != null && Game.Views != null) Game.Views.Locked = false;
            _pump?.Kill();
            _pump = null;
            if (squashTarget != null) squashTarget.DOScale(_baseScale, 0.15f).SetLink(gameObject);
        }
    }
}
