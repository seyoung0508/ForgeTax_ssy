using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Smithy
{
    /// <summary>
    /// 엔드게임. 마지막 계약일(BalanceConfig.days) 상납을 통과하면:
    ///  1) 마지막 밤(FinalForge): 석탄을 더 받고 결전용 검을 만든다. 상납대에 올리고 종을 치면 결전.
    ///  2) 결전(Duel): 창살 너머에서 인간 영주가 올라온다. 합마다 검으로 판정을 굴려 영주 체력을 깎고,
    ///     유지·손상이 나오면 영주의 반격으로 플레이어 체력이 준다. 보관대의 검 1자루당 체력 +1.
    ///  3) 엔딩(Ending): 승리(영주 쓰러짐, 창살 붕괴) 또는 패배 연출 후 크레딧과 재시작.
    /// 무대(영주, 카메라 위치, 창살)는 비워 두면 상납 구역에서 자동으로 만든다.
    /// </summary>
    public sealed class EndgameManager : MonoBehaviour
    {
        [Header("마지막 밤")]
        [SerializeField] int finalForgeCoal = 12;

        [Header("영주")]
        [SerializeField] string lordName = "그라벤 영주";
        [SerializeField] long lordMaxHp = 12000;

        [Header("플레이어 체력")]
        [SerializeField] int baseHearts = 3;
        [SerializeField] int maxHearts = 5;

        [Header("결전 판정: 피해 = damagePerLevel × 강화 단계 × (1 + 품질) × 판정 배수")]
        [SerializeField] float damagePerLevel = 20f;
        [SerializeField] float greatMultiplier = 3f;
        [SerializeField] float successMultiplier = 1.5f;
        [SerializeField] float holdMultiplier = 1f;
        [SerializeField] float damageMultiplier = 0.5f;
        [Tooltip("손상 판정 때 검의 강화 단계 감소")]
        [SerializeField] int levelLossOnDamage = 3;
        [Tooltip("합마다 검이 부러질 확률 (%). 담금질된 검이라 망치질보다 훨씬 낮다")]
        [SerializeField] float breakChancePercent = 2f;
        [Tooltip("광열 게이지가 찬 검이면 처음 이 합 수만큼 부러지지 않고 피해 ×frenzyDamageMultiplier")]
        [SerializeField] int frenzyRounds = 3;
        [SerializeField] float frenzyDamageMultiplier = 1.5f;
        [SerializeField] int maxRounds = 40;
        [SerializeField] float roundInterval = 0.85f;

        [Header("무대 (비우면 자동)")]
        [Tooltip("영주 오브젝트. 비우면 기본 도형으로 만든다")]
        [SerializeField] Transform lord;
        [Tooltip("영주가 서는 위치. 비우면 징세관 위치")]
        [SerializeField] Transform lordSpawn;
        [Tooltip("결전 카메라 위치·방향. 비우면 영주 앞에 자동 생성")]
        [SerializeField] Transform duelCameraAnchor;
        [SerializeField] float duelFieldOfView = 50f;
        [Tooltip("승리 때 부서질 창살. 비우면 CollectorBooth의 Bar_ 자식들")]
        [SerializeField] Transform[] bars = new Transform[0];

        [Header("크레딧")]
        [TextArea(8, 30)]
        [SerializeField] string credits =
            "<b>족쇄의 모루</b>\n\n" +
            "기획 · 개발\n<b>당신</b>\n\n" +
            "망치를 든 이\n<b>두린 잿손</b>\n\n" +
            "그라벤 영주\n<b>기본 캡슐</b>\n\n" +
            "징세관\n<b>또 다른 기본 캡슐</b>\n\n" +
            "불꽃\n<b>Particle System</b>\n\n" +
            "트윈\n<b>DOTween</b>\n\n" +
            "글자\n<b>TextMeshPro</b>\n\n\n" +
            "족쇄는 끊어졌고, 모루는 여전히 뜨겁다.\n\n\n플레이해 주셔서 고맙습니다.";

        // Unity는 컴포넌트 생성 중(정적·필드 초기화)에 네이티브 객체를 만들 수 없으므로 처음 쓸 때 만든다.
        static MaterialPropertyBlock _block;
        static MaterialPropertyBlock Block => _block ??= new MaterialPropertyBlock();

        EndgameUI _ui;
        SwordObject _champion;
        long _lordHp;
        int _hearts;
        int _round;
        bool _won;
        bool _fastForward;
        Vector3 _lordHome;
        Quaternion _lordHomeRot;
        Vector3 _awayFromPlayer = Vector3.right;
        Renderer[] _lordRenderers = new Renderer[0];
        Vector3 _collectorScale = Vector3.one;
        readonly List<(Transform bar, Transform parent, Vector3 pos, Quaternion rot)> _barHome = new List<(Transform, Transform, Vector3, Quaternion)>();
        bool _stageReady;

        GameLoopManager Game => GameLoopManager.Instance;

        void Start()
        {
            _ui = EndgameUI.Create(transform);
            if (Game != null) Game.DayStarted += OnDayStarted;
        }

        void OnDestroy()
        {
            if (Game != null) Game.DayStarted -= OnDayStarted;
            DOTween.timeScale = 1f;
        }

        void OnDayStarted(int day)
        {
            if (day == 1) ResetEndgame();
        }

        void Update()
        {
            if (Game == null || Game.IsPaused) return;
            if (Game.Phase == GamePhase.Duel && !_fastForward && (GameInput.PrimaryDown || GameInput.Confirm))
            {
                _fastForward = true;
                DOTween.timeScale = 2.5f;
                _ui.SetHint("빨리 감는 중…");
            }
            if (Game.Phase == GamePhase.Ending && GameInput.Restart) Game.RestartRun();
        }

        // ───────── 1. 마지막 밤 ─────────

        /// <summary>DayCycleManager가 마지막 날 정산 통과 직후 부른다.</summary>
        public void BeginFinalForge(SettlementResult lastDay)
        {
            Game.Days.SetPhase(GamePhase.FinalForge);
            Game.Days.AddCoal(finalForgeCoal);
            if (Game.Views != null) Game.Views.GoTo(ViewId.Forge, force: true);
            RelicVendingMachine vm = FindAnyObjectByType<RelicVendingMachine>();
            if (vm != null) vm.Restock();

            _ui.Banner("마지막 밤", $"오늘 밤 {lordName}이(가) 직접 온다.\n결전용 검을 만들어 상납대에 올리고 종을 쳐라. (석탄 +{finalForgeCoal})", 3.5f);
            Game.Toast($"마지막 밤 — 결전용 검을 만들어 상납대에 올리고 종을 치세요 (석탄 +{finalForgeCoal})");
        }

        // ───────── 2. 결전 ─────────

        /// <summary>마지막 밤에 종을 쳤을 때 (TributeSystem이 부른다).</summary>
        public void RequestDuel()
        {
            if (Game.Phase != GamePhase.FinalForge) return;
            if (Game.Anvil != null && Game.Anvil.InFrenzy)
            {
                Game.Toast("광열이 끝난 뒤에 종을 치세요");
                return;
            }

            SwordObject champion = PickChampion(out SwordSlotStation from);
            if (champion == null)
            {
                Game.Toast("상납대에 완성된 검을 올려 두세요 — 그 검으로 싸웁니다");
                return;
            }

            // 결전용 검을 손에 쥔다. 다른 검을 들고 있었다면 내려놓는다(사라짐).
            PlayerInteraction player = Game.Player;
            if (from != null) from.Remove(champion);
            if (player != null)
            {
                if (player.Held != null && player.Held != champion)
                {
                    SwordObject other = player.ReleaseFromHand();
                    Destroy(other.gameObject);
                }
                if (player.Held == champion) player.ReleaseFromHand();
                player.TakeIntoHand(champion);
            }

            _champion = champion;
            _hearts = Mathf.Clamp(baseHearts + CountVaultSwords(), 1, maxHearts);
            _lordHp = lordMaxHp;
            _round = 0;
            _won = false;
            _fastForward = false;

            PrepareStage();
            Game.Days.SetPhase(GamePhase.Duel);
            StartCoroutine(DuelRoutine());
        }

        SwordObject PickChampion(out SwordSlotStation from)
        {
            from = null;
            SwordObject best = null;
            long bestValue = -1;
            SwordSlotStation altar = Game.Tribute != null ? Game.Tribute.Altar : null;
            if (altar != null)
            {
                foreach (SwordObject s in altar.Swords)
                {
                    if (!s.IsFinished) continue;
                    long v = Game.ValueOf(s);
                    if (v > bestValue) { best = s; bestValue = v; from = altar; }
                }
            }
            SwordObject held = Game.Player != null ? Game.Player.Held : null;
            if (held != null && held.IsFinished && Game.ValueOf(held) > bestValue)
            {
                best = held;
                from = null;
            }
            return best;
        }

        static int CountVaultSwords()
        {
            int n = 0;
            foreach (SwordSlotStation s in FindObjectsByType<SwordSlotStation>(FindObjectsSortMode.None))
                if (s.Kind == SlotStationKind.Vault) n += s.Count;
            return n;
        }

        IEnumerator DuelRoutine()
        {
            CameraViewController views = Game.Views;
            BalanceConfig cfg = Game.Balance;
            if (views != null) views.Locked = true;
            HitStop.Reset();

            _ui.ShowDuel(lordName, _champion.DisplayName, lordMaxHp, _hearts, Mathf.Max(_hearts, 1));
            _ui.SetHint("클릭 또는 Enter: 빨리 감기");

            // ── 등장: 징세관이 물러나고 카메라가 창살 앞으로, 영주가 바닥에서 솟아오른다 ──
            Transform collector = Game.Tribute != null ? Game.Tribute.TaxCollector : null;
            if (collector != null) collector.DOScale(0f, 0.5f).SetEase(Ease.InBack);
            if (views != null && duelCameraAnchor != null) views.FlyTo(duelCameraAnchor, duelFieldOfView, 1.4f);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayBell(0.5f, 0.8f);

            lord.gameObject.SetActive(true);
            lord.SetPositionAndRotation(_lordHome + Vector3.down * 3f, _lordHomeRot);
            lord.DOMove(_lordHome, 1.6f).SetEase(Ease.OutCubic).SetDelay(0.4f);
            if (views != null) views.Shake(0.04f, 2f, 12);
            yield return Wait(2.2f);

            _ui.Log($"<color=#FF8A7A>{lordName}</color>: \"드워프 노예가 감히 내게 칼을 겨누는가.\"");
            yield return Wait(1.4f);

            int frenzyLeft = 0;
            float required = cfg.FrenzyRequired(_champion.FrenzyCount + 1, Game.Relics.FrenzyRequiredReduce);
            if (_champion.FrenzyGauge >= required)
            {
                frenzyLeft = frenzyRounds;
                _ui.Log($"검에 광열이 남아 있다! 처음 {frenzyRounds}합은 부러지지 않고 피해 ×{frenzyDamageMultiplier:0.#}");
                Feel(f => f.Play(FeelParticle.Frenzy, HandPoint()));
                yield return Wait(1.2f);
            }

            // ── 합 ──
            while (_lordHp > 0 && _hearts > 0 && _round < maxRounds)
            {
                _round++;
                bool frenzy = frenzyLeft > 0;
                if (frenzy) frenzyLeft--;
                Outcome o = RollDuelOutcome(cfg, frenzy);

                // 휘두르기
                Transform st = _champion.transform;
                st.DOKill(true);
                st.DOPunchRotation(new Vector3(0f, -35f, -75f), 0.35f, 1, 0f);
                st.DOPunchPosition(Camera.main != null ? Camera.main.transform.forward * 0.25f : Vector3.forward * 0.25f, 0.35f, 1, 0f);
                yield return Wait(0.15f);

                if (o == Outcome.Break)
                {
                    Vector3 at = st.position;
                    _champion.Shatter(at, whiteFlash: true);
                    _champion = null;
                    Feel(f => { f.Play(FeelParticle.Debris, at); f.Play(FeelParticle.Smoke, at); });
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayCrash();
                    if (views != null) views.Shake(0.15f, 0.5f, 30);
                    HitStop.Play(0.08f);
                    _ui.Log("<color=#FF5A4A>검이 부러졌다!</color>");
                    _hearts = 0;
                    yield return Wait(1.2f);
                    break;
                }

                float mult = o == Outcome.Great ? greatMultiplier
                    : o == Outcome.Success ? successMultiplier
                    : o == Outcome.Hold ? holdMultiplier
                    : damageMultiplier;
                if (frenzy) mult *= frenzyDamageMultiplier;
                long damage = (long)Mathf.Round(damagePerLevel * Mathf.Max(1, _champion.Level) * (1f + _champion.Quality) * mult);
                _lordHp -= damage;
                PlayLordHit(o, damage);
                _ui.SetLordHp(_lordHp, lordMaxHp);

                if (o == Outcome.Damage)
                {
                    _champion.AddLevel(-levelLossOnDamage);
                    _ui.Log($"{_round}합 — {ForgeRules.NameOf(o)}: 피해 {damage:N0}, 검이 상했다 ({_champion.DisplayName})");
                }
                else
                {
                    _ui.Log($"{_round}합 — {ForgeRules.NameOf(o)}{(frenzy ? " (광열)" : "")}: 피해 <b>{damage:N0}</b>");
                }

                if (_lordHp <= 0)
                {
                    _won = true;
                    break;
                }
                yield return Wait(0.4f);

                // 영주의 반격: 유지·손상이면 맞고, 성공·대성공이면 막아낸다
                if (o == Outcome.Hold || o == Outcome.Damage)
                {
                    lord.DOKill(true);
                    lord.position = _lordHome;
                    lord.DOPunchPosition(-_awayFromPlayer * 0.8f, 0.45f, 3, 0.4f);
                    yield return Wait(0.18f);
                    _hearts--;
                    _ui.SetHearts(_hearts);
                    _ui.Flash(new Color(0.8f, 0.05f, 0.05f), 0.45f, 0.5f);
                    if (views != null) views.Shake(0.12f, 0.4f, 25);
                    if (AudioManager.Instance != null) AudioManager.Instance.PlayCrash(0.7f, 0.6f);
                    _ui.Log($"<color=#FF8A7A>{lordName}의 반격!</color> 체력 −1");
                }
                else
                {
                    Vector3 mid = Vector3.Lerp(HandPoint(), LordChest(), 0.5f);
                    Feel(f => { f.Play(FeelParticle.Sparks, mid); f.Text(mid + Vector3.up * 0.2f, "PARRY", new Color(0.6f, 0.85f, 1f), 1.1f); });
                }

                yield return Wait(roundInterval);
            }

            if (_round >= maxRounds && _lordHp > 0 && _hearts > 0) _ui.Log("기력이 다했다…");

            DOTween.timeScale = 1f;
            _fastForward = false;
            if (_won) yield return VictoryRoutine();
            else yield return DefeatRoutine();
        }

        Outcome RollDuelOutcome(BalanceConfig cfg, bool frenzy)
        {
            System.Random rng = Game.Rng;
            RelicManager relics = Game.Relics;
            const float duelHeat = 70f; // 결전은 늘 '적정' 온도로 본다
            HeatZone zone = cfg.ZoneOf(duelHeat);

            if (!frenzy && rng.NextDouble() * 100d < breakChancePercent)
            {
                Outcome guarded = relics.ConvertOutcome(Outcome.Break, zone, false, rng, out _);
                return guarded;
            }

            OutcomeChances c = ForgeRules.Resolve(cfg, _champion.Level, duelHeat, relics.ChanceModsFor(zone, frenzy), frenzy);
            double total = c.Damage + c.Hold + c.Success + c.Great;
            double r = rng.NextDouble() * total;
            Outcome o;
            if (r < c.Damage) o = Outcome.Damage;
            else if (r < c.Damage + c.Hold) o = Outcome.Hold;
            else if (r < c.Damage + c.Hold + c.Success) o = Outcome.Success;
            else o = Outcome.Great;
            return relics.ConvertOutcome(o, zone, frenzy, rng, out _);
        }

        void PlayLordHit(Outcome o, long damage)
        {
            Vector3 chest = LordChest();
            string tag = o == Outcome.Great ? "GREAT!" : o == Outcome.Success ? "SUCCESS" : o == Outcome.Hold ? "HOLD" : "DAMAGE";
            Color color = ForgeRules.ColorOf(o);
            float size = o == Outcome.Great ? 1.6f : 1.2f;

            Feel(f =>
            {
                f.Play(o == Outcome.Great ? FeelParticle.GreatBurst : FeelParticle.Sparks, chest);
                if (o == Outcome.Damage) f.Play(FeelParticle.Smoke, chest);
                f.Text(chest + Vector3.up * 0.5f, $"-{damage:N0} {tag}", color, size);
            });
            if (AudioManager.Instance != null) AudioManager.Instance.PlayDuelHit(o, _round);
            if (o == Outcome.Great)
            {
                HitStop.Play(0.05f);
                if (Game.Views != null) Game.Views.Shake(0.07f, 0.3f);
            }

            // 영주가 움찔하며 하얗게 번쩍
            lord.DOKill(true);
            lord.position = _lordHome;
            lord.DOShakePosition(0.3f, o == Outcome.Great ? 0.18f : 0.08f, 20, 90f, false, true)
                .OnComplete(() => lord.position = _lordHome);
            FlashLord(o == Outcome.Great ? 5f : 2f, 0.15f);
        }

        // ───────── 3. 엔딩 ─────────

        IEnumerator VictoryRoutine()
        {
            CameraViewController views = Game.Views;
            _ui.Log($"<color=#FFCC4D>{lordName}이(가) 무너진다!</color>");
            if (AudioManager.Instance != null) AudioManager.Instance.PlayVictory();
            _ui.Flash(Color.white, 0.9f, 1.2f);
            if (views != null) views.Shake(0.2f, 1.2f, 30);
            Feel(f => { f.Play(FeelParticle.GreatBurst, LordChest()); f.Play(FeelParticle.Debris, LordChest()); });

            // 슬로모션
            Time.timeScale = 0.3f;

            // 영주가 플레이어 반대쪽으로 쓰러진다
            Vector3 axis = Vector3.Cross(Vector3.up, _awayFromPlayer);
            lord.DOKill(true);
            lord.DORotateQuaternion(Quaternion.AngleAxis(85f, axis) * _lordHomeRot, 1.4f).SetEase(Ease.InQuad).SetUpdate(true);
            lord.DOMove(_lordHome + _awayFromPlayer * 0.6f + Vector3.down * 0.4f, 1.4f).SetEase(Ease.InQuad).SetUpdate(true);

            // 창살이 부서져 날아간다 (물리)
            foreach (Transform bar in bars)
            {
                if (bar == null) continue;
                bar.SetParent(null, true);
                if (bar.GetComponent<Collider>() == null) bar.gameObject.AddComponent<CapsuleCollider>();
                Rigidbody rb = bar.GetComponent<Rigidbody>();
                if (rb == null) rb = bar.gameObject.AddComponent<Rigidbody>();
                rb.mass = 2f;
                Vector3 push = _awayFromPlayer * Random.Range(2f, 5f) + Vector3.up * Random.Range(1f, 3f) + Random.insideUnitSphere;
                rb.AddForce(push * rb.mass, ForceMode.Impulse);
                rb.AddTorque(Random.insideUnitSphere * 3f, ForceMode.Impulse);
            }

            yield return Wait(1.6f);
            Time.timeScale = 1f;
            _ui.HideDuel();
            _ui.Banner("족쇄를 끊었다", "드워프의 망치가 영주를 꺾었다", 2.2f);
            yield return Wait(3.2f);

            ShowEnding(true);
        }

        IEnumerator DefeatRoutine()
        {
            CameraViewController views = Game.Views;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayDefeat();
            _ui.Log($"<color=#FF5A4A>쓰러졌다…</color>");

            // 1인칭 시점이 옆으로 기울며 바닥으로 무너진다
            if (views != null)
            {
                Transform rig = views.transform;
                rig.DOKill();
                rig.DOMove(rig.position + Vector3.down * 1.1f, 1.4f).SetEase(Ease.InQuad).SetUpdate(true);
                rig.DORotateQuaternion(rig.rotation * Quaternion.Euler(-10f, 0f, 70f), 1.4f).SetEase(Ease.InQuad).SetUpdate(true);
            }
            _ui.FadeTo(new Color(0.35f, 0f, 0f), 0.75f, 1.8f);
            yield return Wait(2.2f);
            _ui.HideDuel();
            yield return Wait(0.4f);

            ShowEnding(false);
        }

        void ShowEnding(bool won)
        {
            Game.Days.SetPhase(GamePhase.Ending);
            string swordName = _champion != null ? _champion.DisplayName : "부러진 검";
            string stats =
                $"버틴 날 {Game.Day}일 · 결전 {_round}합 · 남은 체력 {Mathf.Max(0, _hearts)}\n" +
                $"결전의 검: {swordName}\n" +
                $"유물 {Game.Relics.Owned.Count}개 · 영주 남은 체력 {System.Math.Max(0, _lordHp):N0} / {lordMaxHp:N0}";

            if (won)
            {
                _ui.ShowEnding("족쇄를 끊다", new Color(1f, 0.8f, 0.35f),
                    $"{lordName}은(는) 쓰러졌고, 창살은 무너졌다.\n두린 잿손은 처음으로 대장간 문을 나선다.",
                    stats, credits, () => Game.RestartRun());
            }
            else
            {
                _ui.ShowEnding("족쇄는 그대로", new Color(1f, 0.4f, 0.35f),
                    $"{lordName}은(는) 부러진 검을 내려다보며 웃었다.\n내일도 모루는 뜨거울 것이다.",
                    stats, "<b>족쇄의 모루</b>\n\n다시 망치를 들어라.\n\n\n" + credits, () => Game.RestartRun());
            }
        }

        // ───────── 무대 준비 / 초기화 ─────────

        void PrepareStage()
        {
            if (_stageReady) return;
            _stageReady = true;

            Transform booth = GameObject.Find("CollectorBooth") != null ? GameObject.Find("CollectorBooth").transform : null;
            Transform collector = Game.Tribute != null ? Game.Tribute.TaxCollector : null;
            if (collector != null) _collectorScale = collector.localScale;

            Vector3 spawn;
            if (lordSpawn != null) spawn = lordSpawn.position;
            else if (collector != null) spawn = collector.position;
            else if (booth != null) spawn = booth.TransformPoint(new Vector3(0.9f, 0f, 0f));
            else spawn = new Vector3(3.9f, 0f, 0f);
            spawn.y = 0f;

            // 플레이어(방 가운데)에서 영주 쪽 방향
            Vector3 toLord = spawn - new Vector3(0f, 0f, 0f);
            toLord.y = 0f;
            _awayFromPlayer = toLord.sqrMagnitude > 0.01f ? toLord.normalized : Vector3.right;

            if (lord == null) lord = BuildLord(spawn);
            _lordHome = spawn;
            _lordHomeRot = Quaternion.LookRotation(-_awayFromPlayer, Vector3.up);
            lord.SetPositionAndRotation(spawn, _lordHomeRot);
            _lordRenderers = lord.GetComponentsInChildren<Renderer>(true);
            lord.gameObject.SetActive(false);

            if (duelCameraAnchor == null)
            {
                duelCameraAnchor = new GameObject("DuelCameraAnchor").transform;
                Vector3 camPos = spawn - _awayFromPlayer * 2.4f + Vector3.up * 1.45f;
                duelCameraAnchor.position = camPos;
                duelCameraAnchor.rotation = Quaternion.LookRotation(LordChest(spawn) - camPos, Vector3.up);
            }

            if ((bars == null || bars.Length == 0) && booth != null)
            {
                var found = new List<Transform>();
                foreach (Transform child in booth)
                    if (child.name.StartsWith("Bar_")) found.Add(child);
                bars = found.ToArray();
            }
            _barHome.Clear();
            foreach (Transform b in bars)
                if (b != null) _barHome.Add((b, b.parent, b.localPosition, b.localRotation));
        }

        /// <summary>기본 도형으로 만든 인간 영주: 붉은 망토, 왕관, 큰 검.</summary>
        Transform BuildLord(Vector3 at)
        {
            var root = new GameObject("Lord (Placeholder)").transform;
            root.position = at;
            var block = new MaterialPropertyBlock();
            void Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Color color, Color emission)
            {
                GameObject p = RuntimeMaterials.Primitive(type, name, root);
                p.transform.localPosition = pos;
                p.transform.localScale = scale;
                RuntimeMaterials.Apply(p.GetComponent<Renderer>(), block, color, emission);
            }
            Part(PrimitiveType.Capsule, "Robe", new Vector3(0f, 1.3f, 0f), new Vector3(1.0f, 1.3f, 1.0f), new Color(0.45f, 0.06f, 0.08f), Color.black);
            Part(PrimitiveType.Cube, "Armor", new Vector3(0f, 1.75f, 0.25f), new Vector3(0.75f, 0.7f, 0.3f), new Color(0.35f, 0.35f, 0.38f), Color.black);
            Part(PrimitiveType.Sphere, "Head", new Vector3(0f, 2.85f, 0f), Vector3.one * 0.5f, new Color(0.85f, 0.68f, 0.55f), Color.black);
            Part(PrimitiveType.Cylinder, "Crown", new Vector3(0f, 3.15f, 0f), new Vector3(0.42f, 0.08f, 0.42f), new Color(0.95f, 0.75f, 0.2f), new Color(0.3f, 0.2f, 0f));
            Part(PrimitiveType.Cube, "Greatsword", new Vector3(0.65f, 1.6f, 0.3f), new Vector3(0.1f, 1.6f, 0.18f), new Color(0.6f, 0.62f, 0.66f), Color.black);
            Part(PrimitiveType.Sphere, "EyeL", new Vector3(-0.1f, 2.9f, 0.22f), Vector3.one * 0.07f, Color.black, new Color(1f, 0.2f, 0.1f) * 3f);
            Part(PrimitiveType.Sphere, "EyeR", new Vector3(0.1f, 2.9f, 0.22f), Vector3.one * 0.07f, Color.black, new Color(1f, 0.2f, 0.1f) * 3f);
            return root;
        }

        void FlashLord(float intensity, float duration)
        {
            float k = 1f;
            DOTween.To(() => k, v =>
            {
                k = v;
                foreach (Renderer r in _lordRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(Block);
                    Color baseE = r.name.StartsWith("Eye") ? new Color(1f, 0.2f, 0.1f) * 3f : Color.black;
                    Block.SetColor(RuntimeMaterials.EmissionColorId, Color.Lerp(baseE, Color.white * intensity, k));
                    r.SetPropertyBlock(Block);
                }
            }, 0f, duration).SetLink(lord.gameObject);
        }

        /// <summary>새 런(1일차)이 시작되면 무대와 화면을 원래대로.</summary>
        public void ResetEndgame()
        {
            StopAllCoroutines();
            DOTween.timeScale = 1f;
            Time.timeScale = 1f;
            HitStop.Reset();
            _fastForward = false;
            if (_ui != null) _ui.HideAll();
            if (Game != null && Game.Views != null) Game.Views.Locked = false;

            if (lord != null)
            {
                lord.DOKill();
                lord.SetPositionAndRotation(_lordHome, _lordHomeRot);
                lord.gameObject.SetActive(false);
            }

            foreach (var (bar, parent, pos, rot) in _barHome)
            {
                if (bar == null) continue;
                Rigidbody rb = bar.GetComponent<Rigidbody>();
                if (rb != null) Destroy(rb);
                bar.SetParent(parent, false);
                bar.localPosition = pos;
                bar.localRotation = rot;
            }

            Transform collector = Game != null && Game.Tribute != null ? Game.Tribute.TaxCollector : null;
            if (collector != null && _stageReady)
            {
                collector.DOKill();
                collector.localScale = _collectorScale;
            }
            _champion = null;
        }

        // ───────── 도우미 ─────────

        Vector3 LordChest() => LordChest(_lordHome);
        static Vector3 LordChest(Vector3 home) => home + Vector3.up * 1.9f;

        Vector3 HandPoint()
        {
            if (_champion != null) return _champion.transform.position;
            Camera cam = Camera.main;
            return cam != null ? cam.transform.position + cam.transform.forward * 0.6f : Vector3.up * 1.5f;
        }

        static void Feel(System.Action<GameFeelManager> action)
        {
            if (GameFeelManager.Instance != null) action(GameFeelManager.Instance);
        }

        /// <summary>실제 시간 기준 대기 (빨리 감기 중엔 더 짧게).</summary>
        IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                // 일시정지 중에는 기다리는 시간도 멈춘다
                if (Game == null || !Game.IsPaused) t += Time.unscaledDeltaTime * (_fastForward ? 2.5f : 1f);
                yield return null;
            }
        }
    }
}
