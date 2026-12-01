using TMPro;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 자판기 진열창 한 칸. 콜라이더가 있는 오브젝트에 붙인다 (자판기의 자식).
    /// 칸 위에 유물 카드와 가격표가 보인다.
    /// </summary>
    public sealed class VendingOfferButton : InteractableBase
    {
        [Tooltip("진열 카드가 놓일 위치 (비우면 자기 위치)")]
        [SerializeField] Transform cardAnchor;
        [Tooltip("가격표 (비우면 자동 생성)")]
        [SerializeField] TextMeshPro priceLabel;

        RelicVendingMachine _machine;
        int _index;
        RelicCard _card;

        void Reset() => view = ViewId.Shop;

        public void Bind(RelicVendingMachine machine, int index)
        {
            _machine = machine;
            _index = index;
            if (cardAnchor == null) cardAnchor = transform;
        }

        RelicData Offer => _machine != null ? _machine.GetOffer(_index) : null;

        public void Refresh()
        {
            if (_card != null) Destroy(_card.gameObject);
            _card = null;
            if (priceLabel == null) priceLabel = CreatePriceLabel();

            RelicData r = Offer;
            if (r == null)
            {
                priceLabel.text = "<color=#888>품절</color>";
                return;
            }
            _card = RelicCard.Create(r, cardAnchor, 0.22f, showDescription: false);
            priceLabel.text = $"<b>{r.price:N0}</b>";
        }

        TextMeshPro CreatePriceLabel()
        {
            var go = new GameObject("PriceLabel");
            go.transform.SetParent(cardAnchor != null ? cardAnchor : transform, false);
            go.transform.localPosition = new Vector3(0f, -0.17f, 0f);
            go.AddComponent<Billboard>();
            var tmp = go.AddComponent<TextMeshPro>();
            UIFont.ApplyTo(tmp);
            tmp.rectTransform.sizeDelta = new Vector2(0.25f, 0.06f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.02f;
            tmp.fontSizeMax = 0.4f;
            tmp.color = new Color(1f, 0.85f, 0.4f);
            return tmp;
        }

        public override bool CanInteract(PlayerInteraction p) => Offer != null && _machine != null && !_machine.Busy;

        public override string GetPrompt(PlayerInteraction p)
        {
            RelicData r = Offer;
            if (r == null) return "품절 — 내일 아침 새로 채워집니다";
            string head = $"[{r.RarityName}] {r.displayName} — {r.price:N0}\n{r.description}";
            if (p.Held == null) return $"{head}\n<color=#aaa>가격 이상의 완성된 검을 들고 클릭하면 구매</color>";
            if (!p.Held.IsFinished) return $"{head}\n<color=#f88>담금질로 완성한 검만 받습니다</color>";
            long v = Game.ValueOf(p.Held);
            if (v < r.price) return $"{head}\n<color=#f88>이 검의 가치 {v:N0} — 부족합니다</color>";
            return $"{head}\n이 검({v:N0})으로 구매 — 남는 가치는 돌려받지 못합니다";
        }

        public override void Interact(PlayerInteraction p, InteractionKind kind)
        {
            if (kind == InteractionKind.Secondary || !CanInteract(p)) return;
            if (p.Held == null)
            {
                RelicData r = Offer;
                Game.Toast($"{r.displayName}: {r.description} (가격 {r.price:N0})");
                return;
            }
            _machine.TryBuy(_index, p);
        }
    }
}
