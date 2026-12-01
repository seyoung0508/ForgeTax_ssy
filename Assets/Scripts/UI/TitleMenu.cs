using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Smithy
{
    /// <summary>
    /// 메인 메뉴. 대장간을 비스듬히 내려다보는 카메라가 천천히 흔들리는 가운데 로고와 버튼을 띄운다.
    /// 게임 시작 / 조작법 안내 / 게임 종료. 씬에 없으면 GameLoopManager가 자동으로 붙인다.
    /// </summary>
    public sealed class TitleMenu : MonoBehaviour
    {
        [Header("문구")]
        [SerializeField] string title = "족쇄의 모루";
        [SerializeField] string subtitle = "THE SHACKLED ANVIL";
        [SerializeField] string tagline = "영주의 대장간에 묶인 드워프 대장장이의 15일";
        [SerializeField] string versionText = "v0.6";

        [Header("카메라")]
        [Tooltip("타이틀 화면 카메라 위치·방향. 비우면 대장간을 내려다보는 위치에 자동 생성")]
        [SerializeField] Transform titleCameraAnchor;
        [SerializeField] float titleFieldOfView = 50f;
        [Tooltip("카메라가 좌우로 천천히 흔들리는 폭(m)과 한 번 왕복 시간(초)")]
        [SerializeField] float swayDistance = 0.35f;
        [SerializeField] float swayPeriod = 9f;

        RectTransform _root;
        CanvasGroup _group;
        TextMeshProUGUI _title;
        GameObject _controls;
        Tween _sway;

        public bool IsShowing => _group != null && _group.gameObject.activeSelf && _group.alpha > 0.01f;

        void Awake()
        {
            Build();
            _group.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!IsShowing) return;
            if (_controls.activeSelf && (GameInput.Cancel || GameInput.Confirm)) _controls.SetActive(false);
            else if (GameInput.Confirm) StartGame();
        }

        // ───────── 표시 ─────────

        public void Show()
        {
            _group.gameObject.SetActive(true);
            _controls.SetActive(false);
            _group.DOKill();
            _group.alpha = 0f;
            DOTween.To(() => _group.alpha, a => _group.alpha = a, 1f, 1.2f).SetUpdate(true).SetTarget(_group);

            // 로고가 위에서 내려앉는다
            RectTransform t = _title.rectTransform;
            t.DOKill();
            t.localScale = Vector3.one * 1.25f;
            t.DOScale(1f, 1.4f).SetEase(Ease.OutCubic).SetUpdate(true);

            CameraViewController views = GameLoopManager.Instance != null ? GameLoopManager.Instance.Views : null;
            if (views == null) return;
            EnsureAnchor();
            _sway?.Kill();
            Sequence fly = views.FlyTo(titleCameraAnchor, titleFieldOfView, 1.2f);
            Vector3 home = titleCameraAnchor.position;
            Vector3 side = titleCameraAnchor.right * swayDistance;
            if (fly != null)
            {
                fly.OnComplete(() =>
                {
                    views.transform.position = home - side;
                    _sway = views.transform.DOMove(home + side, swayPeriod * 0.5f)
                        .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(views.gameObject);
                });
            }
        }

        public void Hide()
        {
            _sway?.Kill();
            _sway = null;
            if (_group == null || !_group.gameObject.activeSelf) return;
            _group.DOKill();
            DOTween.To(() => _group.alpha, a => _group.alpha = a, 0f, 0.4f).SetUpdate(true).SetTarget(_group)
                .OnComplete(() => _group.gameObject.SetActive(false));
        }

        void StartGame()
        {
            if (GameLoopManager.Instance == null) return;
            Hide();
            GameLoopManager.Instance.StartNewGame();
        }

        void EnsureAnchor()
        {
            if (titleCameraAnchor != null) return;
            // 모루를 중심으로 뒤쪽 높은 곳에서 내려다본다
            AnvilController anvil = GameLoopManager.Instance != null ? GameLoopManager.Instance.Anvil : null;
            Vector3 focus = anvil != null ? anvil.transform.position + Vector3.up * 0.8f : new Vector3(0f, 0.9f, 1.3f);
            Vector3 pos = focus + new Vector3(-1.6f, 1.6f, -3.2f);
            titleCameraAnchor = new GameObject("TitleCameraAnchor").transform;
            titleCameraAnchor.SetPositionAndRotation(pos, Quaternion.LookRotation(focus + Vector3.right * 1.2f - pos, Vector3.up));
        }

        // ───────── 구성 ─────────

        void Build()
        {
            _root = UIBuilder.Canvas(transform, "Title Canvas", 40);
            _group = _root.gameObject.AddComponent<CanvasGroup>();

            // 아래쪽을 어둡게 깔아 글자가 잘 보이게
            Image shade = UIBuilder.Image(_root, "Shade", new Color(0f, 0f, 0f, 0.45f));
            RectTransform sr = shade.rectTransform;
            sr.anchorMin = Vector2.zero;
            sr.anchorMax = new Vector2(0.55f, 1f);
            sr.offsetMin = sr.offsetMax = Vector2.zero;

            _title = UIBuilder.Text(_root, "Logo", 120, TextAlignmentOptions.Left, new Color(1f, 0.78f, 0.35f));
            Place(_title.rectTransform, new Vector2(120, -170), new Vector2(1000, 160));
            _title.text = title;
            _title.fontStyle = FontStyles.Bold;
            _title.characterSpacing = 4f;

            TextMeshProUGUI sub = UIBuilder.Text(_root, "Subtitle", 34, TextAlignmentOptions.Left, new Color(0.9f, 0.6f, 0.35f));
            Place(sub.rectTransform, new Vector2(126, -330), new Vector2(1000, 50));
            sub.text = subtitle;
            sub.characterSpacing = 18f;

            TextMeshProUGUI tag = UIBuilder.Text(_root, "Tagline", 28, TextAlignmentOptions.Left, UIBuilder.SubColor);
            Place(tag.rectTransform, new Vector2(126, -390), new Vector2(1000, 44));
            tag.text = tagline;

            string[] labels = { "게임 시작", "조작법 안내", "게임 종료" };
            UnityEngine.Events.UnityAction[] actions =
            {
                StartGame,
                () => _controls.SetActive(true),
                GameLoopManager.QuitGame
            };
            for (int i = 0; i < labels.Length; i++)
            {
                Color c = i == 0 ? new Color(0.78f, 0.38f, 0.15f) : new Color(0.25f, 0.21f, 0.19f, 0.95f);
                Button b = UIBuilder.Button(_root, labels[i], c, actions[i]);
                Place((RectTransform)b.transform, new Vector2(126, -500 - i * 100), new Vector2(380, 80));
                // 마우스를 올리면 살짝 오른쪽으로 밀림
                AddHoverNudge(b);
            }

            TextMeshProUGUI hint = UIBuilder.Text(_root, "Hint", 22, TextAlignmentOptions.Left, UIBuilder.SubColor);
            Place(hint.rectTransform, new Vector2(126, -820), new Vector2(800, 40));
            hint.text = "Enter: 게임 시작";

            TextMeshProUGUI version = UIBuilder.Text(_root, "Version", 20, TextAlignmentOptions.BottomRight, UIBuilder.SubColor);
            RectTransform vr = version.rectTransform;
            vr.anchorMin = vr.anchorMax = vr.pivot = new Vector2(1f, 0f);
            vr.anchoredPosition = new Vector2(-30, 24);
            vr.sizeDelta = new Vector2(400, 40);
            version.text = versionText;

            _controls = BuildControlsPanel(_root, () => _controls.SetActive(false));
        }

        /// <summary>조작법 안내 창 (타이틀과 일시정지 메뉴가 같이 씀).</summary>
        public static GameObject BuildControlsPanel(Transform parent, UnityEngine.Events.UnityAction onClose)
        {
            Image dim = UIBuilder.Image(parent, "Controls", new Color(0f, 0f, 0f, 0.7f), raycast: true);
            UIBuilder.Stretch(dim.rectTransform);
            Image box = UIBuilder.Image(dim.transform, "Box", UIBuilder.PanelColor, raycast: true);
            RectTransform br = box.rectTransform;
            br.anchorMin = br.anchorMax = br.pivot = new Vector2(0.5f, 0.5f);
            br.sizeDelta = new Vector2(1240, 820);

            TextMeshProUGUI head = UIBuilder.Text(box.transform, "Title", 44, TextAlignmentOptions.Top, new Color(1f, 0.8f, 0.4f));
            RectTransform hr = head.rectTransform;
            hr.anchorMin = new Vector2(0f, 1f); hr.anchorMax = new Vector2(1f, 1f); hr.pivot = new Vector2(0.5f, 1f);
            hr.anchoredPosition = new Vector2(0f, -30f); hr.sizeDelta = new Vector2(0f, 60f);
            head.text = "조작법 안내";
            head.fontStyle = FontStyles.Bold;

            TextMeshProUGUI body = UIBuilder.Text(box.transform, "Body", 27, TextAlignmentOptions.TopLeft, UIBuilder.TextColor);
            RectTransform bodyRt = body.rectTransform;
            bodyRt.anchorMin = Vector2.zero; bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(60f, 120f); bodyRt.offsetMax = new Vector2(-60f, -110f);
            body.text = UIBuilder.ControlsText;
            body.lineSpacing = 8f;

            Button close = UIBuilder.Button(box.transform, "닫기 (ESC)", new Color(0.78f, 0.38f, 0.15f), onClose);
            RectTransform cr = (RectTransform)close.transform;
            cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(0.5f, 0f);
            cr.anchoredPosition = new Vector2(0f, 30f);
            cr.sizeDelta = new Vector2(300f, 70f);

            dim.gameObject.SetActive(false);
            return dim.gameObject;
        }

        static void Place(RectTransform rt, Vector2 topLeft, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeft;
            rt.sizeDelta = size;
        }

        // DOTween UI 모듈 없이도 되도록 DOTween.To로 anchoredPosition.x만 옮긴다
        static void SlideX(RectTransform rt, float x)
        {
            DOTween.Kill(rt);
            DOTween.To(() => rt.anchoredPosition.x, v => rt.anchoredPosition = new Vector2(v, rt.anchoredPosition.y), x, 0.15f)
                .SetUpdate(true).SetTarget(rt);
        }

        static void AddHoverNudge(Button b)
        {
            var trigger = b.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            RectTransform rt = (RectTransform)b.transform;
            float baseX = rt.anchoredPosition.x;

            var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => SlideX(rt, baseX + 18f));
            var exit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => SlideX(rt, baseX));
            trigger.triggers.Add(enter);
            trigger.triggers.Add(exit);
        }
    }
}
