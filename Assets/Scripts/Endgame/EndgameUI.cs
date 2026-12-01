using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Smithy
{
    /// <summary>결전·엔딩 화면 (코드로 생성). EndgameManager가 만들고 조작한다.</summary>
    public sealed class EndgameUI : MonoBehaviour
    {
        static readonly Color LordRed = new Color(0.85f, 0.18f, 0.14f);
        static readonly Color HeartOn = new Color(0.95f, 0.3f, 0.3f);
        static readonly Color HeartOff = new Color(0.3f, 0.25f, 0.25f);

        RectTransform _root;
        CanvasGroup _duelGroup;
        TextMeshProUGUI _lordName, _lordHpText, _swordName, _log, _hint;
        RectTransform _lordHpFill;
        RectTransform _heartRow;
        readonly List<Image> _hearts = new List<Image>();
        Image _flash;
        CanvasGroup _bannerGroup;
        TextMeshProUGUI _bannerTitle, _bannerSub;
        GameObject _ending;
        TextMeshProUGUI _endTitle, _endSub, _endStats, _credits;
        RectTransform _creditsContent;
        Tween _creditsTween;
        Action _onRestart;

        public static EndgameUI Create(Transform parent)
        {
            var go = new GameObject("EndgameUI");
            go.transform.SetParent(parent, false);
            var ui = go.AddComponent<EndgameUI>();
            ui.Build();
            return ui;
        }

        void Build()
        {
            _root = UIBuilder.Canvas(transform, "Endgame Canvas", 30);

            // 화면 번쩍임 (빨강 = 피격, 하양 = 승리)
            _flash = UIBuilder.Image(_root, "Flash", new Color(1f, 1f, 1f, 0f));
            UIBuilder.Stretch(_flash.rectTransform);

            // ── 결전 패널 ──
            RectTransform duel = UIBuilder.Rect(_root, "Duel", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UIBuilder.Stretch(duel);
            _duelGroup = duel.gameObject.AddComponent<CanvasGroup>();
            _duelGroup.blocksRaycasts = false;

            RectTransform top = UIBuilder.Rect(duel, "LordBar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(1100, 110));
            _lordName = UIBuilder.Text(top, "Name", 38, TextAlignmentOptions.Top, UIBuilder.TextColor);
            UIBuilder.Stretch(_lordName.rectTransform);
            _lordName.fontStyle = FontStyles.Bold;
            Image barBg = UIBuilder.Image(top, "HpBg", new Color(0f, 0f, 0f, 0.6f));
            RectTransform bg = barBg.rectTransform;
            bg.anchorMin = new Vector2(0f, 0f); bg.anchorMax = new Vector2(1f, 0f); bg.pivot = new Vector2(0.5f, 0f);
            bg.anchoredPosition = new Vector2(0f, 8f); bg.sizeDelta = new Vector2(0f, 34f);
            Image fill = UIBuilder.Image(bg, "HpFill", LordRed);
            _lordHpFill = fill.rectTransform;
            _lordHpFill.anchorMin = Vector2.zero; _lordHpFill.anchorMax = Vector2.one; _lordHpFill.pivot = new Vector2(0f, 0.5f);
            _lordHpFill.offsetMin = _lordHpFill.offsetMax = Vector2.zero;
            _lordHpText = UIBuilder.Text(bg, "HpText", 24, TextAlignmentOptions.Center, Color.white);
            UIBuilder.Stretch(_lordHpText.rectTransform);

            RectTransform player = UIBuilder.Rect(duel, "Player", Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(40, 40), new Vector2(700, 120));
            _swordName = UIBuilder.Text(player, "Sword", 32, TextAlignmentOptions.TopLeft, UIBuilder.TextColor);
            UIBuilder.Stretch(_swordName.rectTransform);
            _heartRow = UIBuilder.Rect(player, "Hearts", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(400, 40));

            _log = UIBuilder.Text(duel, "Log", 30, TextAlignmentOptions.Bottom, UIBuilder.TextColor);
            RectTransform logRt = _log.rectTransform;
            logRt.anchorMin = logRt.anchorMax = new Vector2(0.5f, 0f); logRt.pivot = new Vector2(0.5f, 0f);
            logRt.anchoredPosition = new Vector2(0, 150); logRt.sizeDelta = new Vector2(1300, 140);

            _hint = UIBuilder.Text(duel, "Hint", 22, TextAlignmentOptions.Bottom, UIBuilder.SubColor);
            RectTransform hintRt = _hint.rectTransform;
            hintRt.anchorMin = hintRt.anchorMax = new Vector2(0.5f, 0f); hintRt.pivot = new Vector2(0.5f, 0f);
            hintRt.anchoredPosition = new Vector2(0, 40); hintRt.sizeDelta = new Vector2(900, 40);
            _hint.text = "클릭 또는 Enter: 빨리 감기";

            // ── 배너 ──
            RectTransform banner = UIBuilder.Rect(_root, "Banner", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1400, 260));
            _bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            _bannerGroup.blocksRaycasts = false;
            _bannerTitle = UIBuilder.Text(banner, "Title", 96, TextAlignmentOptions.Center, new Color(1f, 0.8f, 0.35f));
            _bannerTitle.rectTransform.anchorMin = new Vector2(0, 0.4f); _bannerTitle.rectTransform.anchorMax = Vector2.one;
            _bannerTitle.rectTransform.offsetMin = _bannerTitle.rectTransform.offsetMax = Vector2.zero;
            _bannerTitle.fontStyle = FontStyles.Bold;
            _bannerSub = UIBuilder.Text(banner, "Sub", 36, TextAlignmentOptions.Top, UIBuilder.TextColor);
            _bannerSub.rectTransform.anchorMin = Vector2.zero; _bannerSub.rectTransform.anchorMax = new Vector2(1, 0.4f);
            _bannerSub.rectTransform.offsetMin = _bannerSub.rectTransform.offsetMax = Vector2.zero;

            // ── 엔딩 ──
            Image dim = UIBuilder.Image(_root, "Ending", new Color(0f, 0f, 0f, 0.85f), raycast: true);
            UIBuilder.Stretch(dim.rectTransform);
            _ending = dim.gameObject;
            _endTitle = UIBuilder.Text(dim.transform, "Title", 84, TextAlignmentOptions.Top, new Color(1f, 0.8f, 0.35f));
            Band(_endTitle.rectTransform, -90, 120);
            _endTitle.fontStyle = FontStyles.Bold;
            _endSub = UIBuilder.Text(dim.transform, "Sub", 34, TextAlignmentOptions.Top, UIBuilder.TextColor);
            Band(_endSub.rectTransform, -215, 110);
            _endStats = UIBuilder.Text(dim.transform, "Stats", 28, TextAlignmentOptions.Top, UIBuilder.SubColor);
            Band(_endStats.rectTransform, -330, 170);

            // 크레딧: 마스크 안에서 위로 흘러간다
            RectTransform viewport = UIBuilder.Rect(dim.transform, "CreditsViewport", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 170), new Vector2(900, 360));
            viewport.gameObject.AddComponent<RectMask2D>();
            _creditsContent = UIBuilder.Rect(viewport, "Content", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(900, 1200));
            _credits = UIBuilder.Text(_creditsContent, "Credits", 28, TextAlignmentOptions.Top, UIBuilder.TextColor);
            UIBuilder.Stretch(_credits.rectTransform);

            Button restart = UIBuilder.Button(dim.transform, "처음부터 (R)", new Color(0.75f, 0.38f, 0.16f), () => _onRestart?.Invoke());
            RectTransform br = (RectTransform)restart.transform;
            br.anchorMin = br.anchorMax = new Vector2(0.5f, 0f); br.pivot = new Vector2(0.5f, 0f);
            br.anchoredPosition = new Vector2(0, 60); br.sizeDelta = new Vector2(340, 80);

            HideAll();
        }

        static void Band(RectTransform rt, float top, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, top);
            rt.sizeDelta = new Vector2(-200f, height);
        }

        // ───────── 조작 ─────────

        public void HideAll()
        {
            _creditsTween?.Kill();
            _duelGroup.alpha = 0f;
            _bannerGroup.alpha = 0f;
            _flash.color = new Color(1f, 1f, 1f, 0f);
            _ending.SetActive(false);
        }

        public void ShowDuel(string lordName, string swordName, long lordHp, int hearts, int maxHearts)
        {
            _lordName.text = lordName;
            _swordName.text = $"<b>{swordName}</b>";
            BuildHearts(maxHearts);
            SetHearts(hearts);
            SetLordHp(lordHp, lordHp, instant: true);
            _log.text = "";
            DOTween.To(() => _duelGroup.alpha, a => _duelGroup.alpha = a, 1f, 0.5f).SetUpdate(true).SetLink(gameObject);
        }

        public void HideDuel()
        {
            DOTween.To(() => _duelGroup.alpha, a => _duelGroup.alpha = a, 0f, 0.4f).SetUpdate(true).SetLink(gameObject);
        }

        void BuildHearts(int count)
        {
            foreach (Image h in _hearts) if (h != null) Destroy(h.gameObject);
            _hearts.Clear();
            for (int i = 0; i < count; i++)
            {
                Image h = UIBuilder.Image(_heartRow, $"Heart{i}", HeartOn);
                RectTransform rt = h.rectTransform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = Vector2.zero;
                rt.anchoredPosition = new Vector2(i * 46f, 0f);
                rt.sizeDelta = new Vector2(36f, 36f);
                rt.localRotation = Quaternion.Euler(0f, 0f, 45f); // 마름모 모양
                _hearts.Add(h);
            }
        }

        public void SetHearts(int hearts)
        {
            for (int i = 0; i < _hearts.Count; i++)
            {
                bool on = i < hearts;
                Image h = _hearts[i];
                if (!on && h.color != HeartOff)
                {
                    h.rectTransform.DOPunchScale(Vector3.one * 0.6f, 0.4f, 6, 0.5f).SetUpdate(true).SetLink(h.gameObject);
                }
                h.color = on ? HeartOn : HeartOff;
            }
        }

        public void SetLordHp(long hp, long max, bool instant = false)
        {
            float t = max > 0 ? Mathf.Clamp01(hp / (float)max) : 0f;
            _lordHpText.text = $"{Math.Max(0, hp):N0} / {max:N0}";
            _lordHpFill.DOKill();
            Vector2 target = new Vector2(t, 1f);
            if (instant) _lordHpFill.anchorMax = target;
            else DOTween.To(() => _lordHpFill.anchorMax, v => _lordHpFill.anchorMax = v, target, 0.35f).SetEase(Ease.OutCubic).SetUpdate(true).SetTarget(_lordHpFill);
        }

        public void Log(string line)
        {
            _log.text = line;
            _log.rectTransform.DOKill(true);
            _log.rectTransform.DOPunchScale(Vector3.one * 0.06f, 0.2f, 4, 0.5f).SetUpdate(true);
        }

        public void SetHint(string text) => _hint.text = text;

        public void Flash(Color color, float alpha, float duration)
        {
            _flash.DOKill();
            _flash.color = new Color(color.r, color.g, color.b, alpha);
            DOTween.To(() => _flash.color.a, a => _flash.color = new Color(color.r, color.g, color.b, a), 0f, duration)
                .SetUpdate(true).SetTarget(_flash);
        }

        /// <summary>화면을 서서히 덮는다 (패배 연출).</summary>
        public void FadeTo(Color color, float alpha, float duration)
        {
            _flash.DOKill();
            Color from = _flash.color;
            float k = 0f;
            DOTween.To(() => k, v =>
                {
                    k = v;
                    _flash.color = Color.Lerp(from, new Color(color.r, color.g, color.b, alpha), k);
                }, 1f, duration).SetUpdate(true).SetTarget(_flash);
        }

        public void Banner(string title, string sub, float hold = 2.5f)
        {
            _bannerTitle.text = title;
            _bannerSub.text = sub;
            _bannerGroup.DOKill();
            _bannerGroup.alpha = 0f;
            RectTransform rt = (RectTransform)_bannerGroup.transform;
            rt.localScale = Vector3.one * 1.15f;
            Sequence s = DOTween.Sequence().SetUpdate(true).SetTarget(_bannerGroup);
            s.Append(DOTween.To(() => _bannerGroup.alpha, a => _bannerGroup.alpha = a, 1f, 0.4f));
            s.Join(rt.DOScale(1f, 0.5f).SetEase(Ease.OutCubic));
            s.AppendInterval(hold);
            s.Append(DOTween.To(() => _bannerGroup.alpha, a => _bannerGroup.alpha = a, 0f, 0.6f));
        }

        public void ShowEnding(string title, Color titleColor, string sub, string stats, string credits, Action onRestart)
        {
            _onRestart = onRestart;
            _endTitle.text = title;
            _endTitle.color = titleColor;
            _endSub.text = sub;
            _endStats.text = stats;
            _credits.text = credits;
            _ending.SetActive(true);

            var group = _ending.GetComponent<CanvasGroup>();
            if (group == null) group = _ending.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            DOTween.To(() => group.alpha, a => group.alpha = a, 1f, 1f).SetUpdate(true).SetLink(_ending);

            // 크레딧이 아래에서 위로 천천히 흐른다 (끝나면 처음부터 반복)
            _creditsTween?.Kill();
            _creditsContent.anchoredPosition = Vector2.zero;
            float height = Mathf.Max(400f, _credits.GetPreferredValues(credits, 900f, 0f).y + 380f);
            _creditsContent.sizeDelta = new Vector2(900f, height);
            _creditsTween = DOTween.To(() => _creditsContent.anchoredPosition, v => _creditsContent.anchoredPosition = v,
                    new Vector2(0f, height + 360f), height / 45f)
                .SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true).SetLink(_ending);
        }
    }
}
