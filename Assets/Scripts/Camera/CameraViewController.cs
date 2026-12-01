using System;
using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 작업 구역(상점 · 제련 · 상납) 사이를 DOMove / DORotate로 부드럽게 오간다.
    /// CameraRig(이 컴포넌트) → ShakePivot → Main Camera 구조를 전제로 한다.
    /// 뷰 위치는 씬에 놓은 빈 오브젝트(앵커)의 위치·회전으로 정한다.
    /// </summary>
    public sealed class CameraViewController : MonoBehaviour
    {
        [Serializable]
        public struct ViewEntry
        {
            public ViewId id;
            public Transform anchor;
            [Range(20f, 90f)] public float fieldOfView;
        }

        [SerializeField] ViewEntry[] views = new ViewEntry[0];
        [SerializeField] Camera targetCamera;
        [Tooltip("흔들림 전용 Transform (Main Camera의 부모). 비워 두면 카메라의 부모를 쓴다.")]
        [SerializeField] Transform shakePivot;
        [SerializeField] ViewId startView = ViewId.Forge;
        [SerializeField] float transitionDuration = 0.45f;
        [SerializeField] Ease transitionEase = Ease.InOutCubic;

        Sequence _transition;
        ViewId? _queued;

        public ViewId Current { get; private set; }
        public bool IsTransitioning { get; private set; }
        /// <summary>true면 뷰 전환을 막는다 (광열 중, 풀무 홀드 중 등).</summary>
        public bool Locked { get; set; }

        public event Action<ViewId> ViewChanged;
        public event Action TransitionBlocked;

        void Awake()
        {
            if (targetCamera == null) targetCamera = GetComponentInChildren<Camera>();
            if (shakePivot == null && targetCamera != null && targetCamera.transform.parent != null)
                shakePivot = targetCamera.transform.parent;
        }

        // 다른 스크립트가 시작하자마자 카메라를 옮겼다면(타이틀 화면 등) 덮어쓰지 않는다.
        void Start()
        {
            if (!IsTransitioning) SnapTo(startView);
        }

        void Update()
        {
            GameLoopManager game = GameLoopManager.Instance;
            if (game != null && game.InputLocked) return;

            if (GameInput.ViewLeft) Step(-1);
            else if (GameInput.ViewRight) Step(+1);
            else if (GameInput.View1) GoTo(ViewId.Shop);
            else if (GameInput.View2) GoTo(ViewId.Forge);
            else if (GameInput.View3) GoTo(ViewId.Tribute);
        }

        public bool Step(int direction)
        {
            int next = (int)Current + direction;
            if (next < (int)ViewId.Shop || next > (int)ViewId.Tribute) return false;
            return GoTo((ViewId)next);
        }

        /// <summary>뷰 전환. force면 잠금과 진행 중 전환을 무시한다 (정산처럼 게임이 강제로 옮길 때).</summary>
        public bool GoTo(ViewId id, bool force = false)
        {
            if (!force && Locked)
            {
                TransitionBlocked?.Invoke();
                return false;
            }
            if (!force && IsTransitioning)
            {
                _queued = id; // 전환 중 입력은 하나만 기억했다가 이어서 처리
                return false;
            }
            if (!force && id == Current) return false;
            if (!TryGet(id, out ViewEntry entry)) return false;

            _transition?.Kill();
            _queued = null;
            IsTransitioning = true;

            _transition = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            _transition.Join(transform.DOMove(entry.anchor.position, transitionDuration).SetEase(transitionEase));
            _transition.Join(transform.DORotateQuaternion(entry.anchor.rotation, transitionDuration).SetEase(transitionEase));
            if (targetCamera != null && entry.fieldOfView > 0f)
                _transition.Join(targetCamera.DOFieldOfView(entry.fieldOfView, transitionDuration).SetEase(transitionEase));
            _transition.OnComplete(() =>
            {
                IsTransitioning = false;
                Current = id;
                ViewChanged?.Invoke(id);
                if (_queued.HasValue)
                {
                    ViewId q = _queued.Value;
                    _queued = null;
                    GoTo(q);
                }
            });
            return true;
        }

        /// <summary>트윈 없이 즉시 이동 (게임 시작 시).</summary>
        public void SnapTo(ViewId id)
        {
            if (!TryGet(id, out ViewEntry entry)) return;
            _transition?.Kill();
            IsTransitioning = false;
            transform.SetPositionAndRotation(entry.anchor.position, entry.anchor.rotation);
            if (targetCamera != null && entry.fieldOfView > 0f) targetCamera.fieldOfView = entry.fieldOfView;
            Current = id;
            ViewChanged?.Invoke(id);
        }

        /// <summary>
        /// 뷰 목록에 없는 임의의 앵커로 날아간다 (결전 같은 연출용). 다시 GoTo/SnapTo를 부르면 일반 뷰로 돌아온다.
        /// </summary>
        public Sequence FlyTo(Transform anchor, float fieldOfView, float duration, Ease ease = Ease.InOutSine)
        {
            if (anchor == null) return null;
            _transition?.Kill();
            _queued = null;
            IsTransitioning = true;
            _transition = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            _transition.Join(transform.DOMove(anchor.position, duration).SetEase(ease));
            _transition.Join(transform.DORotateQuaternion(anchor.rotation, duration).SetEase(ease));
            if (targetCamera != null && fieldOfView > 0f)
                _transition.Join(targetCamera.DOFieldOfView(fieldOfView, duration).SetEase(ease));
            _transition.OnComplete(() => IsTransitioning = false);
            return _transition;
        }

        public Camera TargetCamera => targetCamera;

        /// <summary>DOShakePosition으로 카메라를 흔든다. 히트스탑 중에도 흔들리도록 unscaled.</summary>
        public void Shake(float strength, float duration, int vibrato = 25)
        {
            if (shakePivot == null) return;
            shakePivot.DOKill(true);
            shakePivot.localPosition = Vector3.zero;
            shakePivot.DOShakePosition(duration, strength, vibrato, 90f, false, true)
                .SetUpdate(true)
                .SetLink(shakePivot.gameObject)
                .OnComplete(() => shakePivot.localPosition = Vector3.zero);
        }

        bool TryGet(ViewId id, out ViewEntry entry)
        {
            foreach (ViewEntry v in views)
            {
                if (v.id == id && v.anchor != null)
                {
                    entry = v;
                    return true;
                }
            }
            entry = default;
            Debug.LogWarning($"[CameraViewController] {id} 뷰의 앵커가 연결되지 않았습니다.", this);
            return false;
        }
    }
}
