using System.Collections.Generic;
using UnityEngine;

namespace Smithy
{
    public enum SlotStationKind
    {
        Rack,    // 거치대: 미완성 검을 걸어 둠 (다음 날 이어서)
        Vault,   // 보관대: 완성품 보관 (결전용)
        Tribute  // 상납대: 완성품을 올려 두면 종을 울릴 때 정산
    }

    /// <summary>
    /// 검을 놓는 칸 묶음. 거치대·보관대·상납대가 같은 스크립트를 쓰고 kind로 규칙만 다르다.
    /// 칸(slots)은 크기가 1인 빈 Transform이어야 한다. 칸의 +X 방향으로 날이 놓인다.
    /// </summary>
    public sealed class SwordSlotStation : InteractableBase
    {
        [SerializeField] SlotStationKind kind = SlotStationKind.Tribute;
        [SerializeField] Transform[] slots = new Transform[0];

        SwordObject[] _swords;

        public SlotStationKind Kind => kind;
        public int Capacity => slots.Length;

        public IEnumerable<SwordObject> Swords
        {
            get
            {
                foreach (SwordObject s in _swords)
                    if (s != null) yield return s;
            }
        }

        public int Count
        {
            get
            {
                int n = 0;
                foreach (SwordObject s in _swords) if (s != null) n++;
                return n;
            }
        }

        void Awake()
        {
            _swords = new SwordObject[slots.Length];
        }

        void Reset() => view = kind == SlotStationKind.Rack ? ViewId.Forge : ViewId.Tribute;

        bool Accepts(SwordObject s)
        {
            if (s == null) return false;
            return kind == SlotStationKind.Rack ? !s.IsFinished : s.IsFinished;
        }

        int FirstEmpty()
        {
            for (int i = 0; i < _swords.Length; i++) if (_swords[i] == null) return i;
            return -1;
        }

        public override bool CanInteract(PlayerInteraction p)
        {
            if (p.Held != null) return Accepts(p.Held) && FirstEmpty() >= 0;
            return Count > 0;
        }

        public override string GetPrompt(PlayerInteraction p)
        {
            string title = kind == SlotStationKind.Rack ? "거치대" : kind == SlotStationKind.Vault ? "보관대" : "상납대";
            string fill = $"{Count}/{Capacity}";
            if (p.Held != null)
            {
                if (!Accepts(p.Held))
                    return kind == SlotStationKind.Rack ? $"{title} — 미완성 검만 걸 수 있습니다" : $"{title} — 담금질로 완성한 검만 놓을 수 있습니다";
                if (FirstEmpty() < 0) return $"{title} — 자리가 없습니다 ({fill})";
                string extra = kind == SlotStationKind.Tribute && Game != null ? $" · 가치 {Game.ValueOf(p.Held):N0}" : "";
                return $"{title}에 놓기 ({fill}){extra}";
            }
            if (Count == 0) return $"{title} — 비어 있음";
            if (kind == SlotStationKind.Tribute && Game != null)
                return $"{title} ({fill}) — 합계 {Game.TributeTotal:N0} / 할당량 {Game.Quota:N0} · 클릭하면 한 자루 회수";
            return $"{title} ({fill}) — 클릭하면 한 자루 꺼내기";
        }

        public override void Interact(PlayerInteraction p, InteractionKind kind_)
        {
            if (kind_ == InteractionKind.Secondary || !CanInteract(p)) return;

            if (p.Held != null)
            {
                int i = FirstEmpty();
                SwordObject s = p.ReleaseFromHand();
                Put(i, s);
            }
            else
            {
                int i = IndexUnderCursor(p);
                if (i < 0) i = LastFilled();
                if (i < 0) return;
                SwordObject s = _swords[i];
                _swords[i] = null;
                p.TakeIntoHand(s);
            }
            Game.NotifyStateChanged();
        }

        void Put(int index, SwordObject s)
        {
            _swords[index] = s;
            s.SetLocation(kind == SlotStationKind.Rack ? SwordLocation.Rack
                : kind == SlotStationKind.Vault ? SwordLocation.Vault
                : SwordLocation.Tribute);
            s.MoveTo(slots[index]);
        }

        int IndexUnderCursor(PlayerInteraction p)
        {
            Collider c = p.LastHit.collider;
            if (c == null) return -1;
            SwordObject hit = c.GetComponentInParent<SwordObject>();
            if (hit == null) return -1;
            for (int i = 0; i < _swords.Length; i++) if (_swords[i] == hit) return i;
            return -1;
        }

        int LastFilled()
        {
            for (int i = _swords.Length - 1; i >= 0; i--) if (_swords[i] != null) return i;
            return -1;
        }

        /// <summary>특정 검 하나를 칸에서 뺀다 (결전용 검 꺼내기 등).</summary>
        public bool Remove(SwordObject sword)
        {
            for (int i = 0; i < _swords.Length; i++)
            {
                if (_swords[i] != sword || sword == null) continue;
                _swords[i] = null;
                return true;
            }
            return false;
        }

        /// <summary>정산 때 상납대를 비운다. 검 오브젝트를 돌려주고 칸은 비운다.</summary>
        public List<SwordObject> TakeAll()
        {
            var list = new List<SwordObject>();
            for (int i = 0; i < _swords.Length; i++)
            {
                if (_swords[i] != null) list.Add(_swords[i]);
                _swords[i] = null;
            }
            return list;
        }
    }
}
