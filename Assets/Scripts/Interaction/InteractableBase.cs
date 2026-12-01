using System.Collections.Generic;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 작업대 공통 기반. 뷰 소속과 호버 하이라이트(Emission을 살짝 올림)를 처리한다.
    /// 하위 클래스는 CanInteract / GetPrompt / Interact만 구현하면 된다.
    /// 하이라이트는 자식 렌더러를 자동으로 찾으므로, 자식 모델을 외부 3D 모델로 갈아끼워도 그대로 동작한다.
    /// </summary>
    public abstract class InteractableBase : MonoBehaviour, IInteractable
    {
        [SerializeField] protected ViewId view = ViewId.Forge;
        [SerializeField] Color highlightColor = new Color(0.22f, 0.16f, 0.08f);

        RendererGroup _highlight;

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

        /// <summary>
        /// 자식의 모든 MeshRenderer / SkinnedMeshRenderer(검·카드·3D 글자 제외)의 발광을 살짝 올린다.
        /// 기본 도형이든 외부 모델이든 상관없다. 외부 모델 머티리얼의 Emission이 꺼져 있으면 처음 한 번 켠다.
        /// </summary>
        void SetHighlight(bool on)
        {
            if (on)
            {
                // 자식 모델이 바뀌었을 수 있으므로 켤 때마다 다시 모은다
                _highlight = RendererGroup.Collect(transform);
                _highlight.SetEmission(highlightColor);
            }
            else if (_highlight != null)
            {
                _highlight.SetEmission(Color.black);
                _highlight = null;
            }
        }

        /// <summary>안내 문구 공용: 손이 비었는지 / 무엇을 들었는지.</summary>
        protected static bool HandsEmpty(PlayerInteraction p) => p == null || p.Held == null;
    }
}
