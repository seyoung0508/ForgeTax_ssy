using System.Collections.Generic;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 작업대 공통 기반. 뷰 소속과 호버 하이라이트(Emission을 살짝 올림)를 처리한다.
    /// 하위 클래스는 CanInteract / GetPrompt / Interact만 구현하면 된다.
    /// 하이라이트가 보이려면 작업대 머티리얼의 Emission이 켜져 있어야 한다 (씬 빌더가 만드는 머티리얼은 켜져 있다).
    /// </summary>
    public abstract class InteractableBase : MonoBehaviour, IInteractable
    {
        [SerializeField] protected ViewId view = ViewId.Forge;
        [SerializeField] Color highlightColor = new Color(0.22f, 0.16f, 0.08f);

        static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
        readonly List<Renderer> _highlighted = new List<Renderer>();

        public ViewId View => view;
        public virtual bool SupportsHold => false;

        protected GameLoopManager Game => GameLoopManager.Instance;
        protected BalanceConfig Balance => GameLoopManager.Instance != null ? GameLoopManager.Instance.Balance : null;

        public abstract bool CanInteract(PlayerInteraction player);
        public abstract string GetPrompt(PlayerInteraction player);
        public abstract void Interact(PlayerInteraction player, InteractionKind kind);

        public virtual void OnHoverEnter() => SetHighlight(true);
        public virtual void OnHoverExit() => SetHighlight(false);

        protected virtual void OnDisable() => SetHighlight(false);

        void SetHighlight(bool on)
        {
            // 끌 때는 켤 때 건드린 렌더러만 되돌린다.
            if (!on)
            {
                foreach (Renderer r in _highlighted)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(Block);
                    Block.SetColor(RuntimeMaterials.EmissionColorId, Color.black);
                    r.SetPropertyBlock(Block);
                }
                _highlighted.Clear();
                return;
            }

            _highlighted.Clear();
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                // 검(온도 발광), 유물 카드, 3D 글자, 파티클은 건드리지 않는다.
                if (r.GetComponentInParent<SwordObject>() != null) continue;
                if (r.GetComponentInParent<RelicCard>() != null) continue;
                if (r.GetComponent<TMPro.TMP_Text>() != null) continue;
                if (!(r is MeshRenderer)) continue;
                r.GetPropertyBlock(Block);
                Block.SetColor(RuntimeMaterials.EmissionColorId, highlightColor);
                r.SetPropertyBlock(Block);
                _highlighted.Add(r);
            }
        }

        /// <summary>안내 문구 공용: 손이 비었는지 / 무엇을 들었는지.</summary>
        protected static bool HandsEmpty(PlayerInteraction p) => p == null || p.Held == null;
    }
}
