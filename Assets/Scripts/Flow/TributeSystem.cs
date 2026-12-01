using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 상납. 창살 너머 상납대(Altar = kind가 Tribute인 SwordSlotStation)에 올린 검의 가치를 합산하고,
    /// 종을 울리면 확인 → 징세관이 검을 걷어 가는 연출 → 통과/게임 오버 판정을 한다.
    /// </summary>
    public sealed class TributeSystem : MonoBehaviour
    {
        [Tooltip("상납대. 비우면 kind = Tribute인 SwordSlotStation을 찾는다")]
        [SerializeField] SwordSlotStation altar;
        [Tooltip("인간 징세관 (고개를 끄덕이는 연출, 선택)")]
        [SerializeField] Transform taxCollector;
        [Tooltip("검이 빨려 들어갈 지점 (창살 너머, 선택. 비우면 징세관 위치)")]
        [SerializeField] Transform collectPoint;
        [SerializeField] float flyDuration = 0.55f;
        [SerializeField] float stagger = 0.12f;

        SettlementResult _last;
        Sequence _sequence;

        public SwordSlotStation Altar => altar;
        public Transform TaxCollector => taxCollector;
        public Transform CollectPoint => collectPoint;
        public SettlementResult LastResult => _last;

        GameLoopManager Game => GameLoopManager.Instance;

        void Awake()
        {
            if (altar == null)
            {
                foreach (SwordSlotStation s in FindObjectsByType<SwordSlotStation>(FindObjectsSortMode.None))
                    if (s.Kind == SlotStationKind.Tribute) { altar = s; break; }
            }
            if (altar == null) Debug.LogWarning("상납대(kind = Tribute인 SwordSlotStation)가 씬에 없습니다. 정산 합계가 항상 0입니다.", this);
        }

        /// <summary>상납대 위 검 가치의 합 × 상납 배수 유물.</summary>
        public long Total
        {
            get
            {
                if (altar == null || Game == null) return 0;
                double sum = 0;
                foreach (SwordObject s in altar.Swords) sum += Game.ValueOf(s);
                return (long)System.Math.Round(sum * Game.Relics.TributeMultiplier);
            }
        }

        /// <summary>종을 울렸을 때. 상납 뷰로 옮기고 확인 창을 띄운다.</summary>
        public void RequestSettlement()
        {
            // 마지막 밤에 종을 치면 정산 대신 결전이 시작된다.
            if (Game.Phase == GamePhase.FinalForge && Game.Endgame != null)
            {
                Game.Endgame.RequestDuel();
                return;
            }
            if (Game.Phase != GamePhase.Work) return;
            if (Game.Anvil != null && Game.Anvil.InFrenzy)
            {
                Game.Toast("광열 중에는 종을 울릴 수 없습니다");
                return;
            }
            if (Game.Views != null) Game.Views.GoTo(ViewId.Tribute, force: true);
            Game.Days.SetPhase(GamePhase.SettlementConfirm);
        }

        public void CancelSettlement()
        {
            if (Game.Phase != GamePhase.SettlementConfirm) return;
            Game.Days.SetPhase(GamePhase.Work);
        }

        /// <summary>확인 창의 '정산하기'. 연출이 끝나면 DayCycleManager에 결과를 넘긴다.</summary>
        public void ConfirmSettlement()
        {
            if (Game.Phase != GamePhase.SettlementConfirm) return;

            DayCycleManager days = Game.Days;
            long total = Total;
            long quota = days.Quota;
            bool passed = total >= quota;

            int bonus = 0;
            if (passed && quota > 0)
            {
                float surplus = (total - quota) / (float)quota;
                bonus = Mathf.Clamp(Mathf.FloorToInt(surplus * 5f), 0, Game.Balance.surplusCoalMax);
            }

            List<SwordObject> swords = altar != null ? altar.TakeAll() : new List<SwordObject>();
            _last = new SettlementResult
            {
                Day = days.Day,
                Total = total,
                Quota = quota,
                Passed = passed,
                SwordCount = swords.Count,
                BonusCoal = bonus,
                IsLastDay = days.IsLastDay
            };

            days.SetPhase(GamePhase.Settling);
            PlayCollect(swords, passed, () =>
            {
                Game.RaiseSettled(_last);
                days.ApplySettlement(_last);
            });
        }

        void PlayCollect(List<SwordObject> swords, bool passed, TweenCallback onDone)
        {
            _sequence?.Kill();
            Vector3 target = collectPoint != null ? collectPoint.position
                : taxCollector != null ? taxCollector.position + Vector3.up * 1.2f
                : transform.position;

            _sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            float t = 0f;
            foreach (SwordObject s in swords)
            {
                if (s == null) continue;
                Transform st = s.transform;
                st.DOKill();
                st.SetParent(null, true);
                _sequence.Insert(t, st.DOMoveY(st.position.y + 0.25f, 0.15f).SetEase(Ease.OutQuad));
                _sequence.Insert(t + 0.15f, st.DOMove(target, flyDuration).SetEase(Ease.InBack));
                _sequence.Insert(t + 0.15f, st.DOScale(0.2f, flyDuration).SetEase(Ease.InQuad));
                t += stagger;
            }

            float end = swords.Count > 0 ? t + 0.15f + flyDuration : 0.2f;
            if (taxCollector != null)
            {
                // 통과: 고개를 한 번 끄덕임 / 미달: 고개를 젓고 앞으로 다가옴
                Tween reaction = passed
                    ? taxCollector.DOPunchRotation(new Vector3(18f, 0f, 0f), 0.6f, 4, 0.5f)
                    : taxCollector.DOPunchRotation(new Vector3(0f, 25f, 0f), 0.8f, 6, 0.5f);
                _sequence.Insert(end, reaction);
                if (!passed)
                    _sequence.Insert(end, taxCollector.DOPunchScale(Vector3.one * 0.15f, 0.8f, 4, 0.5f));
                end += 0.8f;
            }

            if (Game.Views != null)
                _sequence.InsertCallback(end, () => Game.Views.Shake(passed ? 0.02f : 0.1f, 0.4f));

            _sequence.InsertCallback(end + 0.3f, () =>
            {
                foreach (SwordObject s in swords)
                    if (s != null) Destroy(s.gameObject);
                onDone();
            });
        }
    }
}
