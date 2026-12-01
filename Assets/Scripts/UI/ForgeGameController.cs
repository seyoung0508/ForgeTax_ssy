using System.Collections;
using System.Collections.Generic;
using Smithy.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace Smithy.UI
{
    /// <summary>
    /// 게임 화면 전체를 코드로 만들고 ForgeRun과 연결한다.
    /// 씬에 직접 배치하지 않아도 ForgeBootstrap이 자동으로 생성한다.
    /// 단축키: Space = 강화, S = 판매, R = 다시 하기(게임 종료 후)
    /// </summary>
    public sealed class ForgeGameController : MonoBehaviour
    {
        const string GameTitle = "나는 대장간에 있겠네";
        const string BestScoreKey = "Smithy.BestScore";
        const int MaxLogLines = 14;

        // 팔레트
        static readonly Color BgColor = new Color32(24, 20, 18, 255);
        static readonly Color PanelColor = new Color32(40, 33, 29, 255);
        static readonly Color PanelInnerColor = new Color32(54, 45, 39, 255);
        static readonly Color TextColor = new Color32(240, 230, 214, 255);
        static readonly Color SubTextColor = new Color32(176, 160, 140, 255);
        static readonly Color GoldColor = new Color32(255, 200, 70, 255);
        static readonly Color ButtonColor = new Color32(196, 98, 45, 255);
        static readonly Color SellButtonColor = new Color32(70, 130, 90, 255);
        static readonly Color NeutralButtonColor = new Color32(90, 78, 70, 255);

        static readonly Color DamageColor = new Color32(220, 80, 70, 255);
        static readonly Color MaintainColor = new Color32(150, 150, 160, 255);
        static readonly Color SuccessColor = new Color32(90, 170, 240, 255);
        static readonly Color GreatColor = new Color32(255, 196, 40, 255);

        ForgeRun _run;
        Font _font;
        long _bestScore;
        readonly List<string> _log = new List<string>();

        // UI 참조
        Text _goldText, _attemptsText, _bestText;
        Text _levelText, _qualityText, _valueText, _resultText;
        RectTransform _swordRoot;
        Image _blade, _bladeTip, _guard, _glow;
        readonly RectTransform[] _chanceSegments = new RectTransform[4];
        readonly Text[] _chanceLabels = new Text[4];
        Button _enhanceButton, _sellButton, _rerollButton;
        Text _enhanceLabel, _sellLabel, _rerollLabel;
        readonly Button[] _shopButtons = new Button[GameBalance.ShopSlots];
        readonly Text[] _shopNames = new Text[GameBalance.ShopSlots];
        readonly Text[] _shopDescs = new Text[GameBalance.ShopSlots];
        readonly Text[] _shopPrices = new Text[GameBalance.ShopSlots];
        Text _relicListText, _logText;
        GameObject _gameOverPanel;
        Text _gameOverText;

        Coroutine _swordAnim;

        void Awake()
        {
            _font = LoadKoreanFont();
            _bestScore = LoadBestScore();
            EnsureEventSystem();
            BuildUI();
            NewRun();
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.spaceKey.wasPressedThisFrame) OnEnhance();
            if (kb.sKey.wasPressedThisFrame) OnSell();
            if (kb.rKey.wasPressedThisFrame && _run.IsOver) NewRun();
#else
            if (Input.GetKeyDown(KeyCode.Space)) OnEnhance();
            if (Input.GetKeyDown(KeyCode.S)) OnSell();
            if (Input.GetKeyDown(KeyCode.R) && _run.IsOver) NewRun();
#endif
        }

        // ───────── 게임 흐름 ─────────

        void NewRun()
        {
            _run = new ForgeRun();
            _log.Clear();
            AddLog("<color=#B0A08C>새 검을 모루 위에 올렸다.</color>");
            _resultText.text = "강화를 시작하세요";
            _resultText.color = SubTextColor;
            _gameOverPanel.SetActive(false);
            Refresh();
        }

        void OnEnhance()
        {
            if (_run == null || !_run.CanEnhance) return;

            EnhanceResult r = _run.Enhance();
            Color c = OutcomeColor(r.Outcome);
            string outcomeName = OutcomeName(r.Outcome);

            _resultText.text = r.Rescued ? "손상 → 유지! (행운의 편자)" : outcomeName + "!";
            _resultText.color = c;

            string q = Mathf.Approximately(r.QualityDelta, 0f) ? "" : string.Format(" 품질 {0:+0;-0}%", r.QualityDelta);
            AddLog(string.Format("<color=#{0}>{1}</color>  +{2} → +{3}  (-{4:N0}G){5}",
                ColorUtility.ToHtmlStringRGB(c), outcomeName, r.LevelBefore, r.LevelAfter, r.Cost, q));

            PlaySwordAnim(r.Outcome);
            Refresh();
            if (_run.IsOver) ShowGameOver();
        }

        void OnSell()
        {
            if (_run == null || !_run.CanSell) return;

            SaleResult s = _run.Sell();
            string interest = s.Interest > 0 ? string.Format(" + 이자 {0:N0}G", s.Interest) : "";
            _resultText.text = string.Format("+{0} 검 판매! {1:N0}G", s.LevelSold, s.Price);
            _resultText.color = GoldColor;
            AddLog(string.Format("<color=#FFC846>판매</color>  +{0} 검 → {1:N0}G{2}", s.LevelSold, s.Price, interest));
            AddLog("<color=#B0A08C>상인이 새 유물을 가져왔다.</color>");

            PlaySwordAnim(null);
            Refresh();
            if (_run.IsOver) ShowGameOver();
        }

        void OnBuy(int slot)
        {
            Relic relic = _run.ShopOffers[slot];
            if (relic == null || !_run.Buy(slot)) return;
            AddLog(string.Format("<color=#C8A0FF>유물 구입</color>  {0} (-{1:N0}G)", relic.Name, relic.Price));
            Refresh();
            if (_run.IsOver) ShowGameOver();
        }

        void OnReroll()
        {
            if (!_run.Reroll()) return;
            AddLog(string.Format("<color=#B0A08C>상점 새로고침 (-{0:N0}G)</color>", GameBalance.RerollCost));
            Refresh();
            if (_run.IsOver) ShowGameOver();
        }

        void ShowGameOver()
        {
            long score = _run.FinalScore;
            bool newBest = score > _bestScore;
            if (newBest)
            {
                _bestScore = score;
                SaveBestScore(score);
            }

            string reason = _run.IsBankrupt
                ? "<color=#DC5046>파산했습니다...</color>\n더 이상 강화할 골드가 없습니다."
                : string.Format("{0}회 강화를 모두 마쳤습니다.", GameBalance.MaxAttempts);

            _gameOverText.text = string.Format(
                "<size=64><b>영업 종료</b></size>\n\n{0}\n\n최종 골드  <color=#FFC846><b>{1:N0}G</b></color>{2}\n" +
                "최고 강화 단계  +{3}\n판매한 검  {4}자루\n보유 유물  {5}개",
                reason, score, newBest ? "  <color=#FFC846>(최고 기록!)</color>" : "",
                _run.HighestLevel, _run.SwordsSold, _run.OwnedRelics.Count);
            _gameOverPanel.SetActive(true);
            Refresh();
        }

        // ───────── 화면 갱신 ─────────

        void Refresh()
        {
            _goldText.text = string.Format("{0:N0} G", _run.Gold);
            _attemptsText.text = string.Format("남은 강화  {0} / {1}", _run.AttemptsLeft, GameBalance.MaxAttempts);
            _bestText.text = string.Format("최고 기록  {0:N0} G", _bestScore);

            _levelText.text = string.Format("+{0} 검", _run.Level);
            _levelText.color = TierColor(_run.Level);
            _qualityText.text = string.Format("품질 {0:+0;-0;0}%   ·   판매 보너스 {1:+0;-0;0}%",
                _run.Quality, (_run.SellMultiplier - 1f) * 100f);
            _valueText.text = _run.Level > 0
                ? string.Format("현재 가치  <color=#FFC846>{0:N0} G</color>", _run.SwordValue)
                : "현재 가치  -  (+0 검은 팔 수 없음)";

            UpdateSwordVisual();
            UpdateChanceBar();

            _enhanceLabel.text = string.Format("강화하기  <size=26>({0:N0}G)</size>", _run.EnhanceCost);
            _enhanceButton.interactable = _run.CanEnhance;
            _sellLabel.text = _run.Level > 0 ? string.Format("판매하기  <size=26>({0:N0}G)</size>", _run.SwordValue) : "판매하기";
            _sellButton.interactable = _run.CanSell;
            _rerollLabel.text = string.Format("새로고침 ({0:N0}G)", GameBalance.RerollCost);
            _rerollButton.interactable = _run.CanReroll;

            for (int i = 0; i < _shopButtons.Length; i++)
            {
                Relic relic = _run.ShopOffers[i];
                if (relic == null)
                {
                    _shopNames[i].text = "(품절)";
                    _shopDescs[i].text = "검을 팔면 새 유물이 들어옵니다";
                    _shopPrices[i].text = "";
                    _shopButtons[i].interactable = false;
                }
                else
                {
                    _shopNames[i].text = relic.Name;
                    _shopDescs[i].text = relic.Description;
                    _shopPrices[i].text = string.Format("{0:N0} G", relic.Price);
                    _shopButtons[i].interactable = _run.CanBuy(i);
                }
            }

            if (_run.OwnedRelics.Count == 0)
            {
                _relicListText.text = "<color=#B0A08C>아직 없음</color>";
            }
            else
            {
                var sb = new System.Text.StringBuilder();
                foreach (Relic r in _run.OwnedRelics)
                    sb.AppendFormat("<b>{0}</b>\n<size=20><color=#B0A08C>{1}</color></size>\n", r.Name, r.Description);
                _relicListText.text = sb.ToString();
            }

            _logText.text = string.Join("\n", _log);
        }

        void UpdateChanceBar()
        {
            OutcomeChances c = _run.CurrentChances;
            float x = 0f;
            for (int i = 0; i < 4; i++)
            {
                float p = c.Get((EnhanceOutcome)i) / 100f;
                _chanceSegments[i].anchorMin = new Vector2(x, 0f);
                _chanceSegments[i].anchorMax = new Vector2(x + p, 1f);
                x += p;
                _chanceLabels[i].text = string.Format("{0} {1:0.#}%", OutcomeName((EnhanceOutcome)i), p * 100f);
            }
        }

        void UpdateSwordVisual()
        {
            Color tier = TierColor(_run.Level);
            Color blade = Color.Lerp(new Color32(200, 205, 215, 255), tier, 0.55f);
            _blade.color = blade;
            _bladeTip.color = blade;
            _guard.color = Color.Lerp(new Color32(150, 120, 70, 255), tier, 0.35f);

            float glow = Mathf.Clamp01(_run.Level / 60f) * 0.55f + Mathf.Clamp01(_run.Quality / 100f) * 0.35f;
            Color g = tier;
            g.a = glow;
            _glow.color = g;
            float size = 260f + _run.Level * 2.5f;
            _glow.rectTransform.sizeDelta = new Vector2(Mathf.Min(size, 520f), Mathf.Min(size * 2.2f, 760f));
        }

        void AddLog(string line)
        {
            _log.Insert(0, line);
            if (_log.Count > MaxLogLines) _log.RemoveAt(_log.Count - 1);
        }

        // ───────── 연출 ─────────

        void PlaySwordAnim(EnhanceOutcome? outcome)
        {
            if (_swordAnim != null) StopCoroutine(_swordAnim);
            _swordRoot.anchoredPosition = Vector2.zero;
            _swordRoot.localScale = Vector3.one;
            _swordRoot.localRotation = Quaternion.identity;
            _swordAnim = StartCoroutine(SwordAnim(outcome));
        }

        IEnumerator SwordAnim(EnhanceOutcome? outcome)
        {
            const float duration = 0.35f;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Clamp01(t / duration);
                if (outcome == null)
                {
                    // 판매: 위로 빠졌다가 새 검이 내려옴
                    _swordRoot.anchoredPosition = new Vector2(0f, k * 120f);
                }
                else if (outcome == EnhanceOutcome.Damage)
                {
                    _swordRoot.anchoredPosition = new Vector2(Mathf.Sin(t * 90f) * 18f * k, 0f);
                    _swordRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 70f) * 4f * k);
                }
                else
                {
                    float punch = outcome == EnhanceOutcome.Great ? 0.25f : outcome == EnhanceOutcome.Success ? 0.12f : 0.05f;
                    _swordRoot.localScale = Vector3.one * (1f + punch * Mathf.Sin(k * Mathf.PI));
                }
                _resultText.rectTransform.localScale = Vector3.one * (1f + 0.25f * k);
                yield return null;
            }
            _swordRoot.anchoredPosition = Vector2.zero;
            _swordRoot.localScale = Vector3.one;
            _swordRoot.localRotation = Quaternion.identity;
            _resultText.rectTransform.localScale = Vector3.one;
            _swordAnim = null;
        }

        // ───────── UI 구성 ─────────

        void BuildUI()
        {
            var canvasGo = new GameObject("ForgeCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform root = (RectTransform)canvasGo.transform;

            Image bg = Panel(root, "Background", BgColor);
            Stretch(bg.rectTransform);

            BuildTopBar(root);
            BuildLeftPanel(root);
            BuildCenter(root);
            BuildShop(root);
            BuildGameOver(root);
        }

        void BuildTopBar(RectTransform root)
        {
            Image bar = Panel(root, "TopBar", PanelColor);
            Place(bar.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -100), Vector2.zero);

            Text title = Label(bar.rectTransform, GameTitle, 40, GoldColor, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            Place(title.rectTransform, new Vector2(0, 0), new Vector2(0.35f, 1), new Vector2(40, 0), Vector2.zero);

            _attemptsText = Label(bar.rectTransform, "", 32, TextColor, TextAnchor.MiddleCenter);
            Place(_attemptsText.rectTransform, new Vector2(0.35f, 0), new Vector2(0.6f, 1), Vector2.zero, Vector2.zero);

            _goldText = Label(bar.rectTransform, "", 40, GoldColor, TextAnchor.MiddleCenter);
            _goldText.fontStyle = FontStyle.Bold;
            Place(_goldText.rectTransform, new Vector2(0.6f, 0), new Vector2(0.8f, 1), Vector2.zero, Vector2.zero);

            _bestText = Label(bar.rectTransform, "", 26, SubTextColor, TextAnchor.MiddleRight);
            Place(_bestText.rectTransform, new Vector2(0.8f, 0), new Vector2(1, 1), Vector2.zero, new Vector2(-40, 0));
        }

        void BuildLeftPanel(RectTransform root)
        {
            Image panel = Panel(root, "LeftPanel", PanelColor);
            Place(panel.rectTransform, new Vector2(0, 0), new Vector2(0.24f, 1), new Vector2(20, 20), new Vector2(-10, -120));
            RectTransform p = panel.rectTransform;

            Text relicTitle = Label(p, "보유 유물", 30, TextColor, TextAnchor.UpperLeft);
            relicTitle.fontStyle = FontStyle.Bold;
            Place(relicTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -60), new Vector2(-24, -16));

            _relicListText = Label(p, "", 22, TextColor, TextAnchor.UpperLeft);
            _relicListText.verticalOverflow = VerticalWrapMode.Truncate;
            Place(_relicListText.rectTransform, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(24, 0), new Vector2(-24, -68));

            Text logTitle = Label(p, "강화 기록", 30, TextColor, TextAnchor.UpperLeft);
            logTitle.fontStyle = FontStyle.Bold;
            Place(logTitle.rectTransform, new Vector2(0, 0.45f), new Vector2(1, 0.45f), new Vector2(24, -50), new Vector2(-24, -6));

            _logText = Label(p, "", 20, TextColor, TextAnchor.UpperLeft);
            _logText.verticalOverflow = VerticalWrapMode.Truncate;
            Place(_logText.rectTransform, new Vector2(0, 0), new Vector2(1, 0.45f), new Vector2(24, 16), new Vector2(-24, -56));
        }

        void BuildCenter(RectTransform root)
        {
            var area = Rect(root, "Center");
            Place(area, new Vector2(0.24f, 0), new Vector2(0.72f, 1), new Vector2(10, 20), new Vector2(-10, -120));

            // 검 그림
            var swordArea = Rect(area, "SwordArea");
            Place(swordArea, new Vector2(0, 0.42f), new Vector2(1, 1), Vector2.zero, Vector2.zero);

            _glow = Panel(swordArea, "Glow", Color.clear);
            _glow.raycastTarget = false;
            _glow.rectTransform.anchorMin = _glow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);

            _swordRoot = Rect(swordArea, "Sword");
            _swordRoot.anchorMin = _swordRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _swordRoot.sizeDelta = Vector2.zero;
            _swordRoot.localRotation = Quaternion.Euler(0, 0, 0);

            _blade = SwordPart(_swordRoot, "Blade", new Vector2(0, 70), new Vector2(54, 300));
            _bladeTip = SwordPart(_swordRoot, "BladeTip", new Vector2(0, 220), new Vector2(38, 38));
            _bladeTip.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            _guard = SwordPart(_swordRoot, "Guard", new Vector2(0, -90), new Vector2(190, 26));
            Image grip = SwordPart(_swordRoot, "Grip", new Vector2(0, -150), new Vector2(30, 100));
            grip.color = new Color32(92, 60, 40, 255);
            Image pommel = SwordPart(_swordRoot, "Pommel", new Vector2(0, -208), new Vector2(46, 46));
            pommel.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            pommel.color = new Color32(170, 140, 80, 255);

            _levelText = Label(swordArea, "", 72, TextColor, TextAnchor.LowerCenter);
            _levelText.fontStyle = FontStyle.Bold;
            Place(_levelText.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, -40), new Vector2(0, 50));

            // 정보
            _qualityText = Label(area, "", 26, SubTextColor, TextAnchor.MiddleCenter);
            Place(_qualityText.rectTransform, new Vector2(0, 0.42f), new Vector2(1, 0.42f), new Vector2(0, -80), new Vector2(0, -44));

            _valueText = Label(area, "", 32, TextColor, TextAnchor.MiddleCenter);
            Place(_valueText.rectTransform, new Vector2(0, 0.42f), new Vector2(1, 0.42f), new Vector2(0, -124), new Vector2(0, -82));

            // 확률 막대
            var bar = Rect(area, "ChanceBar");
            Place(bar, new Vector2(0.05f, 0.42f), new Vector2(0.95f, 0.42f), new Vector2(0, -172), new Vector2(0, -140));
            Image barBg = Panel(bar, "BarBg", PanelInnerColor);
            Stretch(barBg.rectTransform);
            var labels = Rect(area, "ChanceLabels");
            Place(labels, new Vector2(0.05f, 0.42f), new Vector2(0.95f, 0.42f), new Vector2(0, -214), new Vector2(0, -176));
            for (int i = 0; i < 4; i++)
            {
                Image seg = Panel(bar, "Seg" + i, OutcomeColor((EnhanceOutcome)i));
                _chanceSegments[i] = seg.rectTransform;
                seg.rectTransform.offsetMin = seg.rectTransform.offsetMax = Vector2.zero;

                Text l = Label(labels, "", 22, OutcomeColor((EnhanceOutcome)i), TextAnchor.MiddleCenter);
                Place(l.rectTransform, new Vector2(i / 4f, 0), new Vector2((i + 1) / 4f, 1), Vector2.zero, Vector2.zero);
                _chanceLabels[i] = l;
            }

            // 결과 텍스트
            _resultText = Label(area, "", 48, TextColor, TextAnchor.MiddleCenter);
            _resultText.fontStyle = FontStyle.Bold;
            Place(_resultText.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 140), new Vector2(0, 210));

            // 버튼
            _enhanceButton = MakeButton(area, "EnhanceButton", ButtonColor, 38, out _enhanceLabel, OnEnhance);
            Place((RectTransform)_enhanceButton.transform, new Vector2(0.06f, 0), new Vector2(0.56f, 0), new Vector2(0, 10), new Vector2(0, 120));

            _sellButton = MakeButton(area, "SellButton", SellButtonColor, 34, out _sellLabel, OnSell);
            Place((RectTransform)_sellButton.transform, new Vector2(0.59f, 0), new Vector2(0.94f, 0), new Vector2(0, 10), new Vector2(0, 120));

            Text hint = Label(area, "Space: 강화   S: 판매", 18, SubTextColor, TextAnchor.LowerCenter);
            Place(hint.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, -18), new Vector2(0, 6));
        }

        void BuildShop(RectTransform root)
        {
            Image panel = Panel(root, "ShopPanel", PanelColor);
            Place(panel.rectTransform, new Vector2(0.72f, 0), new Vector2(1, 1), new Vector2(10, 20), new Vector2(-20, -120));
            RectTransform p = panel.rectTransform;

            Text title = Label(p, "떠돌이 상인", 30, TextColor, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -60), new Vector2(-24, -16));

            Text sub = Label(p, "검을 팔 때마다 물건이 바뀝니다", 20, SubTextColor, TextAnchor.UpperLeft);
            Place(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -94), new Vector2(-24, -62));

            const float cardH = 200f, gap = 18f, top = 110f;
            for (int i = 0; i < GameBalance.ShopSlots; i++)
            {
                int slot = i;
                Text unused;
                Button card = MakeButton(p, "Relic" + i, PanelInnerColor, 20, out unused, () => OnBuy(slot));
                unused.text = "";
                float y = top + i * (cardH + gap);
                Place((RectTransform)card.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -y - cardH), new Vector2(-20, -y));
                RectTransform c = (RectTransform)card.transform;

                _shopNames[i] = Label(c, "", 30, TextColor, TextAnchor.UpperLeft);
                _shopNames[i].fontStyle = FontStyle.Bold;
                Place(_shopNames[i].rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -56), new Vector2(-20, -14));

                _shopDescs[i] = Label(c, "", 22, SubTextColor, TextAnchor.UpperLeft);
                Place(_shopDescs[i].rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(20, 50), new Vector2(-20, -62));

                _shopPrices[i] = Label(c, "", 28, GoldColor, TextAnchor.LowerRight);
                Place(_shopPrices[i].rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 12), new Vector2(-20, 52));

                _shopButtons[i] = card;
            }

            _rerollButton = MakeButton(p, "RerollButton", NeutralButtonColor, 26, out _rerollLabel, OnReroll);
            Place((RectTransform)_rerollButton.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 20), new Vector2(-20, 90));
        }

        void BuildGameOver(RectTransform root)
        {
            Image dim = Panel(root, "GameOver", new Color(0, 0, 0, 0.78f));
            Stretch(dim.rectTransform);
            _gameOverPanel = dim.gameObject;

            Image box = Panel(dim.rectTransform, "Box", PanelColor);
            box.rectTransform.anchorMin = box.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            box.rectTransform.sizeDelta = new Vector2(820, 640);

            _gameOverText = Label(box.rectTransform, "", 32, TextColor, TextAnchor.UpperCenter);
            Place(_gameOverText.rectTransform, Vector2.zero, Vector2.one, new Vector2(40, 150), new Vector2(-40, -50));

            Text label;
            Button retry = MakeButton(box.rectTransform, "Retry", ButtonColor, 34, out label, NewRun);
            label.text = "다시 하기  <size=22>(R)</size>";
            Place((RectTransform)retry.transform, new Vector2(0.25f, 0), new Vector2(0.75f, 0), new Vector2(0, 40), new Vector2(0, 130));

            _gameOverPanel.SetActive(false);
        }

        // ───────── UI 헬퍼 ─────────

        static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static Image Panel(Transform parent, string name, Color color)
        {
            RectTransform rt = Rect(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        static Image SwordPart(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            Image img = Panel(parent, name, Color.white);
            img.raycastTarget = false;
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = size;
            return img;
        }

        Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor)
        {
            RectTransform rt = Rect(parent, "Text");
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        Button MakeButton(Transform parent, string name, Color color, int fontSize, out Text label, UnityEngine.Events.UnityAction onClick)
        {
            Image img = Panel(parent, name, Color.white);
            Button b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            ColorBlock cb = b.colors;
            cb.normalColor = color;
            cb.highlightedColor = Color.Lerp(color, Color.white, 0.15f);
            cb.pressedColor = Color.Lerp(color, Color.black, 0.2f);
            cb.selectedColor = color;
            cb.disabledColor = Color.Lerp(color, new Color(0.15f, 0.15f, 0.15f, 1f), 0.65f);
            cb.colorMultiplier = 1f;
            b.colors = cb;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(onClick);

            label = Label(img.rectTransform, "", fontSize, TextColor, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            Stretch(label.rectTransform);
            return b;
        }

        static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        static void Stretch(RectTransform rt) => Place(rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // ───────── 기타 ─────────

        static string OutcomeName(EnhanceOutcome o)
        {
            switch (o)
            {
                case EnhanceOutcome.Damage: return "손상";
                case EnhanceOutcome.Maintain: return "유지";
                case EnhanceOutcome.Success: return "성공";
                default: return "대성공";
            }
        }

        static Color OutcomeColor(EnhanceOutcome o)
        {
            switch (o)
            {
                case EnhanceOutcome.Damage: return DamageColor;
                case EnhanceOutcome.Maintain: return MaintainColor;
                case EnhanceOutcome.Success: return SuccessColor;
                default: return GreatColor;
            }
        }

        static Color TierColor(int level)
        {
            if (level >= 100) return new Color32(255, 90, 90, 255);
            if (level >= 70) return new Color32(255, 200, 70, 255);
            if (level >= 45) return new Color32(190, 120, 255, 255);
            if (level >= 25) return new Color32(90, 200, 140, 255);
            if (level >= 10) return new Color32(110, 170, 240, 255);
            return new Color32(225, 225, 230, 255);
        }

        /// <summary>
        /// 한글이 깨지지 않도록 OS에 설치된 한글 폰트를 우선 사용하고, 없으면 Unity 기본 폰트를 쓴다.
        /// </summary>
        static Font LoadKoreanFont()
        {
            string[] candidates = { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "AppleGothic", "NanumGothic", "Noto Sans CJK KR", "Noto Sans KR" };
            var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
            foreach (string name in candidates)
            {
                if (installed.Contains(name))
                    return Font.CreateDynamicFontFromOSFont(name, 32);
            }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        static long LoadBestScore()
        {
            long v;
            return long.TryParse(PlayerPrefs.GetString(BestScoreKey, "0"), out v) ? v : 0;
        }

        static void SaveBestScore(long score)
        {
            PlayerPrefs.SetString(BestScoreKey, score.ToString());
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// 씬에 ForgeGameController가 없으면 자동으로 만들어 준다.
    /// 덕분에 SampleScene을 그대로 열고 Play만 눌러도 게임이 시작된다.
    /// </summary>
    static class ForgeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Object.FindAnyObjectByType<ForgeGameController>() != null) return;
            new GameObject("ForgeGame").AddComponent<ForgeGameController>();
        }
    }
}
