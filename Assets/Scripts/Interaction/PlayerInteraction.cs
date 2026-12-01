using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Smithy
{
    /// <summary>
    /// 마우스 커서 위치에서 Raycast를 쏴 IInteractable을 찾고, 호버·클릭·홀드·우클릭을 전달한다.
    /// 플레이어의 손(들고 있는 검 1자루)도 여기서 관리한다. Main Camera에 붙인다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class PlayerInteraction : MonoBehaviour
    {
        [SerializeField] Transform handAnchor;
        [SerializeField] float maxDistance = 12f;
        [SerializeField] LayerMask raycastMask = ~0;

        const int IgnoreRaycastLayer = 2;

        Camera _cam;
        IInteractable _hovered;
        IInteractable _holding;

        public SwordObject Held { get; private set; }
        public IInteractable Hovered => _hovered;
        public RaycastHit LastHit { get; private set; }
        public Camera Cam => _cam;

        public event Action HoverChanged;
        public event Action HandChanged;

        void Awake()
        {
            _cam = GetComponent<Camera>();
            if (handAnchor == null)
            {
                // 씬에서 연결을 빼먹어도 동작하도록 화면 오른쪽 아래에 손 위치를 만든다.
                handAnchor = new GameObject("HandAnchor").transform;
                handAnchor.SetParent(transform, false);
                handAnchor.localPosition = new Vector3(0.28f, -0.22f, 0.55f);
                handAnchor.localRotation = Quaternion.Euler(10f, -20f, 0f);
            }
        }

        void Update()
        {
            GameLoopManager game = GameLoopManager.Instance;
            CameraViewController views = game != null ? game.Views : null;

            bool blocked = game == null
                           || game.InputLocked
                           || (views != null && views.IsTransitioning)
                           || IsPointerOverUI();

            IInteractable target = null;
            if (!blocked)
            {
                Ray ray = _cam.ScreenPointToRay(GameInput.PointerPosition);
                if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, raycastMask, QueryTriggerInteraction.Ignore))
                {
                    LastHit = hit;
                    target = hit.collider.GetComponentInParent<IInteractable>();
                    if (target != null && views != null && target.View != views.Current) target = null;
                    // 파괴된 MonoBehaviour 걸러내기
                    if (target is MonoBehaviour mb && mb == null) target = null;
                }
            }

            SetHover(target);

            // 홀드 종료: 버튼을 뗐거나, 막혔거나, 커서가 대상을 벗어났을 때
            if (_holding != null && (!GameInput.PrimaryHeld || blocked || !ReferenceEquals(_holding, target)))
            {
                IInteractable h = _holding;
                _holding = null;
                if (!(h is MonoBehaviour hm) || hm != null) h.Interact(this, InteractionKind.HoldEnd);
            }

            if (target == null) return;

            if (GameInput.PrimaryDown && target.CanInteract(this))
            {
                if (target.SupportsHold)
                {
                    _holding = target;
                    target.Interact(this, InteractionKind.HoldStart);
                }
                else
                {
                    target.Interact(this, InteractionKind.Click);
                }
                HoverChanged?.Invoke(); // 상태가 바뀌었으니 안내 문구 갱신
            }

            if (GameInput.SecondaryDown)
            {
                target.Interact(this, InteractionKind.Secondary);
                HoverChanged?.Invoke();
            }
        }

        void SetHover(IInteractable target)
        {
            if (ReferenceEquals(target, _hovered)) return;
            if (_hovered is MonoBehaviour old && old != null) _hovered.OnHoverExit();
            _hovered = target;
            _hovered?.OnHoverEnter();
            HoverChanged?.Invoke();
        }

        public string CurrentPrompt => _hovered != null ? _hovered.GetPrompt(this) : null;
        public bool CurrentCanInteract => _hovered != null && _hovered.CanInteract(this);

        static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        // ───────── 손 ─────────

        /// <summary>검을 손에 쥔다. 이미 들고 있으면 실패.</summary>
        public bool TakeIntoHand(SwordObject sword)
        {
            if (sword == null || Held != null) return false;
            Held = sword;
            sword.SetLocation(SwordLocation.Hand);
            sword.SetLayerRecursive(IgnoreRaycastLayer); // 카메라 앞의 검이 Raycast를 가리지 않게
            sword.MoveTo(handAnchor);
            HandChanged?.Invoke();
            return true;
        }

        /// <summary>손에서 검을 내려놓는다 (어디에 둘지는 호출한 쪽이 정한다).</summary>
        public SwordObject ReleaseFromHand()
        {
            SwordObject s = Held;
            if (s == null) return null;
            Held = null;
            s.SetLayerRecursive(0);
            HandChanged?.Invoke();
            return s;
        }

        /// <summary>손에 든 검이 파괴·소비됐을 때.</summary>
        public void ClearHandIf(SwordObject sword)
        {
            if (Held == sword)
            {
                Held = null;
                HandChanged?.Invoke();
            }
        }
    }
}
