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
        [SerializeField] Light fireLight;
        [Tooltip("발광하는 화구 렌더러 (선택)")]
        [SerializeField] Renderer mouthRenderer;
        [SerializeField] float lightBase = 1.2f;
        [SerializeField] float lightBlowing = 3.5f;
        [SerializeField] Color fireColor = new Color(1f, 0.45f, 0.1f);

        static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
        float _light;

        public SwordObject Sword { get; private set; }
        public bool Blowing { get; set; }

        void Reset() => view = ViewId.Forge;

        void Awake()
        {
            if (swordSlot == null) swordSlot = transform;
            _light = lightBase;
        }

        void Update()
        {
            BalanceConfig cfg = Balance;
            if (Sword != null && cfg != null)
            {
                float rate = Blowing ? cfg.bellowsHeatPerSecond : cfg.furnaceIdleHeatPerSecond;
                Sword.SetHeat(Sword.Heat + rate * Time.deltaTime);
            }

            // 불빛: 풀무를 밟으면 밝아지고, 늘 조금씩 일렁인다.
            float target = Blowing ? lightBlowing : lightBase;
            _light = Mathf.Lerp(_light, target, 1f - Mathf.Exp(-6f * Time.deltaTime));
            float flicker = 1f + (Mathf.PerlinNoise(Time.time * 7f, 0.3f) - 0.5f) * 0.35f;
            if (fireLight != null) fireLight.intensity = _light * flicker;
            if (mouthRenderer != null)
            {
                float glow = _light * flicker * 1.5f;
                RuntimeMaterials.Apply(mouthRenderer, Block, fireColor, fireColor * glow);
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
