using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 화덕. 미완성 검을 넣으면 석탄 1개를 쓰고, 안에 있는 동안 온도가 오른다.
    /// 풀무(BellowsHandle)를 누르고 있으면 훨씬 빨리 오른다.
    /// </summary>
    public sealed class FurnaceController : InteractableBase
    {
        [SerializeField] Transform swordSlot;
        [Tooltip("화덕 불빛. FireLightFlicker가 없으면 자동으로 붙여 DOTween으로 일렁이게 한다")]
        [SerializeField] Light fireLight;
        [Tooltip("발광하는 화구 렌더러 (예전 칸, 선택)")]
        [SerializeField] Renderer mouthRenderer;
        [Tooltip("불빛에 맞춰 함께 빛날 오브젝트들 (화구, 숯, 불꽃 메쉬 등). 자식 렌더러를 모두 찾는다")]
        [SerializeField] Transform[] glowObjects = new Transform[0];
        [SerializeField] Color fireColor = new Color(1f, 0.45f, 0.1f);
        [Tooltip("불빛 밝기 1당 화구 발광 세기")]
        [SerializeField] float glowPerLight = 1.2f;

        FireLightFlicker _flicker;
        RendererGroup _glow;

        public SwordObject Sword { get; private set; }
        public bool Blowing { get; set; }

        void Reset() => view = ViewId.Forge;

        void Awake()
        {
            if (swordSlot == null) swordSlot = transform;
            if (fireLight != null)
            {
                _flicker = fireLight.GetComponent<FireLightFlicker>();
                if (_flicker == null) _flicker = fireLight.gameObject.AddComponent<FireLightFlicker>();
            }

            _glow = new RendererGroup();
            if (mouthRenderer != null) _glow.Add(mouthRenderer);
            foreach (Transform t in glowObjects)
            {
                if (t == null) continue;
                foreach (Renderer r in RendererGroup.Collect(t).Renderers) _glow.Add(r);
            }
        }

        void Update()
        {
            BalanceConfig cfg = Balance;
            if (Sword != null && cfg != null)
            {
                float rate = Blowing ? cfg.bellowsHeatPerSecond : cfg.furnaceIdleHeatPerSecond;
                Sword.SetHeat(Sword.Heat + rate * Time.deltaTime);
            }

            // 불빛은 FireLightFlicker가 DOTween으로 일렁이게 하고, 풀무를 밟으면 밝게(Boost).
            if (_flicker != null) _flicker.SetBoost(Blowing);
            // 화구·숯 발광은 실제 불빛 밝기를 따라간다.
            if (_glow != null && _glow.Count > 0)
            {
                float level = fireLight != null ? fireLight.intensity : (Blowing ? 3f : 1.5f);
                _glow.SetEmission(fireColor * level * glowPerLight);
            }
        }

        public override bool CanInteract(PlayerInteraction p)
        {
            if (Sword == null)
                return p.Held != null && !p.Held.IsFinished && Game != null && Game.Coal > 0;
            return HandsEmpty(p);
        }

        public override string GetPrompt(PlayerInteraction p)
        {
            if (Sword == null)
            {
                if (p.Held == null) return "화덕 — 철괴 상자에서 검을 가져오세요";
                if (p.Held.IsFinished) return "완성된 검은 다시 달굴 수 없습니다";
                if (Game != null && Game.Coal <= 0) return "석탄이 없습니다";
                return "화덕에 넣기 (석탄 −1)";
            }
            string heat = $"{Sword.DisplayName} · 온도 {Sword.Heat:0} ({ForgeRules.ZoneName(Sword.Zone)})";
            return HandsEmpty(p) ? $"꺼내기 — {heat}" : $"화덕이 차 있습니다 — {heat}";
        }

        public override void Interact(PlayerInteraction p, InteractionKind kind)
        {
            if (kind == InteractionKind.Secondary) return;

            if (Sword == null)
            {
                if (p.Held == null || p.Held.IsFinished) return;
                if (!Game.TryUseCoal())
                {
                    Game.Toast("석탄이 없습니다");
                    return;
                }
                Sword = p.ReleaseFromHand();
                Sword.SetLocation(SwordLocation.Furnace);
                Sword.MoveTo(swordSlot);
                SparkBurst.Emit(swordSlot.position, fireColor, 8, 0.8f);
            }
            else if (HandsEmpty(p))
            {
                SwordObject s = Sword;
                Sword = null;
                Blowing = false;
                p.TakeIntoHand(s);
            }
        }
    }
}
