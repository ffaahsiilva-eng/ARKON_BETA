using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Arkon.Editor
{
    public static class ArkonSceneBuilder
    {
        private const string TexDir = "Assets/Textures";
        private const string MatDir = "Assets/Materials";
        private const string ScenePath = "Assets/Scenes/ArkonMain.unity";
        private const string PlayerModelPath = "Assets/Models/CharInicial.glb";

        [InitializeOnLoadMethod]
        private static void SchedulePlayerModelSync()
        {
            EditorApplication.delayCall += SyncPlayerModelIfPlaceholder;
        }

        private static void SyncPlayerModelIfPlaceholder()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid() || activeScene.path != ScenePath) return;

            var player = GameObject.Find("Player");
            if (player == null) return;
            var visual = player.transform.Find("Visual");
            if (visual == null || visual.Find("Coat") == null) return;

            var oldChildren = new GameObject[visual.childCount];
            for (int i = 0; i < visual.childCount; i++)
                oldChildren[i] = visual.GetChild(i).gameObject;

            if (!TryInstantiateCharInicial(visual))
            {
                Debug.LogError("[ArkonSceneBuilder] Could not load " + PlayerModelPath + " to replace placeholder player.");
                return;
            }

            foreach (var child in oldChildren)
                Object.DestroyImmediate(child);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[ArkonSceneBuilder] Replaced placeholder player with CharInicial.glb in " + ScenePath);
        }

        [MenuItem("Arkon/Rebuild Exact Scene")]
        public static void BuildAll()
        {
            EnsureDir("Assets/Textures");
            EnsureDir("Assets/Materials");
            EnsureDir("Assets/Scenes");
            EnsureDir("Assets/Settings");

            SetupURPAsset();
            GenerateTextures();
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Shader toonShader = Shader.Find("Arkon/ToonOutline");
            if (toonShader == null) toonShader = Shader.Find("Universal Render Pipeline/Lit");

            // Materiais
            Material floorMat = CreateTexturedMat("StoneFloorMat", toonShader, $"{TexDir}/StoneFloor.png", new Color(0.88f, 0.90f, 0.96f), 0.0f);
            Material outerWallMat = CreateColorMat("OuterWallMat", toonShader, new Color(0.24f, 0.26f, 0.31f), 0.02f);
            Material innerWallMat = CreateColorMat("InnerWallMat", toonShader, new Color(0.45f, 0.42f, 0.37f), 0.022f);
            Material pillarMat = CreateColorMat("BlackPillarMat", toonShader, new Color(0.04f, 0.04f, 0.06f), 0.02f);
            Material ironMat = CreateColorMat("IronMat", toonShader, new Color(0.20f, 0.22f, 0.26f), 0.02f);
            Material woodMat = CreateColorMat("WoodBarrelMat", toonShader, new Color(0.42f, 0.28f, 0.17f), 0.02f);
            Material lanternGlowMat = CreateEmissiveMat("LanternGlowMat", new Color(1f, 0.84f, 0.42f), new Color(1f, 0.78f, 0.32f) * 2.2f);
            Material crystalMat = CreateEmissiveMat("CrystalMat", new Color(0.45f, 0.92f, 0.42f), new Color(0.35f, 0.95f, 0.35f) * 1.6f);
            Material lanceMat = CreateEmissiveMat("SilverLanceMat", Color.white, new Color(0.82f, 0.95f, 1f) * 2.5f);
            Material slashMat = CreateEmissiveMat("CyanSlashMat", new Color(0.22f, 0.85f, 1f), new Color(0.18f, 0.82f, 1f) * 2.4f);

            // Iluminação ambiente e direcional
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.18f, 0.20f, 0.26f);

            var dirLightGo = new GameObject("Directional Light");
            var dirLight = dirLightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.75f, 0.80f, 0.92f);
            dirLight.intensity = 0.75f;
            dirLightGo.transform.rotation = Quaternion.Euler(48f, 35f, 0f);

            // Piso da masmorra (16x16 unidades no plano XZ)
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "DungeonFloor";
            floor.transform.position = new Vector3(0f, 0f, 0f);
            floor.transform.localScale = new Vector3(1.6f, 1f, 1.6f);
            floorMat.mainTextureScale = new Vector2(8f, 8f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            // Paredes externas e internas
            var envRoot = new GameObject("Environment");
            CreateWall(envRoot.transform, "Wall_TopRight", new Vector3(0f, 1.1f, 8f), new Vector3(16.6f, 2.2f, 0.7f), outerWallMat);
            CreateWall(envRoot.transform, "Wall_TopLeft", new Vector3(-8f, 1.1f, 0f), new Vector3(0.7f, 2.2f, 16.6f), outerWallMat);
            CreateWall(envRoot.transform, "Wall_BottomLeft", new Vector3(0f, 0.75f, -8f), new Vector3(16.6f, 1.5f, 0.7f), outerWallMat);
            CreateWall(envRoot.transform, "Wall_BottomRight", new Vector3(8f, 0.75f, 0f), new Vector3(0.7f, 1.5f, 16.6f), outerWallMat);

            // Muro divisor interno (exatamente como no vídeo, com passagem no meio)
            CreateWall(envRoot.transform, "InnerWall_Left", new Vector3(0.4f, 0.8f, -4.6f), new Vector3(0.65f, 1.6f, 6.2f), innerWallMat);
            CreateWall(envRoot.transform, "InnerWall_Right", new Vector3(0.4f, 0.8f, 3.6f), new Vector3(0.65f, 1.6f, 5.4f), innerWallMat);

            // 2 Pilares cilíndricos pretos
            CreatePillar(envRoot.transform, "BlackPillar_Left", new Vector3(-2.6f, 0.95f, -2.5f), pillarMat);
            CreatePillar(envRoot.transform, "BlackPillar_Top", new Vector3(-2.8f, 0.95f, 3.8f), pillarMat);

            // 2 Postes góticos com luz quente
            CreateStreetlamp(envRoot.transform, "Streetlamp_1", new Vector3(1.35f, 0f, 0.7f), ironMat, lanternGlowMat);
            CreateStreetlamp(envRoot.transform, "Streetlamp_2", new Vector3(1.35f, 0f, 4.4f), ironMat, lanternGlowMat);

            // 2 Braseiros com fogo na câmara esquerda
            CreateBrazier(envRoot.transform, "Brazier_1", new Vector3(-5.8f, 0f, -2.0f), ironMat);
            CreateBrazier(envRoot.transform, "Brazier_2", new Vector3(-4.2f, 0f, 0.1f), ironMat);

            // Decais de piso (Grade de esgoto, Poças ácidas, Símbolo ocultista)
            CreateFloorDecal(envRoot.transform, "SewerGrate", new Vector3(3.2f, 0.015f, -1.2f), new Vector3(1.2f, 1f, 1.2f), $"{TexDir}/SewerGrate.png", false);
            CreateFloorDecal(envRoot.transform, "OccultSigil", new Vector3(-1.8f, 0.015f, 2.2f), new Vector3(1.8f, 1f, 1.8f), $"{TexDir}/OccultSigil.png", false);

            CreateAcidPuddle(envRoot.transform, "AcidPuddle_1", new Vector3(3.4f, 0.02f, 1.0f), new Vector3(1.9f, 1f, 1.6f));
            CreateAcidPuddle(envRoot.transform, "AcidPuddle_2", new Vector3(4.5f, 0.02f, 2.7f), new Vector3(1.8f, 1f, 1.5f));

            // Cristal verde brilhante na borda inferior
            CreateGreenCrystal(envRoot.transform, new Vector3(6.6f, 0.25f, -3.5f), crystalMat, innerWallMat);

            // Grades de ferro e barris
            CreateIronFence(envRoot.transform, new Vector3(7.4f, 0f, -1.0f), ironMat);
            CreateBarrel(envRoot.transform, "Barrel_1", new Vector3(6.5f, 0f, 6.4f), woodMat, ironMat);
            CreateBarrel(envRoot.transform, "Barrel_2", new Vector3(7.0f, 0f, 5.8f), woodMat, ironMat);

            // HUD Canvas
            var hud = BuildHUD();

            // Círculo arcano do DESPERTAR
            var despertarCircle = CreateDespertarCircleObj();
            var despertarLightGo = new GameObject("DespertarPointLight");
            var despertarLight = despertarLightGo.AddComponent<Light>();
            despertarLight.type = LightType.Point;
            despertarLight.color = new Color(0.22f, 0.85f, 1f);
            despertarLight.range = 7f;
            despertarLight.intensity = 3.2f;
            despertarLight.enabled = false;

            // Jogador (Caçador/Arcanista idêntico ao vídeo)
            var playerGo = BuildPlayer(toonShader, hud, despertarCircle, despertarLight, lanceMat, slashMat);
            playerGo.transform.position = new Vector3(1.2f, 0f, -0.3f);

            // Inimigos idênticos ao vídeo
            BuildEnemy(EnemyKind.Ghoul, new Vector3(-1.4f, 0f, -1.8f), toonShader);
            BuildEnemy(EnemyKind.Chimera, new Vector3(-3.8f, 0f, 0.8f), toonShader);
            BuildEnemy(EnemyKind.Imp, new Vector3(-1.6f, 0f, 5.4f), toonShader);

            // Câmera Isométrica Ortográfica (exata 2:1)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.8f;
            cam.backgroundColor = new Color(0.035f, 0.04f, 0.06f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            camGo.transform.rotation = Quaternion.Euler(30f, 45f, 0f);
            var isoCam = camGo.AddComponent<IsometricCamera>();
            isoCam.target = playerGo.transform;
            isoCam.offset = new Vector3(-11f, 10.6f, -11f);
            camGo.transform.position = playerGo.transform.position + isoCam.offset;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[ArkonSceneBuilder] Scene built successfully at " + ScenePath);
        }

        private static GameObject BuildPlayer(Shader toon, ArkonHUD hud, GameObject despertarObj, Light despertarLight, Material lanceMat, Material slashMat)
        {
            var root = new GameObject("Player");
            var cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.radius = 0.38f;
            cc.height = 1.8f;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            if (!TryInstantiateCharInicial(visual.transform))
            {
                Material coatMat = CreateColorMat("PlayerCoatMat", toon, new Color(0.45f, 0.42f, 0.39f), 0.024f);
                Material capeMat = CreateColorMat("PlayerCapeMat", toon, new Color(0.35f, 0.32f, 0.29f), 0.024f);
                Material hatMat = CreateColorMat("PlayerHatMat", toon, new Color(0.24f, 0.22f, 0.20f), 0.022f);
                Material shaftMat = CreateColorMat("HalberdShaftMat", toon, new Color(0.25f, 0.27f, 0.32f), 0.015f);
                Material bladeMat = CreateColorMat("HalberdBladeMat", toon, new Color(0.84f, 0.88f, 0.94f), 0.015f);

                // Fallback caso CharInicial.glb ainda esteja sendo importado pelo glTFast
                CreatePart(visual.transform, "Coat", PrimitiveType.Cylinder, new Vector3(0f, 0.65f, 0f), new Vector3(0.56f, 0.65f, 0.56f), coatMat);
                CreatePart(visual.transform, "Cape", PrimitiveType.Sphere, new Vector3(0f, 1.25f, 0f), new Vector3(0.62f, 0.38f, 0.52f), capeMat);
                CreatePart(visual.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.62f, 0f), new Vector3(0.34f, 0.34f, 0.34f), hatMat);
                CreatePart(visual.transform, "HatBrim", PrimitiveType.Cylinder, new Vector3(0f, 1.72f, 0f), new Vector3(0.58f, 0.04f, 0.58f), hatMat);
                CreatePart(visual.transform, "HatTop", PrimitiveType.Cube, new Vector3(0f, 1.86f, 0f), new Vector3(0.28f, 0.22f, 0.28f), hatMat);
                CreatePart(visual.transform, "HalberdShaft", PrimitiveType.Cylinder, new Vector3(0.28f, 1.05f, 0.55f), new Vector3(0.06f, 1.05f, 0.06f), shaftMat, Quaternion.Euler(90f, 0f, 0f));
                CreatePart(visual.transform, "HalberdTip", PrimitiveType.Cube, new Vector3(0.28f, 1.05f, 1.68f), new Vector3(0.12f, 0.06f, 0.36f), bladeMat);
            }

            var playerComp = root.AddComponent<ArkonPlayer>();
            playerComp.visualRoot = visual.transform;
            playerComp.hud = hud;

            var combat = root.AddComponent<PlayerCombat>();
            combat.despertarCircleObj = despertarObj;
            combat.despertarLight = despertarLight;
            combat.lanceMaterial = lanceMat;
            combat.slashMaterial = slashMat;
            combat.hud = hud;

            return root;
        }

        private static bool TryInstantiateCharInicial(Transform visual)
        {
            var glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPath);
            if (glbPrefab == null || glbPrefab.GetComponentsInChildren<Renderer>(true).Length == 0)
            {
                AssetDatabase.ImportAsset(PlayerModelPath, ImportAssetOptions.ForceUpdate);
                glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPath);
            }

            if (glbPrefab == null) return false;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab, visual);
            model.name = "CharInicialModel";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            // Normaliza altura para ~1.85m e apoia os pés em y = 0 relativo ao visual
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                if (b.size.y > 0.001f)
                {
                    float scaleFactor = 1.85f / b.size.y;
                    model.transform.localScale = Vector3.one * scaleFactor;
                    // Recalcula após escalar para encostar no chão
                    Bounds b2 = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) b2.Encapsulate(renderers[i].bounds);
                    model.transform.position += new Vector3(0f, visual.position.y - b2.min.y, 0f);
                }
            }

            return true;
        }

        private static GameObject BuildEnemy(EnemyKind kind, Vector3 pos, Shader toon)
        {
            var root = new GameObject($"Enemy_{kind}");
            root.transform.position = pos;

            var cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.8f, 0f);
            cc.radius = kind == EnemyKind.Chimera ? 0.52f : 0.38f;
            cc.height = 1.6f;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            var ai = root.AddComponent<EnemyAI>();
            ai.kind = kind;
            ai.visualRoot = visual.transform;

            if (kind == EnemyKind.Ghoul)
            {
                ai.maxHp = 60f; ai.hp = 60f; ai.moveSpeed = 2.65f; ai.damage = 12f; ai.aggroRange = 5.5f;
                Material skin = CreateColorMat("GhoulSkinMat", toon, new Color(0.79f, 0.78f, 0.74f), 0.024f);
                Material cloth = CreateColorMat("GhoulClothMat", toon, new Color(0.22f, 0.20f, 0.19f), 0.02f);

                CreatePart(visual.transform, "Loincloth", PrimitiveType.Cylinder, new Vector3(0f, 0.38f, 0f), new Vector3(0.42f, 0.2f, 0.42f), cloth);
                CreatePart(visual.transform, "Torso", PrimitiveType.Capsule, new Vector3(0f, 0.78f, 0.08f), new Vector3(0.42f, 0.38f, 0.36f), skin, Quaternion.Euler(24f, 0f, 0f));
                CreatePart(visual.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.18f, 0.24f), new Vector3(0.32f, 0.32f, 0.32f), skin);
                CreatePart(visual.transform, "ArmL", PrimitiveType.Capsule, new Vector3(-0.28f, 0.75f, 0.25f), new Vector3(0.14f, 0.34f, 0.14f), skin, Quaternion.Euler(55f, 0f, 0f));
                CreatePart(visual.transform, "ArmR", PrimitiveType.Capsule, new Vector3(0.28f, 0.75f, 0.25f), new Vector3(0.14f, 0.34f, 0.14f), skin, Quaternion.Euler(55f, 0f, 0f));
            }
            else if (kind == EnemyKind.Chimera)
            {
                ai.maxHp = 220f; ai.hp = 220f; ai.moveSpeed = 2.2f; ai.damage = 12f; ai.aggroRange = 4.6f;
                Material body = CreateColorMat("ChimeraBodyMat", toon, new Color(0.78f, 0.70f, 0.60f), 0.024f);
                Material tail = CreateColorMat("ChimeraRedTailMat", toon, new Color(0.79f, 0.22f, 0.22f), 0.024f);

                CreatePart(visual.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.68f, 0f), new Vector3(0.68f, 0.58f, 0.62f), body, Quaternion.Euler(80f, 0f, 0f));
                CreatePart(visual.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 0.95f, 0.56f), new Vector3(0.44f, 0.40f, 0.44f), body);
                // Cauda vermelha curvada característica (00:00 - 00:04)
                CreatePart(visual.transform, "Tail1", PrimitiveType.Capsule, new Vector3(0f, 1.15f, -0.45f), new Vector3(0.22f, 0.42f, 0.22f), tail, Quaternion.Euler(-25f, 0f, 0f));
                CreatePart(visual.transform, "Tail2", PrimitiveType.Capsule, new Vector3(0f, 1.62f, -0.32f), new Vector3(0.20f, 0.40f, 0.20f), tail, Quaternion.Euler(28f, 0f, 0f));
                CreatePart(visual.transform, "TailTip", PrimitiveType.Sphere, new Vector3(0f, 1.92f, 0.02f), new Vector3(0.22f, 0.22f, 0.26f), tail);
            }
            else
            {
                ai.maxHp = 85f; ai.hp = 85f; ai.moveSpeed = 2.4f; ai.damage = 10f; ai.aggroRange = 6.2f;
                Material body = CreateColorMat("ImpBodyMat", toon, new Color(0.84f, 0.16f, 0.16f), 0.024f);
                Material horn = CreateColorMat("ImpHornMat", toon, new Color(0.96f, 0.50f, 0.05f), 0.02f);

                CreatePart(visual.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.72f, 0f), new Vector3(0.45f, 0.48f, 0.45f), body);
                CreatePart(visual.transform, "HornL", PrimitiveType.Cube, new Vector3(-0.16f, 1.32f, 0f), new Vector3(0.10f, 0.30f, 0.10f), horn, Quaternion.Euler(0f, 0f, 20f));
                CreatePart(visual.transform, "HornR", PrimitiveType.Cube, new Vector3(0.16f, 1.32f, 0f), new Vector3(0.10f, 0.30f, 0.10f), horn, Quaternion.Euler(0f, 0f, -20f));
            }

            // Barra de vida vermelha acima da cabeça
            var hpRoot = new GameObject("HPBarRoot");
            hpRoot.transform.SetParent(root.transform, false);
            hpRoot.transform.localPosition = new Vector3(0f, kind == EnemyKind.Chimera ? 2.35f : 1.85f, 0f);

            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(bg.GetComponent<Collider>());
            bg.transform.SetParent(hpRoot.transform, false);
            bg.transform.localScale = new Vector3(1.1f, 0.14f, 1f);
            bg.GetComponent<Renderer>().sharedMaterial = CreateEmissiveMat("HPBarBgMat", new Color(0.1f, 0.1f, 0.12f), Color.black);

            var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(fill.GetComponent<Collider>());
            fill.transform.SetParent(hpRoot.transform, false);
            fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            fill.transform.localScale = new Vector3(1.0f, 0.10f, 1f);
            fill.GetComponent<Renderer>().sharedMaterial = CreateEmissiveMat("HPBarFillMat", new Color(0.88f, 0.25f, 0.25f), new Color(0.88f, 0.25f, 0.25f) * 0.4f);

            ai.hpBarRoot = hpRoot;
            ai.hpBarFill = fill.transform;

            // Ícone "!" vermelho
            var alertGo = new GameObject("AlertIcon");
            alertGo.transform.SetParent(root.transform, false);
            alertGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            var tm = alertGo.AddComponent<TextMesh>();
            tm.text = "!";
            tm.fontSize = 48;
            tm.characterSize = 0.12f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(1f, 0.22f, 0.22f);
            ai.alertIcon = alertGo;

            return root;
        }

        private static ArkonHUD BuildHUD()
        {
            var hudGo = new GameObject("ArkonHUD");
            return hudGo.AddComponent<ArkonHUD>();
        }

        private static void SetupURPAsset()
        {
            const string rendererPath = "Assets/Settings/ArkonURPRenderer.asset";
            const string pipelinePath = "Assets/Settings/ArkonURP.asset";

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }

            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, pipelinePath);
            }

            GraphicsSettings.defaultRenderPipeline = urpAsset;
            QualitySettings.renderPipeline = urpAsset;
            AssetDatabase.SaveAssets();
        }

        private static GameObject CreateDespertarCircleObj()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "DespertarMagicCircle";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(6.2f, 6.2f, 1f);

            var mat = CreateURPTransparentMat("DespertarCircleMat", $"{TexDir}/DespertarCircle.png", new Color(0.35f, 0.90f, 1f, 0.95f), true);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.SetActive(false);
            return go;
        }

        private static void CreateWall(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreatePillar(Transform parent, string name, Vector3 pos, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(1.1f, 0.95f, 1.1f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreateStreetlamp(Transform parent, string name, Vector3 pos, Material ironMat, Material glowMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            CreatePart(root.transform, "Post", PrimitiveType.Cylinder, new Vector3(0f, 1.15f, 0f), new Vector3(0.12f, 1.15f, 0.12f), ironMat);
            CreatePart(root.transform, "Lantern", PrimitiveType.Cube, new Vector3(0f, 2.38f, 0f), new Vector3(0.30f, 0.36f, 0.30f), glowMat);
            CreatePart(root.transform, "Cap", PrimitiveType.Cube, new Vector3(0f, 2.62f, 0f), new Vector3(0.38f, 0.10f, 0.38f), ironMat);

            var lightGo = new GameObject("WarmLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.78f, 0.36f);
            l.range = 6.8f;
            l.intensity = 2.6f;
        }

        private static void CreateBrazier(Transform parent, string name, Vector3 pos, Material ironMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            CreatePart(root.transform, "Bowl", PrimitiveType.Cylinder, new Vector3(0f, 0.65f, 0f), new Vector3(0.75f, 0.16f, 0.75f), ironMat);
            CreatePart(root.transform, "Stand", PrimitiveType.Cylinder, new Vector3(0f, 0.32f, 0f), new Vector3(0.24f, 0.32f, 0.24f), ironMat);

            var psGo = new GameObject("FireParticles");
            psGo.transform.SetParent(root.transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.65f;
            main.startSpeed = 1.4f;
            main.startSize = 0.45f;
            main.startColor = new Color(1f, 0.56f, 0.12f, 0.9f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.22f;
            shape.angle = 12f;

            var psRend = psGo.GetComponent<ParticleSystemRenderer>();
            var fireMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            fireMat.SetFloat("_Surface", 1f);
            fireMat.SetFloat("_Blend", 2f); // Additive
            fireMat.SetColor("_BaseColor", new Color(1f, 0.62f, 0.16f, 0.9f));
            AssetDatabase.CreateAsset(fireMat, $"{MatDir}/FireParticleMat.mat");
            psRend.sharedMaterial = fireMat;

            var lGo = new GameObject("FireLight");
            lGo.transform.SetParent(root.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            var l = lGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.58f, 0.16f);
            l.range = 6.5f;
            l.intensity = 2.8f;
            var flicker = lGo.AddComponent<BrazierFlicker>();
            flicker.targetLight = l;
        }

        private static void CreateAcidPuddle(Transform parent, string name, Vector3 pos, Vector3 scale)
        {
            var go = CreateFloorDecal(parent, name, pos, scale, $"{TexDir}/AcidPuddle.png", true);
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.85f, 0.8f, 0.85f);
            go.AddComponent<AcidPuddle>();
        }

        private static GameObject CreateFloorDecal(Transform parent, string name, Vector3 pos, Vector3 scale, string texPath, bool emissive)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(scale.x, scale.z, 1f);

            var mat = CreateURPTransparentMat($"{name}Mat", texPath, Color.white, false);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Material CreateURPTransparentMat(string name, string texPath, Color col, bool additive)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) s = Shader.Find("Unlit/Transparent");
            var mat = new Material(s);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
            AssetDatabase.CreateAsset(mat, $"{MatDir}/{name}.mat");
            return mat;
        }

        private static void CreateGreenCrystal(Transform parent, Vector3 pos, Material crystalMat, Material stoneMat)
        {
            var root = new GameObject("GreenCrystal");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            CreatePart(root.transform, "RockBase", PrimitiveType.Cylinder, new Vector3(0f, -0.15f, 0f), new Vector3(0.8f, 0.14f, 0.8f), stoneMat);
            CreatePart(root.transform, "Shard1", PrimitiveType.Cube, new Vector3(0f, 0.35f, 0f), new Vector3(0.25f, 0.72f, 0.25f), crystalMat, Quaternion.Euler(8f, 20f, -6f));
            CreatePart(root.transform, "Shard2", PrimitiveType.Cube, new Vector3(-0.22f, 0.15f, 0.12f), new Vector3(0.16f, 0.42f, 0.16f), crystalMat, Quaternion.Euler(-12f, 0f, 18f));

            var lGo = new GameObject("CrystalLight");
            lGo.transform.SetParent(root.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            var l = lGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.45f, 1f, 0.45f);
            l.range = 4.2f;
            l.intensity = 2.0f;
        }

        private static void CreateIronFence(Transform parent, Vector3 pos, Material ironMat)
        {
            var root = new GameObject("IronFence");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            for (int i = -2; i <= 2; i++)
                CreatePart(root.transform, $"Bar_{i}", PrimitiveType.Cube, new Vector3(0f, 0.5f, i * 0.35f), new Vector3(0.06f, 1.0f, 0.06f), ironMat);
            CreatePart(root.transform, "RailTop", PrimitiveType.Cube, new Vector3(0f, 0.82f, 0f), new Vector3(0.07f, 0.06f, 1.6f), ironMat);
        }

        private static void CreateBarrel(Transform parent, string name, Vector3 pos, Material woodMat, Material ironMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            CreatePart(root.transform, "Body", PrimitiveType.Cylinder, new Vector3(0f, 0.42f, 0f), new Vector3(0.55f, 0.42f, 0.55f), woodMat);
            CreatePart(root.transform, "Ring", PrimitiveType.Cylinder, new Vector3(0f, 0.56f, 0f), new Vector3(0.57f, 0.05f, 0.57f), ironMat);
        }

        private static void CreatePart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Material CreateColorMat(string name, Shader shader, Color col, float outlineWidth)
        {
            var mat = new Material(shader);
            mat.color = col;
            if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", outlineWidth);
            AssetDatabase.CreateAsset(mat, $"{MatDir}/{name}.mat");
            return mat;
        }

        private static Material CreateTexturedMat(string name, Shader shader, string texPath, Color col, float outlineWidth)
        {
            var mat = CreateColorMat(name, shader, col, outlineWidth);
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateEmissiveMat(string name, Color col, Color emission)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            var mat = new Material(s);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            AssetDatabase.CreateAsset(mat, $"{MatDir}/{name}.mat");
            return mat;
        }

        private static void GenerateTextures()
        {
            // 1. StoneFloor.png (azulejos escuros de pedra)
            var floor = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            for (int y = 0; y < 256; y++)
            {
                for (int x = 0; x < 256; x++)
                {
                    bool grout = (x % 64 < 3) || (y % 64 < 3);
                    float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.06f;
                    Color c = grout ? new Color(0.08f, 0.09f, 0.12f) : new Color(0.20f + n, 0.22f + n, 0.26f + n);
                    floor.SetPixel(x, y, c);
                }
            }
            SavePng(floor, $"{TexDir}/StoneFloor.png");

            // 2. DespertarCircle.png (Círculo arcano ciano com X central)
            var circ = new Texture2D(512, 512, TextureFormat.RGBA32, false);
            ClearTex(circ, new Color(0, 0, 0, 0));
            Vector2 center = new Vector2(256, 256);
            Color cyan = new Color(0.35f, 0.90f, 1f, 1f);
            for (int y = 0; y < 512; y++)
            {
                for (int x = 0; x < 512; x++)
                {
                    Vector2 p = new Vector2(x, y) - center;
                    float r = p.magnitude;
                    float ang = Mathf.Atan2(p.y, p.x);
                    bool outerRing = Mathf.Abs(r - 235f) < 6f;
                    bool midRing = Mathf.Abs(r - 195f) < 4f;
                    bool innerRing = Mathf.Abs(r - 95f) < 5f;
                    bool ticks = (r > 198f && r < 232f) && (Mathf.Abs(Mathf.Sin(ang * 6f)) < 0.08f);
                    bool crossX = (r < 72f) && (Mathf.Abs(Mathf.Abs(p.x) - Mathf.Abs(p.y)) < 6.5f);
                    if (outerRing || midRing || innerRing || ticks || crossX)
                        circ.SetPixel(x, y, cyan);
                }
            }
            SavePng(circ, $"{TexDir}/DespertarCircle.png");

            // 3. AcidPuddle.png
            var acid = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            ClearTex(acid, new Color(0, 0, 0, 0));
            for (int y = 0; y < 256; y++)
            {
                for (int x = 0; x < 256; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(128, 128));
                    if (d < 112f)
                    {
                        bool rim = d > 105f;
                        bool spot1 = Vector2.Distance(new Vector2(x, y), new Vector2(96, 138)) < 18f;
                        bool spot2 = Vector2.Distance(new Vector2(x, y), new Vector2(158, 114)) < 14f;
                        Color c = rim ? new Color(0.11f, 0.18f, 0.07f, 1f) :
                                  (spot1 || spot2) ? new Color(0.18f, 0.28f, 0.09f, 1f) :
                                  new Color(0.58f, 0.86f, 0.25f, 0.96f);
                        acid.SetPixel(x, y, c);
                    }
                }
            }
            SavePng(acid, $"{TexDir}/AcidPuddle.png");

            // 4. SewerGrate.png
            var grate = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            for (int y = 0; y < 128; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    bool frame = x < 10 || x > 118 || y < 10 || y > 118;
                    bool bar = (x % 22) < 8;
                    grate.SetPixel(x, y, (frame || bar) ? new Color(0.24f, 0.26f, 0.30f, 1f) : new Color(0.05f, 0.06f, 0.08f, 1f));
                }
            }
            SavePng(grate, $"{TexDir}/SewerGrate.png");

            // 5. OccultSigil.png
            var sigil = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            ClearTex(sigil, new Color(0, 0, 0, 0));
            for (int y = 0; y < 256; y++)
            {
                for (int x = 0; x < 256; x++)
                {
                    Vector2 p = new Vector2(x - 128, y - 128);
                    float r = p.magnitude;
                    float a = Mathf.Atan2(p.y, p.x);
                    if (Mathf.Abs(r - 110f) < 4f || Mathf.Abs(r - 85f) < 3f || (r < 85f && Mathf.Abs(Mathf.Sin(a * 2.5f)) < 0.06f))
                        sigil.SetPixel(x, y, new Color(0.06f, 0.07f, 0.09f, 0.85f));
                }
            }
            SavePng(sigil, $"{TexDir}/OccultSigil.png");
        }

        private static void ClearTex(Texture2D tex, Color col)
        {
            var pixels = tex.GetPixels();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = col;
            tex.SetPixels(pixels);
        }

        private static void SavePng(Texture2D tex, string path)
        {
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }

        private static void EnsureDir(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        }
    }
}
