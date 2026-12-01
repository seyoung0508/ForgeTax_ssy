using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Smithy
{
    /// <summary>
    /// 동적 행동 가이드. 게임 상태(손에 든 검, 화덕·모루 위 검, 온도, 석탄, 상납대 합계)를 보고
    /// 지금 해야 할 일 한 가지를 화면 위쪽에 알려주고, 해당 작업대 위에 빛나는 마름모 표시를 띄운다.
    /// 대상이 다른 구역에 있으면 어느 키로 가야 하는지도 붙인다.
    /// 일시정지 메뉴에서 끌 수 있고, 설정은 PlayerPrefs에 저장된다.
    /// </summary>
    public sealed class TutorialGuide : MonoBehaviour
    {
        const string PrefKey = "Smithy.ShowGuide";

        [SerializeField] Color markerColor = new Color(1f, 0.85f, 0.3f);
        [SerializeField] float markerSize = 0.12f;
        [SerializeField] float markerHeight = 0.25f;

        static bool? _enabled;

        /// <summary>가이드 표시 여부 (기본 켜짐, 저장됨).</summary>
        public static bool Enabled
        {
            get
            {
                if (!_enabled.HasValue) _enabled = PlayerPrefs.GetInt(PrefKey, 1) == 1;
                return _enabled.Value;
            }
            set
            {
                _enabled = value;
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
            }
        }

        RectTransform _panel;
        CanvasGroup _group;
        TextMeshProUGUI _text;
        Transform _marker;
        string _lastText;
        Component _lastTarget;

        FurnaceController _furnace;
        BellowsHandle _bellows;
        IronCrate _crate;
        QuenchTub _quench;
        BellStation _bell;
        RelicVendingMachine _vending;

        GameLoopManager Game => GameLoopManager.Instance;

        void Awake() => Build();

        void Start()
        {
            _furnace = FindAnyObjectByType<FurnaceController>();
            _bellows = FindAnyObjectByType<BellowsHandle>();
            _crate = FindAnyObjectByType<IronCrate>();
            _quench = FindAnyObjectByType<QuenchTub>();
            _bell = FindAnyObjectByType<BellStation>();
            _vending = FindAnyObjectByType<RelicVendingMachine>();
        }

        void LateUpdate()
        {
            bool visible = Enabled && Game != null && !Game.IsPaused && Game.IsFreePlay;
            string text = null;
            Component target = null;
            if (visible) Decide(out text, out target);
            if (string.IsNullOrEmpty(text)) visible = false;

            _group.alpha = Mathf.MoveTowards(_group.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            if (!visible)
            {
                _marker.gameObject.SetActive(false);
                _lastTarget = null;
                return;
            }

            // 대상이 다른 구역에 있으면 이동 키를 붙인다
            ViewId? targetView = target is IInteractable ia ? ia.View : (target is RelicVendingMachine ? ViewId.Shop : (ViewId?)null);
            CameraViewController views = Game.Views;
            bool sameView = views == null || !targetView.HasValue || targetView.Value == views.Current;
            if (!sameView) text += $"   <color=#B8A894>({MoveHint(views.Current, targetView.Value)})</color>";

            if (text != _lastText)
            {
                _lastText = text;
                _text.text = text;
                _panel.DOKill(true);
                _panel.DOPunchScale(Vector3.one * 0.05f, 0.25f, 5, 0.5f).SetUpdate(true);
            }

            UpdateMarker(sameView ? target : null);
        }

        // ───────── 지금 할 일 ─────────

        void Decide(out string text, out Component target)
        {
            text = null;
            target = null;
            BalanceConfig cfg = Game.Balance;
            PlayerInteraction player = Game.Player;
            AnvilController anvil = Game.Anvil;
            SwordObject held = player != null ? player.Held : null;
            SwordObject onAnvil = anvil != null ? anvil.Sword : null;
            SwordObject inFurnace = _furnace != null ? _furnace.Sword : null;
            SwordSlotStation altar = Game.Tribute != null ? Game.Tribute.Altar : null;
            bool finalNight = Game.Phase == GamePhase.FinalForge;
            float cool = cfg.coolZoneMin;

            if (anvil != null && anvil.InFrenzy)
            {
                text = "광열! 모루를 누르고 있으면 빠르게 연타합니다";
                target = anvil;
                return;
            }

            if (held != null)
            {
                if (held.IsFinished)
                {
                    if (finalNight)
                    {
                        text = "결전용 검을 상납대에 올리세요";
                        target = altar;
                    }
                    else
                    {
                        text = "완성! 상납대에 올려 할당량을 채우거나, 자판기에서 유물과 바꾸세요";
                        target = altar;
                    }
                    return;
                }

                if (held.Heat >= cool && onAnvil == null)
                {
                    text = "모루를 클릭해 달군 검을 올리세요";
                    target = anvil;
                    return;
                }
                if (held.Level > 0)
                {
                    text = held.Heat >= cool
                        ? "모루가 차 있습니다 — 담금질통에 넣어 이 검을 완성하세요"
                        : "식었습니다 — 화덕에 다시 넣거나, 담금질통에 넣어 완성하세요";
                    target = held.Heat >= cool || Game.Coal <= 0 ? (Component)_quench : _furnace;
                    return;
                }
                if (Game.Coal > 0)
                {
                    text = "화덕을 클릭해 검을 넣으세요 (석탄 1개)";
                    target = _furnace;
                }
                else
                {
                    text = "석탄을 다 썼습니다 — 상납대를 확인하고 종을 쳐서 하루를 마치세요";
                    target = _bell;
                }
                return;
            }

            // 손이 비었을 때
            if (inFurnace != null)
            {
                if (inFurnace.Heat < cfg.hotZoneMin)
                {
                    text = $"풀무를 누르고 있으면 빨리 달궈집니다 (온도 {inFurnace.Heat:0} / {cfg.hotZoneMin:0})";
                    target = _bellows != null ? (Component)_bellows : _furnace;
                }
                else
                {
                    text = "다 달궈졌습니다! 화덕을 클릭해 꺼내세요";
                    target = _furnace;
                }
                return;
            }

            if (onAnvil != null)
            {
                if (onAnvil.Heat >= cool)
                {
                    text = onAnvil.Level < 5
                        ? "모루를 클릭해 두드리세요 (온도가 식기 전에)"
                        : $"계속 두드리거나, 멈추려면 우클릭으로 집어 담금질통에 넣으세요 (지금 {onAnvil.DisplayName})";
                }
                else
                {
                    text = "검이 식었습니다 — 우클릭으로 집어 화덕에 다시 넣으세요";
                }
                target = anvil;
                return;
            }

            if (finalNight)
            {
                bool ready = false;
                if (altar != null) foreach (SwordObject s in altar.Swords) if (s.IsFinished) { ready = true; break; }
                if (ready)
                {
                    text = "준비됐다면 종을 쳐서 결전을 시작하세요";
                    target = _bell;
                    return;
                }
            }
            else if (Game.Phase == GamePhase.Work && Game.TributeTotal >= Game.Quota)
            {
                text = "할당량을 채웠습니다! 종을 쳐서 하루를 마치세요 (더 벌어 두면 내일 석탄 보너스)";
                target = _bell;
                return;
            }

            if (Game.Coal <= 0)
            {
                text = Game.TributeTotal >= Game.Quota || finalNight
                    ? "석탄을 다 썼습니다 — 종을 치세요"
                    : "석탄을 다 썼습니다 — 이대로 종을 치면 할당량 미달입니다";
                target = _bell;
                return;
            }

            text = "철괴 상자를 클릭해 새 검을 꺼내세요";
            target = _crate;
        }

        static string MoveHint(ViewId from, ViewId to)
        {
            string name = to == ViewId.Shop ? "자판기" : to == ViewId.Forge ? "대장간" : "상납대";
            string key = (int)to < (int)from ? "A" : "D";
            return $"{key} 또는 {(int)to + 1}: {name}으로";
        }

        // ───────── 대상 표시 ─────────

        void UpdateMarker(Component target)
        {
            if (target == null)
            {
                _marker.gameObject.SetActive(false);
                _lastTarget = null;
                return;
            }

            Collider col = target.GetComponentInChildren<Collider>();
            Vector3 top = col != null
                ? new Vector3(col.bounds.center.x, col.bounds.max.y, col.bounds.center.z)
                : target.transform.position + Vector3.up;
            float bob = Mathf.Sin(Time.unscaledTime * 4f) * 0.05f;
            _marker.position = top + Vector3.up * (markerHeight + bob);
            _marker.rotation = Quaternion.Euler(0f, Time.unscaledTime * 90f, 0f) * Quaternion.Euler(45f, 0f, 45f);

            if (!_marker.gameObject.activeSelf || target != _lastTarget)
            {
                _marker.gameObject.SetActive(true);
                _marker.DOKill(true);
                _marker.localScale = Vector3.one * markerSize * 0.3f;
                _marker.DOScale(markerSize, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);
            }
            _lastTarget = target;
        }

        // ───────── 구성 ─────────

        void Build()
        {
            RectTransform root = UIBuilder.Canvas(transform, "Guide Canvas", 15);
            Image bg = UIBuilder.Image(root, "GuidePanel", new Color(0.08f, 0.065f, 0.055f, 0.78f));
            _panel = bg.rectTransform;
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 1f);
            _panel.anchoredPosition = new Vector2(0f, -78f);
            _panel.sizeDelta = new Vector2(1250f, 54f);
            _group = bg.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;

            _text = UIBuilder.Text(_panel, "Text", 27, TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.65f));
            UIBuilder.Stretch(_text.rectTransform, 10f);
            _text.textWrappingMode = TextWrappingModes.NoWrap;

            // 대상 위에서 빙글 도는 빛나는 마름모 (폰트에 기호가 없어도 보이도록 도형으로)
            GameObject markerGo = RuntimeMaterials.Primitive(PrimitiveType.Cube, "GuideMarker", transform);
            markerGo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            RuntimeMaterials.Apply(markerGo.GetComponent<Renderer>(), new MaterialPropertyBlock(), markerColor, markerColor * 3f);
            _marker = markerGo.transform;
            _marker.localScale = Vector3.one * markerSize;
            markerGo.SetActive(false);
        }
    }
}
