using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Smithy
{
    /// <summary>
    /// 화면 UI 전체를 코드로 만든다 (Canvas, TextMeshPro, 버튼). 빈 오브젝트에 이 컴포넌트만 붙이면 된다.
    /// font에 한글 TMP 폰트 에셋을 꼭 넣을 것 — 3D 글자(자판기, 카드)도 이 폰트를 쓴다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class ForgeHud : MonoBehaviour
    {
        [Tooltip("한글이 들어 있는 TMP Font Asset (예: NotoSansKR SDF)")]
        [SerializeField] TMP_FontAsset font;

        static readonly Color PanelColor = new Color(0.08f, 0.065f, 0.055f, 0.88f);
        static readonly Color TextColor = new Color(0.95f, 0.91f, 0.84f);
        static readonly Color SubColor = new Color(0.72f, 0.66f, 0.58f);
        static readonly Color GoldColor = new Color(1f, 0.8f, 0.3f);
        static readonly Color ButtonColor = new Color(0.75f, 0.38f, 0.16f);
        static readonly Color ButtonAltColor = new Color(0.32f, 0.28f, 0.26f);

        RectTransform _root;
        CanvasGroup _rootGroup;
        TextMeshProUGUI _dayText, _quotaText, _resourceText, _viewText, _relicText, _hintText;
        GameObject _anvilPanel;
        TextMeshProUGUI _anvilTitle, _anvilStats, _anvilChances;
        RectTransform _heatFill, _frenzyFill;
        TextMeshProUGUI _heatLabel, _frenzyLabel;
        TextMeshProUGUI _handText;
        RectTransform _promptRect;
        TextMeshProUGUI _promptText;
        CanvasGroup _toastGroup;
        TextMeshProUGUI _toastText;
        Tween _toastTween;
        TextMeshProUGUI _strikeText;
        GameObject _confirmPanel, _resultPanel, _endPanel;
        TextMeshProUGUI _confirmText, _resultText, _endText;
        GameLoopManager _game;

        void Awake()
        {
            if (font != null) UIFont.Font = font;
            EnsureEventSystem();
            Build();
        }

        void Start()
        {
            _game = GameLoopManager.Instance;
            if (_game == null)
            {
                Debug.LogError("ForgeHud: GameLoopManager가 씬에 없습니다.", this);
                return;
            }
            _game.StateChanged += RefreshStatic;
            _game.PhaseChanged += OnPhaseChanged;
            _game.ToastRaised += ShowToast;
            _game.StrikeHappened += ShowStrike;
            _game.Relics.Triggered += OnRelicTriggered;
            if (_game.Views != null)
            {
                _game.Views.ViewChanged += _ => RefreshStatic();
                _game.Views.TransitionBlocked += () => ShowToast("지금은 다른 구역으로 갈 수 없습니다");
            }
            RefreshStatic();
            OnPhaseChanged(_game.Phase);
            // GameLoopManager가 먼저 시작해서 첫날 알림을 놓쳤으므로 여기서 한 번 보여준다.
            if (_game.Phase != GamePhase.Title) ShowToast($"{_game.Day}일차 — 할당량 {_game.Quota:N0} · 석탄 {_game.Coal}");
        }

        void OnDestroy()
        {
            if (_game == null) return;
            _game.StateChanged -= RefreshStatic;
            _game.PhaseChanged -= OnPhaseChanged;
            _game.ToastRaised -= ShowToast;
            _game.StrikeHappened -= ShowStrike;
            if (_game.Relics != null) _game.Relics.Triggered -= OnRelicTriggered;
        }

        void Update()
        {
            if (_game == null) return;
            RefreshAnvilPanel();
            RefreshHand();
            RefreshPrompt();
        }

        // ───────── 갱신 ─────────

        void RefreshStatic()
        {
            if (_game == null) return;
            DayCycleManager days = _game.Days;
            _dayText.text = $"{days.Day}일차 <size=70%><color=#B8A894>/ {days.TotalDays}</color></size>";

            long total = _game.TributeTotal;
            long quota = _game.Quota;
            string color = total >= quota ? "#8FE38F" : "#FFC24D";
            _quotaText.text = _game.Phase == GamePhase.FinalForge
                ? "<color=#FF9A5A><b>마지막 밤</b></color> — 결전용 검을 상납대에 올리고 종을 치세요"
                : $"상납대 <color={color}><b>{total:N0}</b></color> / 할당량 {quota:N0}";
            _resourceText.text = $"석탄 {_game.Coal}";

            if (_game.Views != null)
            {
                ViewId v = _game.Views.Current;
                string Tab(ViewId id, string label) => id == v ? $"<color=#FFCC4D><b>[{label}]</b></color>" : $"<color=#8A7F72>{label}</color>";
                _viewText.text = $"◀ A   {Tab(ViewId.Shop, "1 자판기")}   {Tab(ViewId.Forge, "2 대장간")}   {Tab(ViewId.Tribute, "3 상납대")}   D ▶";
            }

            var sb = new StringBuilder("<b>유물</b>\n");
            if (_game.Relics.Owned.Count == 0) sb.Append("<color=#8A7F72>없음</color>");
            foreach (RelicData r in _game.Relics.Owned)
            {
                string hex = ColorUtility.ToHtmlStringRGB(r.RarityColor);
                sb.Append($"<color=#{hex}>●</color> {r.displayName}\n<size=75%><color=#B8A894>{r.description}</color></size>\n");
            }
            _relicText.text = sb.ToString();
        }

        void RefreshAnvilPanel()
        {
            AnvilController anvil = _game.Anvil;
            bool show = anvil != null && anvil.Sword != null && _game.Views != null && _game.Views.Current == ViewId.Forge;
            if (_anvilPanel.activeSelf != show) _anvilPanel.SetActive(show);
            if (!show) return;

            SwordObject s = anvil.Sword;
            BalanceConfig cfg = _game.Balance;
            _anvilTitle.text = $"<b>{s.DisplayName}</b>";
            _anvilStats.text = $"가치 <color=#FFCC4D>{_game.ValueOf(s):N0}</color>   품질 {s.Quality * 100f:+0;-0;0}%"
                               + (s.ValueMultiplier > 1.001f ? $"   <color=#FFB84D>×{s.ValueMultiplier:0.##}</color>" : "");

            float heat01 = s.Heat / 100f;
            SetFill(_heatFill, heat01);
            _heatFill.GetComponent<Image>().color = cfg.heatGradient.Evaluate(Mathf.Max(0.3f, heat01));
            _heatLabel.text = $"온도 {s.Heat:0} · {ForgeRules.ZoneName(s.Zone)}";

            if (anvil.InFrenzy)
            {
                SetFill(_frenzyFill, anvil.FrenzyTimeLeft / Mathf.Max(0.01f, anvil.FrenzyDuration));
                _frenzyLabel.text = $"<color=#FF7A3D><b>광열!</b></color> {anvil.FrenzyTimeLeft:0.0}초";
            }
            else
            {
                float req = anvil.FrenzyRequired;
                SetFill(_frenzyFill, req > 0f ? s.FrenzyGauge / req : 0f);
                _frenzyLabel.text = $"광열 게이지 {s.FrenzyGauge:0}/{req:0}";
            }

            OutcomeChances c = anvil.CurrentChances;
            _anvilChances.text =
                $"<color=#{Hex(Outcome.Break)}>파괴 {c.Break:0.0}%</color>  " +
                $"<color=#{Hex(Outcome.Damage)}>손상 {c.Damage:0.0}%</color>  " +
                $"<color=#{Hex(Outcome.Hold)}>유지 {c.Hold:0.0}%</color>\n" +
                $"<color=#{Hex(Outcome.Success)}>성공 {c.Success:0.0}%</color>  " +
                $"<color=#{Hex(Outcome.Great)}>대성공 {c.Great:0.0}%</color>";
        }

        void RefreshHand()
        {
            PlayerInteraction p = _game.Player;
            SwordObject s = p != null ? p.Held : null;
            if (s == null)
            {
                _handText.text = "";
                return;
            }
            string state = s.IsFinished ? "<color=#8FE38F>완성</color>" : $"온도 {s.Heat:0}";
            _handText.text = $"손: <b>{s.DisplayName}</b> · {state} · 가치 {_game.ValueOf(s):N0}";
        }

        void RefreshPrompt()
        {
            PlayerInteraction p = _game.Player;
            string prompt = p != null && !_game.InputLocked ? p.CurrentPrompt : null;
            if (string.IsNullOrEmpty(prompt))
            {
                if (_promptRect.gameObject.activeSelf) _promptRect.gameObject.SetActive(false);
                return;
            }
            if (!_promptRect.gameObject.activeSelf) _promptRect.gameObject.SetActive(true);
            _promptText.text = prompt;
            _promptText.color = p.CurrentCanInteract ? TextColor : SubColor;

            // 커서 오른쪽 아래에 따라다닌다
            var canvasRect = _root;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, GameInput.PointerPosition, null, out Vector2 local);
            Vector2 size = _promptText.GetPreferredValues(prompt, 520f, 0f);
            _promptRect.sizeDelta = new Vector2(Mathf.Min(size.x, 520f) + 24f, size.y + 16f);
            Vector2 pos = local + new Vector2(24f, -20f);
            Vector2 half = canvasRect.rect.size * 0.5f;
            pos.x = Mathf.Min(pos.x, half.x - _promptRect.sizeDelta.x - 8f);
            pos.y = Mathf.Max(pos.y, -half.y + _promptRect.sizeDelta.y + 8f);
            _promptRect.anchoredPosition = pos;
        }

        void OnPhaseChanged(GamePhase phase)
        {
            // 결전과 엔딩은 EndgameUI가 화면을 맡는다
            bool endgameScreen = phase == GamePhase.Duel || phase == GamePhase.Ending || phase == GamePhase.Title;
            _rootGroup.alpha = endgameScreen ? 0f : 1f;
            _rootGroup.blocksRaycasts = !endgameScreen;

            _confirmPanel.SetActive(phase == GamePhase.SettlementConfirm);
            _resultPanel.SetActive(phase == GamePhase.SettlementResult);
            _endPanel.SetActive(phase == GamePhase.GameOver || phase == GamePhase.Victory);

            DayCycleManager days = _game.Days;
            switch (phase)
            {
                case GamePhase.SettlementConfirm:
                {
                    long total = _game.TributeTotal, quota = _game.Quota;
                    int count = _game.Tribute.Altar != null ? _game.Tribute.Altar.Count : 0;
                    string verdict = total >= quota
                        ? "<color=#8FE38F>할당량을 채웠습니다.</color>"
                        : $"<color=#FF7A6A>{quota - total:N0} 부족합니다. 이대로 정산하면 게임 오버입니다.</color>";
                    _confirmText.text =
                        $"<size=130%><b>{days.Day}일차 정산</b></size>\n\n" +
                        $"상납대의 검 {count}자루 · 합계 <b>{total:N0}</b>\n할당량 {quota:N0}\n\n{verdict}\n\n" +
                        "<size=80%><color=#B8A894>상납대의 검은 모두 징세관이 가져갑니다.</color></size>";
                    PopIn(_confirmPanel);
                    break;
                }
                case GamePhase.SettlementResult:
                {
                    SettlementResult r = _game.Tribute.LastResult;
                    long next = days.QuotaOf(r.Day + 1);
                    _resultText.text =
                        $"<size=130%><b>{r.Day}일차 통과</b></size>\n\n" +
                        $"상납 {r.Total:N0} / {r.Quota:N0}\n" +
                        (r.BonusCoal > 0 ? $"<color=#FFCC4D>초과 상납 보상: 내일 석탄 +{r.BonusCoal}</color>\n" : "") +
                        $"\n내일 할당량 <b>{next:N0}</b>";
                    PopIn(_resultPanel);
                    break;
                }
                case GamePhase.GameOver:
                {
                    SettlementResult r = _game.Tribute.LastResult;
                    _endText.text =
                        "<size=150%><color=#FF6A5A><b>패배</b></color></size>\n\n" +
                        $"{r.Day}일차 상납 {r.Total:N0} / 할당량 {r.Quota:N0}\n\n" +
                        "할당량을 채우지 못했다.\n징세관이 손짓하자 병사들이 대장간 문을 연다.\n\n" +
                        "<size=80%><color=#B8A894>R 또는 Enter: 처음부터</color></size>";
                    PopIn(_endPanel);
                    break;
                }
                case GamePhase.Victory:
                {
                    SettlementResult r = _game.Tribute.LastResult;
                    _endText.text =
                        "<size=150%><color=#FFCC4D><b>계약 완수</b></color></size>\n\n" +
                        $"{r.Day}일을 모두 버텼다. 마지막 상납 {r.Total:N0} / {r.Quota:N0}\n\n" +
                        "<size=80%><color=#B8A894>영주와의 결전은 다음 단계에서 구현합니다.\nR 또는 Enter: 처음부터</color></size>";
                    PopIn(_endPanel);
                    break;
                }
            }
            RefreshStatic();
        }

        // ───────── 알림 ─────────

        void ShowToast(string message)
        {
            _toastText.text = message;
            _toastTween?.Kill();
            _toastGroup.alpha = 1f;
            _toastText.rectTransform.localScale = Vector3.one;
            Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            s.Append(_toastText.rectTransform.DOPunchScale(Vector3.one * 0.08f, 0.25f, 6, 0.5f));
            s.AppendInterval(2.2f);
            s.Append(DOTween.To(() => _toastGroup.alpha, a => _toastGroup.alpha = a, 0f, 0.5f));
            _toastTween = s;
        }

        void OnRelicTriggered(RelicData relic, string message)
        {
            string hex = ColorUtility.ToHtmlStringRGB(relic.RarityColor);
            ShowToast($"<color=#{hex}>[{relic.displayName}]</color> {message}");
        }

        void ShowStrike(StrikeResult r)
        {
            string text = ForgeRules.NameOf(r.Outcome) + "!";
            if (r.Converted) text += " <size=60%>(유물)</size>";
            if (r.Outcome != Outcome.Break) text += $"\n<size=55%>+{r.LevelBefore} → +{r.LevelAfter}</size>";
            if (r.TierChanged && r.LevelAfter > r.LevelBefore) text += $"\n<size=55%><color=#FFCC4D>{r.TierName}(으)로 진화!</color></size>";
            if (r.FrenzyStarted) text += "\n<size=60%><color=#FF7A3D>광열 발동!</color></size>";

            _strikeText.text = text;
            _strikeText.color = ForgeRules.ColorOf(r.Outcome);
            RectTransform rt = _strikeText.rectTransform;
            rt.DOKill(true);
            rt.localScale = Vector3.one;
            float punch = r.Outcome == Outcome.Great || r.Outcome == Outcome.Break ? 0.5f : 0.2f;
            rt.DOPunchScale(Vector3.one * punch, 0.35f, 6, 0.5f).SetUpdate(true).SetLink(gameObject);

            CanvasGroup g = _strikeText.GetComponent<CanvasGroup>();
            g.DOKill();
            g.alpha = 1f;
            DOTween.To(() => g.alpha, a => g.alpha = a, 0f, 0.4f).SetDelay(r.InFrenzy ? 0.3f : 0.9f).SetUpdate(true).SetTarget(g);
        }

        static void PopIn(GameObject panel)
        {
            RectTransform rt = (RectTransform)panel.transform;
            rt.DOKill(true);
            rt.localScale = Vector3.one * 0.85f;
            rt.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
        }

        static string Hex(Outcome o) => ColorUtility.ToHtmlStringRGB(ForgeRules.ColorOf(o));

        static void SetFill(RectTransform fill, float t)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(t), 1f);
        }

        // ───────── 구성 ─────────

        void Build()
        {
            var canvasGo = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _root = (RectTransform)canvasGo.transform;
            _rootGroup = canvasGo.AddComponent<CanvasGroup>();

            // 왼쪽 위: 일차, 할당량, 석탄
            RectTransform info = Panel(_root, "Info", new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(560, 150), new Vector2(0, 1));
            _dayText = Text(info, 44, TextAlignmentOptions.TopLeft, new Vector2(20, -12), new Vector2(-20, -60));
            _quotaText = Text(info, 28, TextAlignmentOptions.TopLeft, new Vector2(20, -70), new Vector2(-20, -104));
            _resourceText = Text(info, 26, TextAlignmentOptions.TopLeft, new Vector2(20, -108), new Vector2(-20, -142));
            _resourceText.color = SubColor;

            // 위 가운데: 구역 탭
            _viewText = Text(_root, 26, TextAlignmentOptions.Top, Vector2.zero, Vector2.zero);
            Place(_viewText.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(900, 40), new Vector2(0.5f, 1));

            // 오른쪽 위: 유물 목록
            RectTransform relics = Panel(_root, "Relics", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(380, 520), new Vector2(1, 1));
            _relicText = Text(relics, 24, TextAlignmentOptions.TopLeft, new Vector2(18, -14), new Vector2(-18, -506));
            _relicText.overflowMode = TextOverflowModes.Ellipsis;

            // 오른쪽 아래: 모루 위 검 정보
            RectTransform anvil = Panel(_root, "AnvilPanel", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 120), new Vector2(560, 300), new Vector2(1, 0));
            _anvilPanel = anvil.gameObject;
            _anvilTitle = Text(anvil, 34, TextAlignmentOptions.TopLeft, new Vector2(20, -12), new Vector2(-20, -56));
            _anvilStats = Text(anvil, 24, TextAlignmentOptions.TopLeft, new Vector2(20, -58), new Vector2(-20, -90));
            _heatFill = Bar(anvil, -100, out _heatLabel);
            _frenzyFill = Bar(anvil, -150, out _frenzyLabel);
            _frenzyFill.GetComponent<Image>().color = new Color(1f, 0.45f, 0.2f);
            _anvilChances = Text(anvil, 24, TextAlignmentOptions.TopLeft, new Vector2(20, -200), new Vector2(-20, -290));

            // 아래 가운데: 손에 든 검, 조작 안내
            _handText = Text(_root, 26, TextAlignmentOptions.Bottom, Vector2.zero, Vector2.zero);
            Place(_handText.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 64), new Vector2(1000, 40), new Vector2(0.5f, 0));
            _hintText = Text(_root, 20, TextAlignmentOptions.Bottom, Vector2.zero, Vector2.zero);
            Place(_hintText.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(1400, 32), new Vector2(0.5f, 0));
            _hintText.color = SubColor;
            _hintText.text = "A / D 또는 1·2·3: 구역 전환    좌클릭: 상호작용 (광열 중 누르고 있으면 연타)    우클릭: 모루 위 검 집기";

            // 가운데: 타격 판정 글자
            _strikeText = Text(_root, 84, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);
            Place(_strikeText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(900, 260), new Vector2(0.5f, 0.5f));
            _strikeText.fontStyle = FontStyles.Bold;
            _strikeText.gameObject.AddComponent<CanvasGroup>().alpha = 0f;

            // 위쪽: 알림
            _toastText = Text(_root, 30, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);
            Place(_toastText.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(1200, 90), new Vector2(0.5f, 1));
            _toastGroup = _toastText.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;

            // 커서 안내 문구
            _promptRect = Panel(_root, "Prompt", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 60), new Vector2(0, 1));
            _promptText = Text(_promptRect, 24, TextAlignmentOptions.TopLeft, new Vector2(12, -8), new Vector2(-12, 0));
            _promptRect.GetComponent<Image>().raycastTarget = false;
            _promptRect.gameObject.SetActive(false);

            // 정산 확인 / 결과 / 종료 창
            _confirmPanel = Dialog("SettlementConfirm", out _confirmText,
                ("정산하기 (Enter)", ButtonColor, () => _game.Tribute.ConfirmSettlement()),
                ("취소 (Esc)", ButtonAltColor, () => _game.Tribute.CancelSettlement()));
            _resultPanel = Dialog("SettlementResult", out _resultText,
                ("다음 날 (Enter)", ButtonColor, () => _game.Days.ProceedToNextDay()));
            _endPanel = Dialog("End", out _endText,
                ("처음부터 (R)", ButtonColor, () => _game.RestartRun()));
        }

        GameObject Dialog(string name, out TextMeshProUGUI body, params (string label, Color color, UnityEngine.Events.UnityAction action)[] buttons)
        {
            // 화면 전체를 어둡게 덮는 막 + 가운데 상자
            RectTransform dim = Panel(_root, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            dim.offsetMin = dim.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            RectTransform box = Panel(dim, "Box", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 520), new Vector2(0.5f, 0.5f));
            body = Text(box, 30, TextAlignmentOptions.Top, new Vector2(40, -40), new Vector2(-40, -400));

            float width = 300f, gap = 24f;
            float totalWidth = buttons.Length * width + (buttons.Length - 1) * gap;
            for (int i = 0; i < buttons.Length; i++)
            {
                float x = -totalWidth / 2f + width / 2f + i * (width + gap);
                MakeButton(box, buttons[i].label, buttons[i].color, buttons[i].action, new Vector2(x, 40), new Vector2(width, 70));
            }
            dim.gameObject.SetActive(false);
            return dim.gameObject;
        }

        RectTransform Bar(RectTransform parent, float y, out TextMeshProUGUI label)
        {
            RectTransform bg = Panel(parent, "Bar", new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, y), new Vector2(300, 30), new Vector2(0, 1));
            bg.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.08f);
            RectTransform fill = Panel(bg, "Fill", Vector2.zero, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero, new Vector2(0, 0.5f));
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            label = Text(parent, 22, TextAlignmentOptions.Left, Vector2.zero, Vector2.zero);
            Place(label.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(336, y), new Vector2(220, 30), new Vector2(0, 1));
            return fill;
        }

        Button MakeButton(RectTransform parent, string label, Color color, UnityEngine.Events.UnityAction onClick, Vector2 pos, Vector2 size)
        {
            RectTransform rt = Panel(parent, "Button", new Vector2(0.5f, 0), new Vector2(0.5f, 0), pos, size, new Vector2(0.5f, 0));
            Image img = rt.GetComponent<Image>();
            img.color = Color.white;
            var button = rt.gameObject.AddComponent<Button>();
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
            TextMeshProUGUI t = Text(rt, 28, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);
            t.text = label;
            t.fontStyle = FontStyles.Bold;
            return button;
        }

        RectTransform Panel(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Place(rt, anchorMin, anchorMax, pos, size, pivot);
            go.GetComponent<Image>().color = PanelColor;
            return rt;
        }

        /// <summary>
        /// 부모 안의 텍스트 영역.
        /// bottomRight.y == 0 : 부모를 채움 (왼쪽 topLeft.x, 위 −topLeft.y, 오른쪽 −bottomRight.x 여백, 아래 여백 0)
        /// bottomRight.y != 0 : 부모 윗변 기준 띠 (위 topLeft.y ~ 아래 bottomRight.y, 둘 다 음수)
        /// </summary>
        TextMeshProUGUI Text(RectTransform parent, float size, TextAlignmentOptions align, Vector2 topLeft, Vector2 bottomRight)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            // topLeft = (왼쪽 여백, -위 여백), bottomRight = (-오른쪽 여백, -아래쪽 경계까지의 거리)
            rt.offsetMin = new Vector2(topLeft.x, 0f);
            rt.offsetMax = new Vector2(bottomRight.x, topLeft.y);
            if (bottomRight.y != 0f)
            {
                // 위에서부터 고정 높이 영역: 위 = topLeft.y, 아래 = bottomRight.y (둘 다 위 기준 음수)
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.offsetMin = new Vector2(topLeft.x, bottomRight.y);
                rt.offsetMax = new Vector2(bottomRight.x, topLeft.y);
            }
            var t = go.AddComponent<TextMeshProUGUI>();
            UIFont.ApplyTo(t);
            t.fontSize = size;
            t.color = TextColor;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
    }
}
