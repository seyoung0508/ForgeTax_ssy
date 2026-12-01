using DG.Tweening;
using TMPro;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 3D 공간에 떠오르는 글자 ("+15 GREAT!" 등). TextMeshPro + DOTween:
    /// 튀어나오며 커졌다가 → 위로 떠오르고 → 서서히 사라진다.
    /// </summary>
    public static class FloatingText
    {
        public static TextMeshPro Spawn(Vector3 position, string text, Color color, float size = 2.2f,
            float rise = 0.35f, float duration = 0.9f)
        {
            var go = new GameObject("FloatingText");
            go.transform.position = position;
            go.AddComponent<Billboard>();

            var tmp = go.AddComponent<TextMeshPro>();
            UIFont.ApplyTo(tmp);
            tmp.text = text;
            tmp.color = color;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
            tmp.sortingOrder = 100;

            // 화면 쪽으로 살짝 당겨서 검·모루에 파묻히지 않게
            Camera cam = Camera.main;
            if (cam != null) go.transform.position += (cam.transform.position - position).normalized * 0.15f;

            Transform t = go.transform;
            t.localScale = Vector3.one * 0.4f;
            Sequence s = DOTween.Sequence().SetLink(go);
            s.Append(t.DOScale(1f, 0.18f).SetEase(Ease.OutBack));
            s.Join(t.DOMoveY(t.position.y + rise, duration).SetEase(Ease.OutCubic));
            s.Insert(duration * 0.5f, DOTween.To(() => tmp.alpha, a => tmp.alpha = a, 0f, duration * 0.5f));
            s.OnComplete(() => Object.Destroy(go));
            return tmp;
        }
    }
}
