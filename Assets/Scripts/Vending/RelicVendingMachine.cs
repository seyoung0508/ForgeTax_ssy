using DG.Tweening;
using TMPro;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 검을 화폐로 쓰는 유물 자판기.
    ///  - 진열창(VendingOfferButton × N): 가격 이상의 가치를 가진 완성된 검을 들고 클릭하면 그 유물을 산다.
    ///  - 투입구(VendingCoinSlot): 완성된 검을 넣으면 검 가치에 따른 희귀도로 무작위 유물을 뽑는다.
    /// 어느 쪽이든 검은 소비되고 남는 가치는 돌려받지 못한다.
    /// 진열은 매일 아침 새로 채워진다.
    /// </summary>
    public sealed class RelicVendingMachine : MonoBehaviour
    {
        [Tooltip("진열 버튼들. 비우면 자식에서 찾는다")]
        [SerializeField] VendingOfferButton[] offerButtons = new VendingOfferButton[0];
        [Tooltip("흔들릴 몸체 (비우면 자기 자신)")]
        [SerializeField] Transform body;
        [Tooltip("검이 빨려 들어가는 투입구 위치")]
        [SerializeField] Transform coinSlotPoint;
        [Tooltip("카드가 처음 나타나는 배출구 안쪽")]
        [SerializeField] Transform dispenseFrom;
        [Tooltip("카드가 튀어나와 잠깐 머무는 위치 (배출구 앞)")]
        [SerializeField] Transform dispensePresent;
        [Tooltip("상태를 보여줄 화면 텍스트 (비우면 자동 생성)")]
        [SerializeField] TextMeshPro screen;
        [Tooltip("뽑기에 넣을 수 있는 최소 가치")]
        [SerializeField] long gachaMinValue = 50;

        RelicData[] _offers = new RelicData[0];
        Vector3 _bodyHome;
        bool _busy;

        public long GachaMinValue => gachaMinValue;
        public bool Busy => _busy;

        GameLoopManager Game => GameLoopManager.Instance;

        void Awake()
        {
            if (body == null) body = transform;
            _bodyHome = body.localPosition;
            if (offerButtons == null || offerButtons.Length == 0)
                offerButtons = GetComponentsInChildren<VendingOfferButton>(true);
            for (int i = 0; i < offerButtons.Length; i++) offerButtons[i].Bind(this, i);
            if (coinSlotPoint == null) coinSlotPoint = transform;
            if (dispenseFrom == null) dispenseFrom = transform;
            if (dispensePresent == null)
            {
                dispensePresent = new GameObject("DispensePresent").transform;
                dispensePresent.SetParent(transform, false);
                dispensePresent.localPosition = new Vector3(0f, 1.2f, 0.6f);
            }
        }

        void Start()
        {
            if (screen == null) screen = CreateScreen();
            if (Game != null)
            {
                Game.DayStarted += OnDayStarted;
                Game.StateChanged += RefreshScreen;
                if (Game.Player != null) Game.Player.HandChanged += RefreshScreen;
                // 첫날 DayStarted가 이미 지나갔을 수 있으므로 바로 채운다.
                Restock();
            }
        }

        void OnDestroy()
        {
            if (Game == null) return;
            Game.DayStarted -= OnDayStarted;
            Game.StateChanged -= RefreshScreen;
            if (Game.Player != null) Game.Player.HandChanged -= RefreshScreen;
        }

        void OnDayStarted(int day) => Restock();

        // ───────── 진열 ─────────

        public RelicData GetOffer(int index) => index >= 0 && index < _offers.Length ? _offers[index] : null;

        public void Restock()
        {
            if (Game == null || Game.Relics == null) return;
            _offers = Game.Relics.RollOffers(offerButtons.Length, Game.Rng);
            foreach (VendingOfferButton b in offerButtons) b.Refresh();
            RefreshScreen();
        }

        // ───────── 구매 / 뽑기 ─────────

        /// <summary>진열 유물 구매. 성공하면 true.</summary>
        public bool TryBuy(int index, PlayerInteraction player)
        {
            RelicData relic = GetOffer(index);
            if (_busy || relic == null || player == null) return false;
            SwordObject sword = player.Held;
            if (!CheckPayment(sword, relic.price)) return false;

            _offers[index] = null;
            offerButtons[index].Refresh();
            Pay(player, sword);
            Dispense(relic, $"구매 완료: {relic.displayName}");
            return true;
        }

        /// <summary>검을 넣고 무작위 유물 뽑기. 성공하면 true.</summary>
        public bool TryGacha(PlayerInteraction player)
        {
            if (_busy || player == null) return false;
            SwordObject sword = player.Held;
            if (!CheckPayment(sword, gachaMinValue)) return false;

            RelicData relic = Game.Relics.RollGacha(Game.ValueOf(sword), Game.Rng, _offers);
            if (relic == null)
            {
                Game.Toast("자판기가 비었습니다 — 더 뽑을 유물이 없습니다");
                return false;
            }
            Pay(player, sword);
            Dispense(relic, $"뽑기 결과: [{relic.RarityName}] {relic.displayName}");
            return true;
        }

        bool CheckPayment(SwordObject sword, long price)
        {
            if (Game == null || Game.Phase != GamePhase.Work) return false;
            if (sword == null)
            {
                Game.Toast("완성된 검을 들고 오세요");
                return false;
            }
            if (!sword.IsFinished)
            {
                Game.Toast("담금질로 완성한 검만 받습니다");
                return false;
            }
            long value = Game.ValueOf(sword);
            if (value < price)
            {
                Game.Toast($"가치가 부족합니다 ({value:N0} / {price:N0})");
                return false;
            }
            return true;
        }

        /// <summary>손의 검을 투입구로 빨아들인다.</summary>
        void Pay(PlayerInteraction player, SwordObject sword)
        {
            player.ReleaseFromHand();
            Transform st = sword.transform;
            st.DOKill();
            st.SetParent(null, true);
            Sequence s = DOTween.Sequence().SetLink(sword.gameObject);
            s.Append(st.DOMove(coinSlotPoint.position, 0.3f).SetEase(Ease.InCubic));
            s.Join(st.DORotateQuaternion(coinSlotPoint.rotation, 0.3f));
            s.Join(st.DOScale(0.15f, 0.3f).SetEase(Ease.InQuad));
            s.OnComplete(() => Destroy(sword.gameObject));
        }

        /// <summary>자판기가 덜컹거리고 카드가 튀어나온다. 카드가 나오는 순간 유물을 얻는다.</summary>
        void Dispense(RelicData relic, string message)
        {
            _busy = true;
            body.DOKill(true);
            body.localPosition = _bodyHome;

            Sequence s = DOTween.Sequence().SetLink(gameObject);
            s.AppendInterval(0.3f); // 검이 들어가는 시간
            s.Append(body.DOShakePosition(0.45f, new Vector3(0.03f, 0.02f, 0.03f), 30, 90f, false, true));
            s.Join(body.DOPunchScale(new Vector3(0.04f, -0.03f, 0.04f), 0.45f, 8, 0.5f));
            s.AppendCallback(() =>
            {
                body.localPosition = _bodyHome;
                RelicCard card = RelicCard.Create(relic, null, 0.3f);
                Camera cam = Game.Player != null ? Game.Player.Cam : Camera.main;
                card.PlayDispense(dispenseFrom.position, dispensePresent.position, cam);
                SparkBurst.Emit(dispensePresent.position, relic.RarityColor, relic.rarity == RelicRarity.Legendary ? 40 : 18, 1.2f);
                if (relic.rarity == RelicRarity.Legendary && Game.Views != null) Game.Views.Shake(0.05f, 0.4f);

                Game.Relics.Add(relic);
                Game.Toast($"{message} — {relic.description}");
            });
            s.AppendInterval(0.6f);
            s.OnComplete(() =>
            {
                _busy = false;
                RefreshScreen();
            });
        }

        // ───────── 화면 ─────────

        void RefreshScreen()
        {
            if (screen == null || Game == null) return;
            PlayerInteraction p = Game.Player;
            SwordObject held = p != null ? p.Held : null;

            string line;
            if (held == null) line = "완성된 검을 들고 오세요";
            else if (!held.IsFinished) line = "<color=#f88>미완성 검은 받지 않습니다</color>";
            else
            {
                long v = Game.ValueOf(held);
                line = v >= gachaMinValue
                    ? $"이 검의 가치 <b>{v:N0}</b>\n<size=80%>{Game.Relics.GachaOddsText(v)}</size>"
                    : $"<color=#f88>가치 {v:N0} — 뽑기 최소 {gachaMinValue:N0}</color>";
            }
            screen.text = $"<b>유물 자판기</b>\n{line}";
        }

        TextMeshPro CreateScreen()
        {
            var go = new GameObject("ScreenText");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.3f, 0.2f); // 몸체(높이 2m) 바로 위
            go.AddComponent<Billboard>();
            var tmp = go.AddComponent<TextMeshPro>();
            UIFont.ApplyTo(tmp);
            tmp.rectTransform.sizeDelta = new Vector2(0.9f, 0.35f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.05f;
            tmp.fontSizeMax = 1.2f;
            tmp.color = new Color(0.6f, 1f, 0.75f);
            return tmp;
        }
    }
}
