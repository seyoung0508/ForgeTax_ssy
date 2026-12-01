using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Smithy
{
    /// <summary>코드로 uGUI + TextMeshPro 화면을 만들 때 쓰는 작은 도우미.</summary>
    public static class UIBuilder
    {
        public static readonly Color TextColor = new Color(0.95f, 0.91f, 0.84f);
        public static readonly Color SubColor = new Color(0.72f, 0.66f, 0.58f);
        public static readonly Color PanelColor = new Color(0.08f, 0.065f, 0.055f, 0.88f);

        public static RectTransform Canvas(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            EnsureEventSystem();
            return (RectTransform)go.transform;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public static Image Image(Transform parent, string name, Color color, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, float size, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            UIFont.ApplyTo(t);
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        public static Button Button(Transform parent, string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            Image img = Image(parent, "Button", Color.white, raycast: true);
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            ColorBlock cb = button.colors;
            cb.normalColor = color;
            cb.highlightedColor = Color.Lerp(color, Color.white, 0.2f);
            cb.pressedColor = Color.Lerp(color, Color.black, 0.2f);
            cb.selectedColor = color;
            cb.colorMultiplier = 1f;
            button.colors = cb;
            button.onClick.AddListener(() =>
            {
                onClick();
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            });
            TextMeshProUGUI t = Text(img.transform, "Label", 30, TextAlignmentOptions.Center, TextColor);
            Stretch(t.rectTransform);
            t.text = label;
            t.fontStyle = FontStyles.Bold;
            return button;
        }

        /// <summary>0~1 가로 슬라이더 (배경 + 채움 + 손잡이).</summary>
        public static Slider Slider(Transform parent, float value, UnityEngine.Events.UnityAction<float> onChange)
        {
            var root = new GameObject("Slider", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var slider = root.AddComponent<Slider>();

            Image bg = Image(root.transform, "Background", new Color(1f, 1f, 1f, 0.12f));
            RectTransform bgRt = bg.rectTransform;
            bgRt.anchorMin = new Vector2(0f, 0.35f);
            bgRt.anchorMax = new Vector2(1f, 0.65f);
            bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;

            var fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
            fillArea.SetParent(root.transform, false);
            fillArea.anchorMin = new Vector2(0f, 0.35f);
            fillArea.anchorMax = new Vector2(1f, 0.65f);
            fillArea.offsetMin = new Vector2(5f, 0f);
            fillArea.offsetMax = new Vector2(-15f, 0f);
            Image fill = Image(fillArea, "Fill", new Color(0.95f, 0.55f, 0.2f));
            fill.rectTransform.sizeDelta = new Vector2(10f, 0f);

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform)).GetComponent<RectTransform>();
            handleArea.SetParent(root.transform, false);
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(10f, 0f);
            handleArea.offsetMax = new Vector2(-10f, 0f);
            Image handle = Image(handleArea, "Handle", new Color(1f, 0.9f, 0.75f), raycast: true);
            handle.rectTransform.sizeDelta = new Vector2(22f, 0f);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            slider.onValueChanged.AddListener(onChange);
            return slider;
        }

        /// <summary>타이틀과 일시정지 메뉴가 함께 쓰는 조작법 안내.</summary>
        public const string ControlsText =
            "<b>목표</b>\n" +
            "검을 달구고 두드려 강화한 뒤, 상납대에 올려 매일의 할당량을 채우세요.\n" +
            "마지막 날을 버티면 영주와의 결전이 기다립니다.\n\n" +
            "<b>조작</b>\n" +
            "좌클릭 — 상호작용 (철괴 상자, 화덕, 모루, 담금질통, 상납대, 자판기, 종)\n" +
            "좌클릭 길게 — 풀무 밟기 / 광열 중 모루 연타\n" +
            "우클릭 — 모루 위의 검 집기\n" +
            "A · D 또는 ← · → — 구역 전환 (자판기 · 대장간 · 상납대)\n" +
            "1 · 2 · 3 — 구역 바로 가기\n" +
            "Enter — 창 확인   ·   ESC — 일시정지\n\n" +
            "<b>제련 순서</b>\n" +
            "철괴 상자 → 화덕(석탄 1) → 풀무로 달구기 → 모루에서 두드리기 → 담금질통에서 완성\n" +
            "온도가 25 아래로 떨어지면 다시 화덕으로. 높이 강화할수록 값지지만 부러질 확률도 커집니다.";

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
    }
}
