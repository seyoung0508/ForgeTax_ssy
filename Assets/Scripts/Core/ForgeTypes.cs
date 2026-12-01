namespace Smithy
{
    /// <summary>망치질 판정 5종.</summary>
    public enum Outcome
    {
        Break,   // 파괴: 검 소멸
        Damage,  // 손상: 강화 단계 -1
        Hold,    // 유지: 강화 단계 +1
        Success, // 성공: 강화 단계 +1
        Great    // 대성공: 강화 단계 +1
    }

    /// <summary>온도 구간. 판정 확률을 보정한다.</summary>
    public enum HeatZone
    {
        Cold, // 0~24  타격 불가
        Cool, // 25~49 성공 감소, 손상 증가
        Warm, // 50~84 보정 없음
        Hot   // 85~100 대성공·파괴 증가
    }

    /// <summary>카메라 작업 구역. 숫자 순서가 왼쪽 → 오른쪽 순서다.</summary>
    public enum ViewId
    {
        Shop = 0,
        Forge = 1,
        Tribute = 2
    }

    /// <summary>검이 지금 어디에 있는지.</summary>
    public enum SwordLocation
    {
        None,
        Hand,
        Furnace,
        Anvil,
        Rack,
        Vault,
        Tribute
    }

    public enum GamePhase
    {
        Title,             // 타이틀 화면 (메인 메뉴)
        Work,              // 자유 행동
        SettlementConfirm, // 종을 울린 뒤 확인 창
        Settling,          // 징세관이 검을 걷어 가는 연출 중
        SettlementResult,  // 통과 결과 창 (다음 날 버튼)
        Victory,           // 마지막 날까지 통과 (EndgameManager가 없을 때만)
        GameOver,          // 할당량 미달
        FinalForge,        // 마지막 날 통과 후: 결전용 검을 만드는 마지막 밤 (자유 행동 가능)
        Duel,              // 영주와 결전 연출 중
        Ending             // 결전 결과와 엔딩 크레딧
    }

    /// <summary>판정별 확률(%). 다섯 값의 합은 100.</summary>
    public struct OutcomeChances
    {
        public float Break;
        public float Damage;
        public float Hold;
        public float Success;
        public float Great;

        public float Get(Outcome o)
        {
            switch (o)
            {
                case Outcome.Break: return Break;
                case Outcome.Damage: return Damage;
                case Outcome.Hold: return Hold;
                case Outcome.Success: return Success;
                default: return Great;
            }
        }

        /// <summary>0~100 난수로 판정을 고른다. 파괴 → 손상 → 유지 → 성공 → 대성공 순서로 누적 비교.</summary>
        public Outcome Roll(double roll0To100)
        {
            double r = roll0To100;
            if (r < Break) return Outcome.Break;
            r -= Break;
            if (r < Damage) return Outcome.Damage;
            r -= Damage;
            if (r < Hold) return Outcome.Hold;
            r -= Hold;
            if (r < Success) return Outcome.Success;
            return Outcome.Great;
        }
    }

    /// <summary>타격 한 번의 결과. HUD와 연출이 이 값을 읽는다.</summary>
    public struct StrikeResult
    {
        public Outcome Outcome;
        public bool Converted;      // 유물이 판정을 바꿨는지
        public int LevelBefore;
        public int LevelAfter;
        public float QualityDelta;
        public bool InFrenzy;       // 광열 중에 친 타격인지
        public bool FrenzyStarted;  // 이 타격으로 광열이 시작됐는지
        public bool TierChanged;
        public string TierName;
        public long ValueAfter;
        public int Combo;           // 이 검에서 손상·파괴 없이 이어진 타격 수 (광열 중엔 빠르게 오른다)
    }

    public struct SettlementResult
    {
        public int Day;
        public long Total;
        public long Quota;
        public bool Passed;
        public int SwordCount;
        public int BonusCoal;
        public bool IsLastDay;
    }
}
