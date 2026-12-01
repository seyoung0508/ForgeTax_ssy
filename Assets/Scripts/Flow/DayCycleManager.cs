using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 일차 진행. 매일 석탄을 받고, 할당량은 quotaBase × quotaGrowth^(일차−1)로 오른다.
    /// 정산을 통과하면 다음 날, 못 채우면 게임 오버. 마지막 날을 통과하면 승리.
    /// 단축키: 정산 확인 창 Enter/Esc, 결과 창 Enter, 게임 오버·승리 R 또는 Enter.
    /// </summary>
    public sealed class DayCycleManager : MonoBehaviour
    {
        int _bonusCoalNextDay;

        public int Day { get; private set; } = 1;
        public int Coal { get; private set; }
        public GamePhase Phase { get; private set; } = GamePhase.Work;

        GameLoopManager Game => GameLoopManager.Instance;

        public int TotalDays => Game != null ? Game.Balance.days : 15;
        public long Quota => Game != null ? Game.Balance.Quota(Day) : 0;
        public long QuotaOf(int day) => Game != null ? Game.Balance.Quota(day) : 0;
        public bool IsLastDay => Day >= TotalDays;

        void Update()
        {
            if (Game == null || Game.IsPaused) return;
            switch (Phase)
            {
                case GamePhase.SettlementConfirm:
                    if (GameInput.Cancel) Game.Tribute.CancelSettlement();
                    else if (GameInput.Confirm) Game.Tribute.ConfirmSettlement();
                    break;
                case GamePhase.SettlementResult:
                    if (GameInput.Confirm) ProceedToNextDay();
                    break;
                case GamePhase.GameOver:
                case GamePhase.Victory:
                    if (GameInput.Restart || GameInput.Confirm) Game.RestartRun();
                    break;
            }
        }

        // ───────── 진행 ─────────

        public void StartRun()
        {
            Day = 1;
            _bonusCoalNextDay = 0;
            Game.Relics.ResetRun();
            BeginDay();
        }

        void BeginDay()
        {
            Coal = Mathf.Max(0, Game.Balance.coalPerDay + Game.Relics.CoalPerDay + _bonusCoalNextDay);
            _bonusCoalNextDay = 0;
            SetPhase(GamePhase.Work);
            if (Game.Views != null) Game.Views.GoTo(ViewId.Forge, force: true);
            Game.RaiseDayStarted(Day);
            Game.Toast(IsLastDay
                ? $"{Day}일차 (마지막 날) — 할당량 {Quota:N0}"
                : $"{Day}일차 — 할당량 {Quota:N0} · 석탄 {Coal}");
        }

        /// <summary>정산 결과 창의 '다음 날' 버튼.</summary>
        public void ProceedToNextDay()
        {
            if (Phase != GamePhase.SettlementResult) return;
            Day++;
            BeginDay();
        }

        /// <summary>TributeSystem이 정산 연출을 끝낸 뒤 호출한다.</summary>
        public void ApplySettlement(SettlementResult result)
        {
            if (!result.Passed)
            {
                SetPhase(GamePhase.GameOver);
                return;
            }
            _bonusCoalNextDay = result.BonusCoal;
            if (result.IsLastDay)
            {
                if (Game.Endgame != null) Game.Endgame.BeginFinalForge(result);
                else SetPhase(GamePhase.Victory);
                return;
            }
            SetPhase(GamePhase.SettlementResult);
        }

        /// <summary>마지막 밤 등 특별히 석탄을 줄 때.</summary>
        public void AddCoal(int amount)
        {
            Coal = Mathf.Max(0, Coal + amount);
            Game.NotifyStateChanged();
        }

        public void SetPhase(GamePhase phase)
        {
            Phase = phase;
            Game.RaisePhaseChanged(phase);
        }

        // ───────── 자원 ─────────

        public bool TryUseCoal()
        {
            if (!Game.IsFreePlay || Coal <= 0) return false;
            Coal--;
            Game.NotifyStateChanged();
            return true;
        }
    }
}
