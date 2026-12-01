using DG.Tweening;
using TMPro;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 유물 카드 3D 오브젝트 (기본 도형 + TextMeshPro). 자판기 진열창과 구매 연출에 쓴다.
    /// 카드는 항상 카메라를 바라본다(Billboard).
    /// </summary>
    public sealed class RelicCard : MonoBehaviour
    {
        // Unity는 컴포넌트 생성 중(정적·필드 초기화)에 네이티브 객체를 만들 수 없으므로 처음 쓸 때 만든다.
        static MaterialPropertyBlock _block;
        static MaterialPropertyBlock Block => _block ??= new MaterialPropertyBlock();

        public RelicData Relic { get; private set; }

        /// <summary>카드를 만든다. size는 카드 세로 길이(m).</summary>
        public static RelicCard Create(RelicData relic, Transform parent, float size = 0.24f, bool showDescription = true)
        {
            var root = new GameObject($"RelicCard {relic.displayName}");
            root.transform.SetParent(parent, false);
            var card = root.AddComponent<RelicCard>();
            card.Relic = relic;
            root.AddComponent<Billboard>();

            float w = size * 0.7f, h = size;
            Color rarity = relic.RarityColor;

            // 테두리(희귀도 색) + 안쪽 판
            GameObject frame = RuntimeMaterials.Primitive(PrimitiveType.Cube, "Frame", root.transform);
            frame.transform.localScale = new Vector3(w, h, 0.006f);
            RuntimeMaterials.Apply(frame.GetComponent<Renderer>(), Block, rarity, rarity * 0.6f);

            GameObject face = RuntimeMaterials.Primitive(PrimitiveType.Cube, "Face", root.transform);
            face.transform.localPosition = new Vector3(0f, 0f, -0.0035f);
            face.transform.localScale = new Vector3(w * 0.9f, h * 0.93f, 0.002f);
            RuntimeMaterials.Apply(face.GetComponent<Renderer>(), Block, new Color(0.12f, 0.1f, 0.09f), Color.black);

            // 보석(아이콘 자리)
            GameObject gem = RuntimeMaterials.Primitive(PrimitiveType.Sphere, "Gem", root.transform);
            gem.transform.localPosition = new Vector3(0f, h * 0.22f, -0.01f);
            gem.transform.localScale = Vector3.one * w * 0.3f;
            RuntimeMaterials.Apply(gem.GetComponent<Renderer>(), Block, rarity, rarity * 2.5f);

            // 글자 (앞면 = -Z 쪽. Billboard가 -Z를 카메라로 돌린다)
            TextMeshPro title = MakeText(root.transform, "Title", new Vector3(0f, -h * 0.02f, -0.006f), new Vector2(w * 0.85f, h * 0.16f));
            title.text = $"<b>{relic.displayName}</b>";
            title.color = Color.white;

            TextMeshPro sub = MakeText(root.transform, "Rarity", new Vector3(0f, -h * 0.13f, -0.006f), new Vector2(w * 0.85f, h * 0.08f));
            sub.text = relic.RarityName;
            sub.color = rarity;

            if (showDescription)
            {
                TextMeshPro desc = MakeText(root.transform, "Desc", new Vector3(0f, -h * 0.32f, -0.006f), new Vector2(w * 0.85f, h * 0.28f));
                desc.text = relic.description;
                desc.color = new Color(0.85f, 0.82f, 0.75f);
            }
            return card;
        }

        static TextMeshPro MakeText(Transform parent, string name, Vector3 localPos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tmp = go.AddComponent<TextMeshPro>();
            UIFont.ApplyTo(tmp);
            tmp.rectTransform.sizeDelta = size;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.02f;
            tmp.fontSizeMax = 0.5f;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        /// <summary>자판기에서 튀어나와 잠깐 보여준 뒤 카메라 쪽으로 날아가 사라진다.</summary>
        public void PlayDispense(Vector3 from, Vector3 presentAt, Camera cam, float holdSeconds = 1.4f)
        {
            Transform t = transform;
            t.position = from;
            t.localScale = Vector3.one * 0.3f;

            Sequence s = DOTween.Sequence().SetLink(gameObject);
            s.Append(t.DOMove(presentAt, 0.35f).SetEase(Ease.OutBack));
            s.Join(t.DOScale(1f, 0.35f).SetEase(Ease.OutBack));
            s.Append(t.DOPunchScale(Vector3.one * 0.25f, 0.4f, 6, 0.5f));
            s.AppendInterval(holdSeconds);
            if (cam != null)
            {
                Vector3 toCam = cam.transform.position + cam.transform.forward * 0.3f + cam.transform.up * -0.1f;
                s.Append(t.DOMove(toCam, 0.35f).SetEase(Ease.InQuad));
                s.Join(t.DOScale(0f, 0.35f).SetEase(Ease.InQuad));
            }
            else
            {
                s.Append(t.DOScale(0f, 0.3f));
            }
            s.OnComplete(() => Destroy(gameObject));
        }
    }
}
