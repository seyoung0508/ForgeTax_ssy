using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Smithy
{
    /// <summary>
    /// ESC 일시정지 메뉴: 계속하기, 전체 볼륨, 효과음 볼륨, 행동 가이드 켜기/끄기, 조작법, 타이틀로, 게임 종료.
    /// 볼륨과 가이드 설정은 PlayerPrefs에 저장된다. 씬에 없으면 GameLoopManager가 자동으로 붙인다.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        const string MasterKey = "Smithy.MasterVolume";
        const string SfxKey = "Smithy.SfxVolume";

        RectTransform _root;
        CanvasGroup _group;
        RectTransform _box;
        GameObject _controls;
        TextMeshProUGUI _guideLabel;
        Slider _master, _sfx;

        GameLoopManager Game => GameLoopManager.Instance;

        public bool IsOpen => _group != null && _group.gameObject.activeSelf;

        void Awake() => Build();

        void Start()
        {
            // 저장된 볼륨 적용
            float master = PlayerPrefs.GetFloat(MasterKey, 1f);
            float sfx = PlayerPrefs.GetFloat(SfxKey, 0.8f);
            AudioListener.volume = master;
            if (AudioManager.Instance != null) AudioManager.Instance.SfxVolume = sfx;
            _master.SetValueWithoutNotify(master);
            _sfx.SetValueWithoutNotify(sfx);
            RefreshGuideLabel();
        }

        void Update()
        {
            if (Game == null || !GameInput.Cancel) return;
            if (IsOpen)
            {
                if (_controls.activeSelf) _controls.SetActive(false);
                else Close();
            }
            else if (CanPause(Game.Phase))
            {
                Open();
            }
        }

        /// <summary>
        /// 일시정지할 수 있는 단계. 타이틀·엔딩은 자기 메뉴가 있고, 정산 확인 창에서는 ESC가 '취소'라서 제외.
        /// </summary>
        static bool CanPause(GamePhase phase)
        {
            switch (phase)
            {
                case GamePhase.Work:
                case GamePhase.FinalForge:
                case GamePhase.Duel:
                case GamePhase.Settling:
                case GamePhase.SettlementResult:
                case GamePhase.GameOver:
                case GamePhase.Victory:
                    return true;
                default:
                    return false;
            }
        }

        public void Open()
        {
            Game.SetPaused(true);
            _group.gameObject.SetActive(true);
            _controls.SetActive(false);
            _group.DOKill();
            _group.alpha = 0f;
            DOTween.To(() => _group.alpha, a => _group.alpha = a, 1f, 0.2f).SetUpdate(true).SetTarget(_group);
            _box.DOKill();
            _box.localScale = Vector3.one * 0.9f;
            _box.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
            RefreshGuideLabel();
        }

        public void Close()
        {
            Game.SetPaused(false);
            _group.DOKill();
            DOTween.To(() => _group.alpha, a => _group.alpha = a, 0f, 0.15f).SetUpdate(true).SetTarget(_group)
                .OnComplete(() => _group.gameObject.SetActive(false));
        }

        void ToTitle()
        {
            _group.gameObject.SetActive(false);
            Game.ShowTitle();
        }

        void ToggleGuide()
        {
            TutorialGuide.Enabled = !TutorialGuide.Enabled;
            RefreshGuideLabel();
        }

        void RefreshGuideLabel()
        {
            if (_guideLabel != null) _guideLabel.text = TutorialGuide.Enabled ? "행동 가이드: 켜짐" : "행동 가이드: 꺼짐";
        }

        // ───────── 구성 ─────────

        void Build()
        {
            _root = UIBuilder.Canvas(transform, "Pause Canvas", 50);
            Image dim = UIBuilder.Image(_root, "Dim", new Color(0f, 0f, 0f, 0.6f), raycast: true);
            UIBuilder.Stretch(dim.rectTransform);
            _group = dim.gameObject.AddComponent<CanvasGroup>();

            Image box = UIBuilder.Image(dim.transform, "Box", UIBuilder.PanelColor, raycast: true);
            _box = box.rectTransform;
            _box.anchorMin = _box.anchorMax = _box.pivot = new Vector2(0.5f, 0.5f);
            _box.sizeDelta = new Vector2(640, 860);

            TextMeshProUGUI head = UIBuilder.Text(_box, "Title", 54, TextAlignmentOptions.Top, new Color(1f, 0.8f, 0.4f));
            Row(head.rectTransform, 40, 70);
            head.text = "일시정지";
            head.fontStyle = FontStyles.Bold;

            float y = 140;
            Button resume = UIBuilder.Button(_box, "계속하기 (ESC)", new Color(0.78f, 0.38f, 0.15f), Close);
            Row((RectTransform)resume.transform, y, 76, 80); y += 110;

            _master = LabeledSlider("전체 볼륨", ref y, v =>
            {
                AudioListener.volume = v;
                PlayerPrefs.SetFloat(MasterKey, v);
            });
            _sfx = LabeledSlider("효과음", ref y, v =>
            {
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.SfxVolume = v;
                    // 바꾸는 즉시 소리로 확인 (일시정지 중이라 리스너를 잠깐 깨운다)
                    AudioListener.pause = false;
                    AudioManager.Instance.PlayHammer(new StrikeResult { Outcome = Outcome.Success, LevelAfter = 10, Combo = 1 });
                    DOVirtual.DelayedCall(0.4f, () => { if (Game != null && Game.IsPaused) AudioListener.pause = true; }, true);
                }
                PlayerPrefs.SetFloat(SfxKey, v);
            });
            y += 10;

            Button guide = UIBuilder.Button(_box, "행동 가이드", new Color(0.25f, 0.21f, 0.19f), ToggleGuide);
            Row((RectTransform)guide.transform, y, 70, 80); y += 90;
            _guideLabel = guide.GetComponentInChildren<TextMeshProUGUI>();

            Button controls = UIBuilder.Button(_box, "조작법 안내", new Color(0.25f, 0.21f, 0.19f), () => _controls.SetActive(true));
            Row((RectTransform)controls.transform, y, 70, 80); y += 90;

            Button title = UIBuilder.Button(_box, "타이틀로", new Color(0.25f, 0.21f, 0.19f), ToTitle);
            Row((RectTransform)title.transform, y, 70, 80); y += 90;

            Button quit = UIBuilder.Button(_box, "게임 종료", new Color(0.45f, 0.14f, 0.12f), GameLoopManager.QuitGame);
            Row((RectTransform)quit.transform, y, 70, 80);

            _controls = TitleMenu.BuildControlsPanel(_root, () => _controls.SetActive(false));
            dim.gameObject.SetActive(false);
        }

        Slider LabeledSlider(string label, ref float y, UnityEngine.Events.UnityAction<float> onChange)
        {
            TextMeshProUGUI t = UIBuilder.Text(_box, label, 28, TextAlignmentOptions.Left, UIBuilder.TextColor);
            Row(t.rectTransform, y, 40, 80);
            t.text = label;
            y += 42;
            Slider s = UIBuilder.Slider(_box, 1f, onChange);
            Row((RectTransform)s.transform, y, 40, 80);
            y += 64;
            return s;
        }

        /// <summary>상자 위에서 y만큼 내려온 가로 줄.</summary>
        static void Row(RectTransform rt, float y, float height, float sideMargin = 40f)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            rt.sizeDelta = new Vector2(-sideMargin * 2f, height);
        }
    }
}
