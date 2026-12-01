using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Smithy.EditorTools
{
    /// <summary>
    /// 메뉴 Smithy:
    ///  0. 전체 씬 자동 구성         — 방, 카메라 리그, 대장간·자판기·상납 구역, 매니저, HUD, 조명을 한 번에 (처음 한 번)
    ///  1. 샘플 유물 에셋 만들기     — Assets/Data/Relics에 RelicData 12개 생성 + 씬의 RelicManager에 연결
    ///  2. BalanceConfig 에셋 만들기 — Assets/Data/BalanceConfig.asset 생성 + GameLoopManager에 연결
    ///  3. 자판기·상납대·종 배치     — 기본 도형으로 상점·상납 구역을 만들고 컴포넌트를 모두 연결
    ///  4. 타격감·사운드·결전 매니저 — Systems에 GameFeelManager · AudioManager · EndgameManager 추가
    ///  5. 대장간 조명 연출 적용     — 어두운 환경광, 안개, DOTween으로 일렁이는 화덕 불빛, 모루 보조광
    ///  6. 빌드 설정 적용            — 씬 등록, 해상도·창 모드, 빌드에 필요한 셰이더용 Resources 머티리얼
    /// </summary>
    public static class SmithySetupMenu
    {
        const string DataFolder = "Assets/Data";
        const string RelicFolder = "Assets/Data/Relics";
        const string MaterialFolder = "Assets/Materials/Placeholder";

        // ───────── 0. 전체 씬 ─────────

        [MenuItem("Smithy/0. 전체 씬 자동 구성 (처음 한 번)", priority = 0)]
        public static void BuildWholeScene()
        {
            if (!EditorUtility.DisplayDialog("Smithy",
                    "지금 열린 씬에 방, 카메라 리그, 대장간·자판기·상납 구역, 매니저, HUD, 조명을 만듭니다.\n" +
                    "같은 이름의 오브젝트가 있으면 지우고 새로 만듭니다. 계속할까요?", "만들기", "취소"))
                return;

            Mats m = Mats.Create();
            BuildRoom(m);
            BuildCameraRig();
            BuildForgeZone(m);
            BuildShopAndTribute();        // 자판기·상납대·종·보관대 + Systems + HUD + 상점/상납 뷰
            CreateSampleRelics();         // 유물 에셋 12개 + RelicManager 연결
            AddFeelAudioEndgame();        // 타격감·사운드·결전 매니저
            ApplyForgeLighting();         // 어두운 조명 + 일렁이는 화덕 불빛
            AssignKoreanFontIfFound();

            Camera cam = Camera.main;
            if (cam != null) EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);
            Debug.Log("[Smithy] 전체 씬을 만들었습니다. Ctrl+S로 저장한 뒤 ▶를 누르세요. " +
                      "HUD 오브젝트의 Font 칸에 한글 TMP 폰트가 비어 있으면 한글이 네모로 나옵니다.");
        }

        static void BuildRoom(Mats m)
        {
            GameObject room = Root("Room", Vector3.zero, Quaternion.identity);
            Prim(PrimitiveType.Plane, "Floor", room.transform, Vector3.zero, new Vector3(0.8f, 1f, 0.8f), m.Floor, keepCollider: true);
            Prim(PrimitiveType.Cube, "Ceiling", room.transform, new Vector3(0f, 3f, 0f), new Vector3(8f, 0.1f, 8f), m.Stone, keepCollider: true);
            Prim(PrimitiveType.Cube, "Wall_N", room.transform, new Vector3(0f, 1.5f, 4f), new Vector3(8f, 3f, 0.2f), m.Stone, keepCollider: true);
            Prim(PrimitiveType.Cube, "Wall_S", room.transform, new Vector3(0f, 1.5f, -4f), new Vector3(8f, 3f, 0.2f), m.Stone, keepCollider: true);
            Prim(PrimitiveType.Cube, "Wall_W", room.transform, new Vector3(-4f, 1.5f, 0f), new Vector3(0.2f, 3f, 8f), m.Stone, keepCollider: true);
            Prim(PrimitiveType.Cube, "Wall_E", room.transform, new Vector3(4f, 1.5f, 0f), new Vector3(0.2f, 3f, 8f), m.Stone, keepCollider: true);
            foreach (Transform t in room.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
        }

        /// <summary>CameraRig(CameraViewController) → ShakePivot → Main Camera(PlayerInteraction) → HandAnchor</summary>
        static void BuildCameraRig()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                Undo.RegisterCreatedObjectUndo(camGo, "Create Camera");
                cam = camGo.GetComponent<Camera>();
            }

            CameraViewController existing = Object.FindAnyObjectByType<CameraViewController>();
            if (existing != null && existing.name != "CameraRig")
                Debug.LogWarning("[Smithy] 다른 CameraViewController가 이미 있습니다. 새 CameraRig와 겹치지 않게 지워 주세요.", existing);

            // 다시 실행할 때: 예전 CameraRig를 지우기 전에 카메라를 꺼내 둔다
            if (cam.transform.root.name == "CameraRig") Undo.SetTransformParent(cam.transform, null, "Unparent Camera");

            GameObject rig = Root("CameraRig", new Vector3(0f, 1.55f, -0.2f), Quaternion.Euler(28f, 0f, 0f));
            Transform shake = Empty("ShakePivot", rig.transform, Vector3.zero);
            Undo.SetTransformParent(cam.transform, shake, "Parent Camera");
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.05f;

            if (cam.GetComponent<PlayerInteraction>() == null) Undo.AddComponent<PlayerInteraction>(cam.gameObject);
            Transform hand = cam.transform.Find("HandAnchor");
            if (hand == null)
            {
                hand = new GameObject("HandAnchor").transform;
                hand.SetParent(cam.transform, false);
                hand.localPosition = new Vector3(0.28f, -0.22f, 0.55f);
                hand.localRotation = Quaternion.Euler(10f, -20f, 0f);
            }
            SetRef(cam.GetComponent<PlayerInteraction>(), "handAnchor", hand);

            var cvc = rig.AddComponent<CameraViewController>();
            SetRef(cvc, "targetCamera", cam);
            SetRef(cvc, "shakePivot", shake);

            // URP 카메라 후처리(Bloom) 켜기 — URP 타입을 직접 참조하지 않고 직렬화 필드로 설정
            Component urpData = cam.GetComponent("UniversalAdditionalCameraData");
            if (urpData != null)
            {
                var so = new SerializedObject(urpData);
                SerializedProperty pp = so.FindProperty("m_RenderPostProcessing");
                if (pp != null)
                {
                    pp.boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 뷰 앵커 (대장간·자판기·상납)
            GameObject anchors = Root("ViewAnchors", Vector3.zero, Quaternion.identity);
            anchors.name = "ViewAnchors";
            EnsureViewAnchors();
        }

        static void BuildForgeZone(Mats m)
        {
            // ── 화덕 + 풀무 ──
            GameObject furnace = Root("Furnace", new Vector3(-1.3f, 0f, 2.4f), Quaternion.identity);
            var fCol = furnace.AddComponent<BoxCollider>();
            fCol.center = new Vector3(0f, 0.75f, 0f);
            fCol.size = new Vector3(1.2f, 1.5f, 1.0f);
            Prim(PrimitiveType.Cube, "Body", furnace.transform, new Vector3(0f, 0.6f, 0f), new Vector3(1.1f, 1.2f, 0.9f), m.Stone);
            GameObject mouth = Prim(PrimitiveType.Cube, "Mouth", furnace.transform, new Vector3(0f, 0.55f, -0.46f), new Vector3(0.5f, 0.35f, 0.02f), m.Fire);
            Prim(PrimitiveType.Cube, "Chimney", furnace.transform, new Vector3(0f, 1.9f, 0.2f), new Vector3(0.4f, 1.4f, 0.4f), m.Stone);
            Transform fSlot = Empty("SwordSlot", furnace.transform, new Vector3(0f, 0.55f, -0.75f));
            fSlot.localRotation = Quaternion.Euler(0f, -90f, 0f); // 날(+X)이 화구 안쪽(+Z)을 향하게
            Transform fireLightT = Empty("FireLight", furnace.transform, new Vector3(0f, 0.6f, -0.8f));
            Light fire = fireLightT.gameObject.AddComponent<Light>();
            fire.type = LightType.Point;
            fire.color = new Color(1f, 0.45f, 0.12f);
            fire.intensity = 2.2f;
            fire.range = 7f;
            var furnaceCtrl = furnace.AddComponent<FurnaceController>();
            SetEnum(furnaceCtrl, "view", (int)ViewId.Forge);
            SetRef(furnaceCtrl, "swordSlot", fSlot);
            SetRef(furnaceCtrl, "fireLight", fire);
            SetRef(furnaceCtrl, "mouthRenderer", mouth.GetComponent<Renderer>());

            GameObject bellows = Prim(PrimitiveType.Cylinder, "Bellows", furnace.transform, new Vector3(0.85f, 0.35f, -0.3f), new Vector3(0.35f, 0.12f, 0.35f), m.Wood, keepCollider: true);
            var bellowsCtrl = bellows.AddComponent<BellowsHandle>();
            SetEnum(bellowsCtrl, "view", (int)ViewId.Forge);
            SetRef(bellowsCtrl, "furnace", furnaceCtrl);

            // ── 모루 + 망치 ──
            GameObject anvil = Root("Anvil", new Vector3(0f, 0f, 1.3f), Quaternion.identity);
            var aCol = anvil.AddComponent<BoxCollider>();
            aCol.center = new Vector3(0f, 0.45f, 0f);
            aCol.size = new Vector3(0.8f, 0.9f, 0.35f);
            Prim(PrimitiveType.Cube, "Base", anvil.transform, new Vector3(0f, 0.15f, 0f), new Vector3(0.55f, 0.3f, 0.35f), m.Iron);
            Prim(PrimitiveType.Cube, "Waist", anvil.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.3f, 0.3f, 0.2f), m.Iron);
            Prim(PrimitiveType.Cube, "Top", anvil.transform, new Vector3(0f, 0.68f, 0f), new Vector3(0.7f, 0.16f, 0.25f), m.Iron);
            GameObject horn = Prim(PrimitiveType.Cylinder, "Horn", anvil.transform, new Vector3(-0.45f, 0.7f, 0f), new Vector3(0.12f, 0.12f, 0.12f), m.Iron);
            horn.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Transform aSlot = Empty("SwordSlot", anvil.transform, new Vector3(-0.15f, 0.77f, 0f));
            // 망치: 손잡이 끝(회전축)이 모루 앞쪽 위. 로컬 X축으로 돌며 +Z 쪽 머리가 검을 친다.
            Transform pivot = Empty("HammerPivot", anvil.transform, new Vector3(0.05f, 0.9f, -0.5f));
            pivot.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            GameObject handle = Prim(PrimitiveType.Cylinder, "Handle", pivot, new Vector3(0f, 0f, 0.23f), new Vector3(0.04f, 0.23f, 0.04f), m.Wood);
            handle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prim(PrimitiveType.Cube, "Head", pivot, new Vector3(0f, 0f, 0.48f), new Vector3(0.2f, 0.09f, 0.1f), m.Iron);
            Transform spark = Empty("SparkPoint", anvil.transform, new Vector3(0.05f, 0.8f, 0f));
            var anvilCtrl = anvil.AddComponent<AnvilController>();
            SetEnum(anvilCtrl, "view", (int)ViewId.Forge);
            SetRef(anvilCtrl, "swordSlot", aSlot);
            SetRef(anvilCtrl, "hammerPivot", pivot);
            SetRef(anvilCtrl, "sparkPoint", spark);

            // ── 담금질통 ──
            GameObject quench = Root("QuenchTub", new Vector3(1.3f, 0f, 1.8f), Quaternion.identity);
            var qCol = quench.AddComponent<CapsuleCollider>();
            qCol.center = new Vector3(0f, 0.35f, 0f);
            qCol.radius = 0.33f;
            qCol.height = 0.7f;
            Prim(PrimitiveType.Cylinder, "Tub", quench.transform, new Vector3(0f, 0.3f, 0f), new Vector3(0.6f, 0.3f, 0.6f), m.Wood);
            GameObject water = Prim(PrimitiveType.Cylinder, "Water", quench.transform, new Vector3(0f, 0.58f, 0f), new Vector3(0.55f, 0.01f, 0.55f), m.Water);
            var quenchCtrl = quench.AddComponent<QuenchTub>();
            SetEnum(quenchCtrl, "view", (int)ViewId.Forge);
            SetRef(quenchCtrl, "water", water.transform);

            // ── 철괴 상자 ──
            GameObject crate = Root("IronCrate", new Vector3(-1.2f, 0f, 1.2f), Quaternion.identity);
            var cCol = crate.AddComponent<BoxCollider>();
            cCol.center = new Vector3(0f, 0.25f, 0f);
            cCol.size = new Vector3(0.65f, 0.5f, 0.45f);
            Prim(PrimitiveType.Cube, "Crate", crate.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.6f, 0.4f, 0.4f), m.Wood);
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Cube, $"Ingot_{i}", crate.transform, new Vector3(-0.15f + i * 0.15f, 0.43f, 0f), new Vector3(0.1f, 0.05f, 0.25f), m.Iron);
            Transform spawn = Empty("SpawnPoint", crate.transform, new Vector3(0f, 0.6f, 0f));
            var crateCtrl = crate.AddComponent<IronCrate>();
            SetEnum(crateCtrl, "view", (int)ViewId.Forge);
            SetRef(crateCtrl, "spawnPoint", spawn);

            // ── 거치대 (미완성 검을 다음 날로) ──
            GameObject rack = Root("SwordRack", new Vector3(1.6f, 0.9f, 3.0f), Quaternion.identity);
            var rCol = rack.AddComponent<BoxCollider>();
            rCol.size = new Vector3(1.0f, 1.1f, 0.25f);
            Prim(PrimitiveType.Cube, "Board", rack.transform, new Vector3(0f, -0.45f, 0.05f), new Vector3(1.0f, 0.08f, 0.2f), m.Wood);
            var rackSlots = new List<Transform>();
            for (int i = 0; i < 2; i++)
            {
                Transform s = Empty($"Slot_{i}", rack.transform, new Vector3(-0.2f + i * 0.4f, -0.35f, 0f));
                s.localRotation = Quaternion.Euler(0f, 0f, 90f); // 세워서 건다
                rackSlots.Add(s);
            }
            var rackCtrl = rack.AddComponent<SwordSlotStation>();
            SetEnum(rackCtrl, "view", (int)ViewId.Forge);
            SetEnum(rackCtrl, "kind", (int)SlotStationKind.Rack);
            SetRefArray(rackCtrl, "slots", rackSlots.ToArray());
        }

        /// <summary>프로젝트에 한글용으로 보이는 TMP 폰트 에셋이 있으면 HUD에 넣는다 (LiberationSans 제외).</summary>
        static void AssignKoreanFontIfFound()
        {
            ForgeHud hud = Object.FindAnyObjectByType<ForgeHud>();
            if (hud == null) return;
            var so = new SerializedObject(hud);
            SerializedProperty fontProp = so.FindProperty("font");
            if (fontProp == null || fontProp.objectReferenceValue != null) return;
            foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("LiberationSans")) continue;
                var font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(path);
                if (font == null) continue;
                fontProp.objectReferenceValue = font;
                so.ApplyModifiedProperties();
                Debug.Log($"[Smithy] HUD 폰트로 {path}를 연결했습니다.");
                return;
            }
            Debug.LogWarning("[Smithy] 한글 TMP 폰트 에셋을 찾지 못했습니다. 한글 .ttf로 Font Asset을 만들어 HUD의 Font 칸에 넣으세요.", hud);
        }

        // ───────── 1. 유물 에셋 ─────────

        [MenuItem("Smithy/1. 샘플 유물 에셋 만들기", priority = 1)]
        public static void CreateSampleRelics()
        {
            EnsureFolder(RelicFolder);
            var assets = new List<RelicData>();
            foreach (RelicData sample in RelicData.CreateSamples())
            {
                string path = $"{RelicFolder}/{sample.id}.asset";
                RelicData existing = AssetDatabase.LoadAssetAtPath<RelicData>(path);
                if (existing != null)
                {
                    Object.DestroyImmediate(sample);
                    assets.Add(existing);
                    continue;
                }
                AssetDatabase.CreateAsset(sample, path);
                assets.Add(sample);
            }
            AssetDatabase.SaveAssets();

            RelicManager manager = Object.FindAnyObjectByType<RelicManager>();
            if (manager != null)
            {
                var so = new SerializedObject(manager);
                SerializedProperty pool = so.FindProperty("relicPool");
                pool.arraySize = assets.Count;
                for (int i = 0; i < assets.Count; i++) pool.GetArrayElementAtIndex(i).objectReferenceValue = assets[i];
                so.ApplyModifiedProperties();
                MarkDirty(manager.gameObject);
                Debug.Log($"[Smithy] 유물 {assets.Count}개를 {RelicFolder}에 만들고 RelicManager에 연결했습니다.", manager);
            }
            else
            {
                Debug.Log($"[Smithy] 유물 {assets.Count}개를 {RelicFolder}에 만들었습니다. 씬에 RelicManager가 없어서 연결은 하지 않았습니다 (3번 메뉴가 만들어 줍니다).");
            }
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Object>(RelicFolder);
        }

        // ───────── 2. BalanceConfig ─────────

        [MenuItem("Smithy/2. BalanceConfig 에셋 만들기", priority = 2)]
        public static void CreateBalanceConfig()
        {
            EnsureFolder(DataFolder);
            string path = $"{DataFolder}/BalanceConfig.asset";
            BalanceConfig cfg = AssetDatabase.LoadAssetAtPath<BalanceConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<BalanceConfig>();
                AssetDatabase.CreateAsset(cfg, path);
                AssetDatabase.SaveAssets();
            }
            GameLoopManager game = Object.FindAnyObjectByType<GameLoopManager>();
            if (game != null)
            {
                SetRef(game, "balance", cfg);
                MarkDirty(game.gameObject);
            }
            Selection.activeObject = cfg;
            Debug.Log($"[Smithy] {path} 준비 완료{(game != null ? " — GameLoopManager에 연결했습니다." : ".")}");
        }

        // ───────── 3. 자판기 · 상납대 · 종 ─────────

        [MenuItem("Smithy/3. 자판기·상납대·종 배치 (기본 도형)", priority = 3)]
        public static void BuildShopAndTribute()
        {
            Mats mats = Mats.Create();

            GameObject systems = EnsureSystems();
            EnsureHud();
            EnsureViewAnchors();

            GameObject machine = BuildVendingMachine(mats);
            BuildTributeZone(mats, systems);

            // 유물 에셋이 이미 있으면 연결
            if (AssetDatabase.IsValidFolder(RelicFolder)) CreateSampleRelics();

            Selection.activeGameObject = machine;
            EditorSceneManager.MarkSceneDirty(machine.scene);
            Debug.Log("[Smithy] 자판기·상납대·종을 배치했습니다. 씬을 저장한 뒤 ▶ 플레이하세요.");
        }

        // ───────── 4. 타격감 · 사운드 · 결전 ─────────

        [MenuItem("Smithy/4. 타격감·사운드·결전 매니저 추가", priority = 4)]
        public static void AddFeelAudioEndgame()
        {
            GameObject systems = EnsureSystems();
            if (Object.FindAnyObjectByType<GameFeelManager>() == null) Undo.AddComponent<GameFeelManager>(systems);
            if (Object.FindAnyObjectByType<AudioManager>() == null) Undo.AddComponent<AudioManager>(systems);
            if (Object.FindAnyObjectByType<EndgameManager>() == null) Undo.AddComponent<EndgameManager>(systems);
            MarkDirty(systems);
            Selection.activeGameObject = systems;
            Debug.Log("[Smithy] Systems에 GameFeelManager · AudioManager · EndgameManager를 붙였습니다. 파티클 프리팹·효과음은 비워 두면 기본값을 씁니다.", systems);
        }

        // ───────── 5. 조명 ─────────

        [MenuItem("Smithy/5. 대장간 조명 연출 적용", priority = 5)]
        public static void ApplyForgeLighting()
        {
            // 환경광: 거의 꺼진 어두운 붉은 갈색 → 불빛이 닿는 곳만 살아난다
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.10f, 0.09f, 0.11f);
            RenderSettings.ambientEquatorColor = new Color(0.07f, 0.05f, 0.045f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.02f, 0.02f);
            // 안개: 방 구석이 어둠에 묻힌다
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.035f, 0.025f, 0.02f);
            RenderSettings.fogDensity = 0.07f;
            RenderSettings.reflectionIntensity = 0.4f;

            // 해·달빛(Directional)은 약하고 푸르게: 창틈으로 드는 밤빛
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                Undo.RecordObject(l, "Forge Lighting");
                l.intensity = 0.12f;
                l.color = new Color(0.55f, 0.65f, 0.9f);
                l.shadows = LightShadows.Soft;
            }

            // 카메라 배경은 거의 검정
            Camera cam = Camera.main;
            if (cam != null)
            {
                Undo.RecordObject(cam, "Forge Lighting");
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.02f, 0.015f, 0.012f);
            }

            // 화덕 불빛: 없으면 화구 앞에 만들고, DOTween 일렁임 컴포넌트를 붙인다
            FurnaceController furnace = Object.FindAnyObjectByType<FurnaceController>();
            if (furnace != null)
            {
                var so = new SerializedObject(furnace);
                SerializedProperty lightProp = so.FindProperty("fireLight");
                Light fire = lightProp.objectReferenceValue as Light;
                if (fire == null)
                {
                    var go = new GameObject("FireLight");
                    Undo.RegisterCreatedObjectUndo(go, "Create Fire Light");
                    go.transform.SetParent(furnace.transform, false);
                    go.transform.localPosition = new Vector3(0f, 0.6f, -0.7f);
                    fire = go.AddComponent<Light>();
                    lightProp.objectReferenceValue = fire;
                    so.ApplyModifiedProperties();
                }
                Undo.RecordObject(fire, "Forge Lighting");
                fire.type = LightType.Point;
                fire.color = new Color(1f, 0.45f, 0.12f);
                fire.intensity = 2.2f;
                fire.range = 7f;
                fire.shadows = LightShadows.Soft;
                fire.shadowStrength = 0.85f;
                if (fire.GetComponent<FireLightFlicker>() == null) Undo.AddComponent<FireLightFlicker>(fire.gameObject);
                MarkDirty(furnace.gameObject);
            }

            // 모루 보조광: 작업하는 손을 비추는 약한 주황빛
            AnvilController anvil = Object.FindAnyObjectByType<AnvilController>();
            if (anvil != null && anvil.transform.Find("AnvilFill") == null)
            {
                var go = new GameObject("AnvilFill");
                Undo.RegisterCreatedObjectUndo(go, "Create Anvil Fill");
                go.transform.SetParent(anvil.transform, false);
                go.transform.localPosition = new Vector3(0f, 1.6f, -0.6f);
                Light fill = go.AddComponent<Light>();
                fill.type = LightType.Point;
                fill.color = new Color(1f, 0.7f, 0.45f);
                fill.intensity = 0.6f;
                fill.range = 3f;
                fill.shadows = LightShadows.None;
            }

            // Bloom이 있는 볼륨 프로필 연결 (불빛·달군 검이 번지게)
            var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            UnityEngine.Rendering.Volume volume = Object.FindAnyObjectByType<UnityEngine.Rendering.Volume>();
            if (volume == null && profile != null)
            {
                var go = new GameObject("Global Volume");
                Undo.RegisterCreatedObjectUndo(go, "Create Volume");
                volume = go.AddComponent<UnityEngine.Rendering.Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = profile;
            }

            if (cam != null) EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);
            Debug.Log("[Smithy] 대장간 조명을 적용했습니다: 어두운 환경광 + 안개 + 일렁이는 화덕 불빛 + 모루 보조광. " +
                      "Main Camera의 Rendering → Post Processing이 켜져 있어야 Bloom이 보입니다.");
        }

        // ───────── 6. 빌드 설정 ─────────

        [MenuItem("Smithy/6. 빌드 설정 적용 (PC .exe)", priority = 6)]
        public static void ApplyBuildSettings()
        {
            // 1) 지금 열린 씬을 빌드 목록 0번으로
            var active = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path))
            {
                EditorUtility.DisplayDialog("Smithy", "씬을 먼저 저장하세요 (Ctrl+S).", "확인");
                return;
            }
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(active.path, true) };
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                if (s.path != active.path) scenes.Add(s);
            EditorBuildSettings.scenes = scenes.ToArray();

            // 2) 플레이어 설정: 1920×1080 전체 화면(창 모드 전환 가능)
            PlayerSettings.productName = "Shackled Anvil";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.visibleInBackground = true;

            // 3) 코드가 Shader.Find로 찾는 셰이더가 빌드에서 빠지지 않도록 Resources에 머티리얼을 만든다
            EnsureFolder("Assets/Resources");
            CreateResourceMaterial("Assets/Resources/SmithyRuntimeLit.mat", "Universal Render Pipeline/Lit", m =>
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            });
            CreateResourceMaterial("Assets/Resources/SmithyParticle.mat", "Universal Render Pipeline/Particles/Unlit", m =>
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            });
            AssetDatabase.SaveAssets();

            Debug.Log($"[Smithy] 빌드 설정 적용: 씬 0번 = {active.path}, 1920×1080 전체 화면(창), Resources 머티리얼 2개 생성. " +
                      "File → Build Profiles에서 Windows를 고르고 Build를 누르세요.");
        }

        static void CreateResourceMaterial(string path, string shaderName, System.Action<Material> setup)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[Smithy] 셰이더 {shaderName}를 찾지 못해 {path}를 만들지 않았습니다.");
                return;
            }
            var mat = new Material(shader);
            setup(mat);
            AssetDatabase.CreateAsset(mat, path);
        }

        static GameObject EnsureSystems()
        {
            GameLoopManager game = Object.FindAnyObjectByType<GameLoopManager>();
            GameObject go = game != null ? game.gameObject : new GameObject("Systems");
            if (game == null)
            {
                Undo.RegisterCreatedObjectUndo(go, "Create Systems");
                go.AddComponent<GameLoopManager>();
            }
            if (Object.FindAnyObjectByType<RelicManager>() == null) go.AddComponent<RelicManager>();
            if (Object.FindAnyObjectByType<DayCycleManager>() == null) go.AddComponent<DayCycleManager>();
            if (Object.FindAnyObjectByType<TributeSystem>() == null) go.AddComponent<TributeSystem>();
            return go;
        }

        static void EnsureHud()
        {
            if (Object.FindAnyObjectByType<ForgeHud>() != null) return;
            var go = new GameObject("HUD");
            Undo.RegisterCreatedObjectUndo(go, "Create HUD");
            go.AddComponent<ForgeHud>();
            Debug.LogWarning("[Smithy] HUD를 만들었습니다. HUD의 Font 칸에 한글 TMP 폰트 에셋을 꼭 넣으세요 (없으면 한글이 네모로 나옵니다).", go);
        }

        /// <summary>CameraViewController에 상점·상납 뷰가 없으면 앵커를 만들어 추가한다.</summary>
        static void EnsureViewAnchors()
        {
            CameraViewController cam = Object.FindAnyObjectByType<CameraViewController>();
            if (cam == null)
            {
                Debug.LogWarning("[Smithy] CameraViewController가 없어 뷰 앵커를 추가하지 못했습니다. CameraRig를 먼저 만드세요.");
                return;
            }
            var so = new SerializedObject(cam);
            SerializedProperty views = so.FindProperty("views");

            bool Has(ViewId id)
            {
                for (int i = 0; i < views.arraySize; i++)
                {
                    SerializedProperty e = views.GetArrayElementAtIndex(i);
                    if (e.FindPropertyRelative("id").enumValueIndex == (int)id && e.FindPropertyRelative("anchor").objectReferenceValue != null)
                        return true;
                }
                return false;
            }

            void Add(ViewId id, Vector3 pos, Vector3 euler, float fov)
            {
                var anchor = new GameObject($"View_{id}").transform;
                Undo.RegisterCreatedObjectUndo(anchor.gameObject, "Create View Anchor");
                GameObject parent = GameObject.Find("ViewAnchors");
                if (parent != null) anchor.SetParent(parent.transform, false);
                anchor.SetPositionAndRotation(pos, Quaternion.Euler(euler));
                int i = views.arraySize;
                views.arraySize = i + 1;
                SerializedProperty e = views.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("id").enumValueIndex = (int)id;
                e.FindPropertyRelative("anchor").objectReferenceValue = anchor;
                e.FindPropertyRelative("fieldOfView").floatValue = fov;
            }

            if (!Has(ViewId.Shop)) Add(ViewId.Shop, new Vector3(-0.2f, 1.6f, 0f), new Vector3(8f, -90f, 0f), 60f);
            if (!Has(ViewId.Tribute)) Add(ViewId.Tribute, new Vector3(0.2f, 1.6f, 0f), new Vector3(8f, 90f, 0f), 60f);
            if (!Has(ViewId.Forge)) Add(ViewId.Forge, new Vector3(0f, 1.55f, -0.2f), new Vector3(28f, 0f, 0f), 55f);
            so.ApplyModifiedProperties();
            MarkDirty(cam.gameObject);
        }

        static GameObject BuildVendingMachine(Mats m)
        {
            // 상점 구역(-X). 자판기 앞면(로컬 +Z)이 방 가운데(+X)를 보도록 Y=90° 회전.
            GameObject root = Root("RelicVendingMachine", new Vector3(-2.9f, 0f, 1.2f), Quaternion.Euler(0f, 90f, 0f));
            Transform shake = Empty("ShakeBody", root.transform, Vector3.zero);

            Prim(PrimitiveType.Cube, "Body", shake, new Vector3(0f, 1f, 0f), new Vector3(0.9f, 2f, 0.7f), m.Iron, keepCollider: true);
            Prim(PrimitiveType.Cube, "Window", shake, new Vector3(0f, 1.4f, 0.351f), new Vector3(0.8f, 0.55f, 0.01f), m.Glass);
            Prim(PrimitiveType.Cube, "Sign", shake, new Vector3(0f, 1.92f, 0.36f), new Vector3(0.7f, 0.1f, 0.02f), m.Gold);

            var buttons = new List<VendingOfferButton>();
            for (int i = 0; i < 3; i++)
            {
                float x = -0.26f + i * 0.26f;
                Transform b = Empty($"Offer_{i}", shake, new Vector3(x, 1.4f, 0.38f));
                var col = b.gameObject.AddComponent<BoxCollider>();
                col.size = new Vector3(0.24f, 0.5f, 0.06f);
                Prim(PrimitiveType.Cube, "Plate", b, new Vector3(0f, -0.2f, -0.02f), new Vector3(0.22f, 0.06f, 0.02f), m.Wood);
                Transform anchor = Empty("CardAnchor", b, new Vector3(0f, 0.04f, 0.02f));
                var btn = b.gameObject.AddComponent<VendingOfferButton>();
                SetEnum(btn, "view", (int)ViewId.Shop);
                SetRef(btn, "cardAnchor", anchor);
                buttons.Add(btn);
            }

            Transform slot = Empty("CoinSlot", shake, new Vector3(0.28f, 0.95f, 0.38f));
            var slotCol = slot.gameObject.AddComponent<BoxCollider>();
            slotCol.size = new Vector3(0.26f, 0.14f, 0.08f);
            Prim(PrimitiveType.Cube, "SlotFrame", slot, Vector3.zero, new Vector3(0.24f, 0.12f, 0.03f), m.Gold);
            Prim(PrimitiveType.Cube, "SlotHole", slot, new Vector3(0f, 0f, 0.016f), new Vector3(0.18f, 0.025f, 0.005f), m.Dark);
            var coin = slot.gameObject.AddComponent<VendingCoinSlot>();
            SetEnum(coin, "view", (int)ViewId.Shop);

            Prim(PrimitiveType.Cube, "Tray", shake, new Vector3(0f, 0.35f, 0.4f), new Vector3(0.5f, 0.15f, 0.15f), m.Dark);
            Transform from = Empty("DispenseFrom", shake, new Vector3(0f, 0.4f, 0.3f));
            Transform present = Empty("DispensePresent", root.transform, new Vector3(0f, 1.15f, 0.9f));

            var vm = root.AddComponent<RelicVendingMachine>();
            SetRefArray(vm, "offerButtons", buttons.ToArray());
            SetRef(vm, "body", shake);
            SetRef(vm, "coinSlotPoint", slot);
            SetRef(vm, "dispenseFrom", from);
            SetRef(vm, "dispensePresent", present);
            SetRef(coin, "machine", vm);
            return root;
        }

        static void BuildTributeZone(Mats m, GameObject systems)
        {
            // 상납대(Altar): 방 오른쪽(+X). 검은 칸의 +X 방향으로 날을 두고 가로로 놓인다.
            GameObject altar = Root("TributeAltar", new Vector3(2.0f, 0f, 0f), Quaternion.identity);
            var altarCol = altar.AddComponent<BoxCollider>();
            altarCol.center = new Vector3(0f, 0.9f, 0f);
            altarCol.size = new Vector3(0.9f, 0.25f, 1.9f);
            Prim(PrimitiveType.Cube, "Top", altar.transform, new Vector3(0f, 0.85f, 0f), new Vector3(0.8f, 0.1f, 1.8f), m.Stone);
            Prim(PrimitiveType.Cube, "Base", altar.transform, new Vector3(0f, 0.4f, 0f), new Vector3(0.6f, 0.8f, 1.5f), m.Stone);
            var slots = new List<Transform>();
            for (int i = 0; i < 6; i++)
                slots.Add(Empty($"Slot_{i}", altar.transform, new Vector3(-0.25f, 0.92f, -0.75f + i * 0.3f)));
            var altarStation = altar.AddComponent<SwordSlotStation>();
            SetEnum(altarStation, "view", (int)ViewId.Tribute);
            SetEnum(altarStation, "kind", (int)SlotStationKind.Tribute);
            SetRefArray(altarStation, "slots", slots.ToArray());

            // 창살 너머 징세관 (인간)
            GameObject booth = Root("CollectorBooth", new Vector3(3.3f, 0f, 0f), Quaternion.identity);
            Prim(PrimitiveType.Cube, "WallLow", booth.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.2f, 1f, 2.4f), m.Stone, keepCollider: true);
            Prim(PrimitiveType.Cube, "WallHigh", booth.transform, new Vector3(0f, 2.6f, 0f), new Vector3(0.2f, 0.8f, 2.4f), m.Stone, keepCollider: true);
            for (int i = 0; i < 9; i++)
                Prim(PrimitiveType.Cylinder, $"Bar_{i}", booth.transform, new Vector3(0f, 1.6f, -1.0f + i * 0.25f), new Vector3(0.04f, 0.6f, 0.04f), m.Iron);
            Transform collectPoint = Empty("CollectPoint", booth.transform, new Vector3(0.1f, 1.3f, 0f));
            Transform collector = Empty("TaxCollector", booth.transform, new Vector3(0.7f, 0f, 0f));
            Prim(PrimitiveType.Capsule, "Body", collector, new Vector3(0f, 1.0f, 0f), new Vector3(0.5f, 1.0f, 0.5f), m.Cloth);
            Prim(PrimitiveType.Sphere, "Head", collector, new Vector3(0f, 2.15f, 0f), Vector3.one * 0.3f, m.Skin);
            Prim(PrimitiveType.Cylinder, "Hat", collector, new Vector3(0f, 2.35f, 0f), new Vector3(0.36f, 0.06f, 0.36f), m.Dark);

            // 종
            GameObject bell = Root("Bell", new Vector3(2.3f, 0f, 1.6f), Quaternion.identity);
            var bellCol = bell.AddComponent<CapsuleCollider>();
            bellCol.center = new Vector3(0f, 1.2f, 0f);
            bellCol.height = 2.2f;
            bellCol.radius = 0.4f;
            Prim(PrimitiveType.Cube, "PostL", bell.transform, new Vector3(-0.3f, 0.9f, 0f), new Vector3(0.08f, 1.8f, 0.08f), m.Wood);
            Prim(PrimitiveType.Cube, "PostR", bell.transform, new Vector3(0.3f, 0.9f, 0f), new Vector3(0.08f, 1.8f, 0.08f), m.Wood);
            Prim(PrimitiveType.Cube, "Beam", bell.transform, new Vector3(0f, 1.8f, 0f), new Vector3(0.7f, 0.08f, 0.08f), m.Wood);
            Transform pivot = Empty("BellPivot", bell.transform, new Vector3(0f, 1.75f, 0f));
            Prim(PrimitiveType.Cylinder, "BellBody", pivot, new Vector3(0f, -0.2f, 0f), new Vector3(0.3f, 0.18f, 0.3f), m.Gold);
            var bellStation = bell.AddComponent<BellStation>();
            SetEnum(bellStation, "view", (int)ViewId.Tribute);
            SetRef(bellStation, "bellPivot", pivot);

            // 보관대 (결전용 완성품 3자루)
            GameObject vault = Root("Vault", new Vector3(2.3f, 0f, -1.6f), Quaternion.identity);
            var vaultCol = vault.AddComponent<BoxCollider>();
            vaultCol.center = new Vector3(0f, 0.9f, 0f);
            vaultCol.size = new Vector3(0.5f, 1.8f, 1.0f);
            Prim(PrimitiveType.Cube, "Cabinet", vault.transform, new Vector3(0.1f, 0.9f, 0f), new Vector3(0.3f, 1.8f, 1.0f), m.Wood);
            var vaultSlots = new List<Transform>();
            for (int i = 0; i < 3; i++)
            {
                // 검을 세워 둔다: 칸의 +X(날 방향)가 위를 보게 Z축 90° 회전
                Transform s = Empty($"Slot_{i}", vault.transform, new Vector3(-0.1f, 0.6f, -0.3f + i * 0.3f));
                s.localRotation = Quaternion.Euler(0f, 0f, 90f);
                vaultSlots.Add(s);
            }
            var vaultStation = vault.AddComponent<SwordSlotStation>();
            SetEnum(vaultStation, "view", (int)ViewId.Tribute);
            SetEnum(vaultStation, "kind", (int)SlotStationKind.Vault);
            SetRefArray(vaultStation, "slots", vaultSlots.ToArray());

            TributeSystem tribute = Object.FindAnyObjectByType<TributeSystem>();
            if (tribute == null) tribute = systems.AddComponent<TributeSystem>();
            SetRef(tribute, "altar", altarStation);
            SetRef(tribute, "taxCollector", collector);
            SetRef(tribute, "collectPoint", collectPoint);
            MarkDirty(tribute.gameObject);
        }

        // ───────── 도우미 ─────────

        static GameObject Root(string name, Vector3 pos, Quaternion rot)
        {
            GameObject existing = GameObject.Find(name);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing); // 다시 실행하면 새로 만든다
            }
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            go.transform.SetPositionAndRotation(pos, rot);
            return go;
        }

        static Transform Empty(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static void SetRef(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null) { Debug.LogError($"[Smithy] {target.GetType().Name}.{property} 필드를 찾지 못했습니다."); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetEnum(Object target, string property, int index)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null) { Debug.LogError($"[Smithy] {target.GetType().Name}.{property} 필드를 찾지 못했습니다."); return; }
            p.enumValueIndex = index;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetRefArray(Object target, string property, Object[] values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(property);
            if (p == null) { Debug.LogError($"[Smithy] {target.GetType().Name}.{property} 필드를 찾지 못했습니다."); return; }
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void MarkDirty(GameObject go)
        {
            EditorUtility.SetDirty(go);
            if (go.scene.IsValid()) EditorSceneManager.MarkSceneDirty(go.scene);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>플레이스홀더 머티리얼 (URP Lit, 호버 하이라이트용 Emission 켬).</summary>
        sealed class Mats
        {
            public Material Iron, Stone, Wood, Gold, Dark, Glass, Cloth, Skin, Floor, Fire, Water;

            public static Mats Create()
            {
                EnsureFolder(MaterialFolder);
                return new Mats
                {
                    Iron = Get("M_Iron", new Color(0.22f, 0.22f, 0.25f), 0.8f, 0.5f),
                    Stone = Get("M_Stone", new Color(0.36f, 0.33f, 0.31f), 0f, 0.1f),
                    Wood = Get("M_Wood", new Color(0.40f, 0.26f, 0.15f), 0f, 0.2f),
                    Gold = Get("M_Gold", new Color(0.85f, 0.65f, 0.25f), 1f, 0.7f),
                    Dark = Get("M_Dark", new Color(0.05f, 0.05f, 0.06f), 0f, 0.3f),
                    Glass = Get("M_Glass", new Color(0.15f, 0.25f, 0.25f), 0f, 0.9f),
                    Cloth = Get("M_CollectorCloth", new Color(0.35f, 0.08f, 0.10f), 0f, 0.2f),
                    Skin = Get("M_Skin", new Color(0.85f, 0.68f, 0.55f), 0f, 0.3f),
                    Floor = Get("M_Floor", new Color(0.22f, 0.20f, 0.19f), 0f, 0.15f),
                    Fire = Get("M_Fire", new Color(1f, 0.45f, 0.1f), 0f, 0.5f),
                    Water = Get("M_Water", new Color(0.08f, 0.14f, 0.2f), 0f, 0.95f),
                };
            }

            static Material Get(string name, Color color, float metallic, float smoothness)
            {
                string path = $"{MaterialFolder}/{name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null) return mat;
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                mat.SetColor("_BaseColor", color);
                mat.SetColor("_Color", color);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                AssetDatabase.CreateAsset(mat, path);
                return mat;
            }
        }
    }
}
