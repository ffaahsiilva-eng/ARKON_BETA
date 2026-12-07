using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Arkon.Editor
{
    /// <summary>
    /// Rebuilds Assets/Scenes/ArkonMain.unity to match the reference video:
    /// painted isometric dungeon courtyard, warm lamp/brazier pools, cold ambient,
    /// raised stone walls with caps, props, HUD and enemies.
    /// </summary>
    public static class ArkonSceneBuilder
    {
        private const string TexDir = "Assets/Textures";
        private const string MatDir = "Assets/Materials";
        private const string ScenePath = "Assets/Scenes/ArkonMain.unity";
        private const string LampModelPath = "Assets/Models/PosteRua.glb";
        private const string LampMaterialPath = "Assets/Materials/PosteRuaToon.mat";
        private const float LampHeight = 2.62f;
        private const string MonsterModelPath = "Assets/Models/MonstroKeron.glb";
        private const string MonsterMaterialPath = "Assets/Materials/MonstroKeronToon.mat";
        private const string MonsterAvatarPath = "Assets/Models/KeronAvatar.asset";
        private const string MonsterWalkFbx = "Assets/Animations/KeronAndando.fbx";
        private const string MonsterAttackFbx = "Assets/Animations/KeronAtaque.fbx";
        private const string MonsterWalkClipPath = "Assets/Animations/KeronWalk.anim";
        private const string MonsterAttackClipPath = "Assets/Animations/KeronAttack.anim";
        private const string MonsterControllerPath = "Assets/Animations/KeronMonster.controller";

        private static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit");
        private static Shader UnlitShader => Shader.Find("Universal Render Pipeline/Unlit");

        [MenuItem("Arkon/Rebuild Exact Scene")]
        public static void BuildAll()
        {
            EnsureDir(TexDir);
            EnsureDir(MatDir);
            EnsureDir(TexDir + "/Gen");
            EnsureDir("Assets/Scenes");
            EnsureDir("Assets/Settings");

            SetupURPAsset();
            BakeTextures();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Reconstrói na cena atual (sem NewScene): trocar de cena com alterações
            // não salvas abre o diálogo modal "Salvar Cena".
            var scene = BeginBuildScene();

            var pal = CreatePalette();

            BuildAtmosphere();
            BuildGround(pal);
            BuildWalls(pal);
            BuildProps(pal);

            var hud = BuildHUD();
            var despertar = BuildDespertar(pal);
            var player = BuildPlayer(pal, hud, despertar.circle, despertar.light);

            PrepareMonsterAnimation();
            BuildEnemies(pal);
            BuildCamera(player.transform);
            BuildPostProcessing();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[ArkonSceneBuilder] Scene rebuilt at " + ScenePath);
        }

        // Deixa a cena de destino limpa e ativa, sem abrir nenhum diálogo do editor:
        // salva o que estiver sujo (com caminho, ou no ScenePath se a cena for nova),
        // abre ArkonMain e apaga os objetos raiz para o build recriar tudo.
        private static UnityEngine.SceneManagement.Scene BeginBuildScene()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty)
            {
                string path = string.IsNullOrEmpty(active.path) ? ScenePath : active.path;
                EditorSceneManager.SaveScene(active, path);
            }

            UnityEngine.SceneManagement.Scene scene;
            if (!string.IsNullOrEmpty(active.path) && active.path == ScenePath)
                scene = active;
            else if (System.IO.File.Exists(ScenePath))
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            foreach (var go in scene.GetRootGameObjects())
                Object.DestroyImmediate(go);
            return scene;
        }

        // ---------------------------------------------------------------- palette

        private class Palette
        {
            public Material SlateFloor, SandFloor, BrickFace, BrickFaceWarm, BrickDark, WallTop, Curb, DarkVoid;
            public Material Iron, DarkIron, Wood, WoodDark, Bone, Crystal;
            public Material LampGlow, FireGlow, CrystalGlow, Halo, Shadow, Slash, Lance;
            public Material GhoulSkin, GhoulCloth, ChimeraBody, ChimeraTail, ImpBody, ImpHorn;
            public Material SigilMat, GrateMat, AcidMat;
        }

        private static Palette CreatePalette()
        {
            var p = new Palette
            {
                SlateFloor = TexturedMat("SlateFloorMat", TexDir + "/Gen/slate_floor.png", Color.white),
                SandFloor = TexturedMat("SandFloorMat", TexDir + "/Gen/sand_floor.png", new Color(0.98f, 0.95f, 0.9f)),
                BrickFace = TexturedMat("BrickFaceMat", TexDir + "/Gen/brick_cool.png", Color.white),
                BrickFaceWarm = TexturedMat("BrickFaceWarmMat", TexDir + "/Gen/brick_warm.png", new Color(1f, 0.88f, 0.74f)),
                BrickDark = TexturedMat("BrickDarkMat", TexDir + "/Gen/brick_cool.png", new Color(0.46f, 0.48f, 0.54f)),
                WallTop = TexturedMat("WallTopMat", TexDir + "/Gen/wall_top.png", Color.white),
                Curb = TexturedMat("CurbMat", TexDir + "/Gen/curb.png", Color.white),
                DarkVoid = GetOrCreate("DarkVoidMat", LitShader, new Color(0.05f, 0.055f, 0.075f)),
                Iron = GetOrCreate("IronMat", LitShader, new Color(0.22f, 0.24f, 0.29f)),
                DarkIron = GetOrCreate("DarkIronMat", LitShader, new Color(0.12f, 0.13f, 0.16f)),
                Wood = GetOrCreate("WoodBarrelMat", LitShader, new Color(0.44f, 0.31f, 0.19f)),
                WoodDark = GetOrCreate("WoodDarkMat", LitShader, new Color(0.27f, 0.19f, 0.12f)),
                Bone = GetOrCreate("BoneMat", LitShader, new Color(0.79f, 0.77f, 0.72f)),
                Crystal = EmissiveMat("CrystalMat", new Color(0.45f, 0.9f, 0.45f), new Color(0.35f, 0.95f, 0.35f), 2.2f),
                LampGlow = EmissiveMat("LanternGlowMat", new Color(1f, 0.88f, 0.55f), new Color(1f, 0.78f, 0.35f), 1.6f),
                FireGlow = EmissiveMat("FireGlowMat", new Color(1f, 0.55f, 0.18f), new Color(1f, 0.45f, 0.1f), 1.1f),
                CrystalGlow = EmissiveMat("CrystalGlowMat", new Color(0.5f, 1f, 0.5f), new Color(0.4f, 1f, 0.4f), 2.0f),
                Halo = CreateTransparentMat("HaloMat", TexDir + "/Gen/halo.png", Color.white, true),
                Shadow = CreateTransparentMat("ContactShadowMat", TexDir + "/Gen/shadow.png", new Color(0.015f, 0.018f, 0.028f, 0.8f), false),
                Slash = EmissiveMat("CyanSlashMat", new Color(0.3f, 0.9f, 1f), new Color(0.2f, 0.85f, 1f), 2.8f),
                Lance = EmissiveMat("SilverLanceMat", Color.white, new Color(0.85f, 0.95f, 1f), 3f),
                GhoulSkin = GetOrCreate("GhoulSkinMat", LitShader, new Color(0.79f, 0.78f, 0.73f)),
                GhoulCloth = GetOrCreate("GhoulClothMat", LitShader, new Color(0.22f, 0.2f, 0.19f)),
                ChimeraBody = GetOrCreate("ChimeraBodyMat", LitShader, new Color(0.73f, 0.67f, 0.58f)),
                ChimeraTail = GetOrCreate("ChimeraRedTailMat", LitShader, new Color(0.74f, 0.19f, 0.19f)),
                ImpBody = GetOrCreate("ImpBodyMat", LitShader, new Color(0.74f, 0.17f, 0.17f)),
                ImpHorn = GetOrCreate("ImpHornMat", LitShader, new Color(0.95f, 0.5f, 0.08f)),
                SigilMat = CreateTransparentMat("OccultSigilMat", TexDir + "/Gen/sigil.png", Color.white, false),
                GrateMat = TexturedMat("SewerGrateMat", TexDir + "/Gen/grate.png", Color.white),
                AcidMat = CreateTransparentMat("AcidPuddleMat", TexDir + "/Gen/acid.png", new Color(0.5f, 0.58f, 0.3f, 0.8f), false)
            };
            EnsureFireMaterial();
            return p;
        }

        private static void EnsureFireMaterial()
        {
            var path = MatDir + "/FireParticleMat.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return;
            var mat = new Material(shader);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetColor("_BaseColor", new Color(1f, 0.62f, 0.16f, 0.95f));
            AssetDatabase.CreateAsset(mat, path);
        }

        private static void BuildAtmosphere()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.21f, 0.25f, 0.34f);
            RenderSettings.ambientEquatorColor = new Color(0.145f, 0.165f, 0.23f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.055f, 0.075f);
            RenderSettings.fog = false;

            var dirGo = new GameObject("MoonLight");
            var dir = dirGo.AddComponent<Light>();
            dir.type = LightType.Directional;
            dir.color = new Color(0.55f, 0.66f, 0.92f);
            dir.intensity = 0.45f;
            dir.shadows = LightShadows.Soft;
            dir.shadowStrength = 0.42f;
            dir.shadowBias = 0.08f;
            dir.shadowNormalBias = 0.9f;
            dirGo.transform.rotation = Quaternion.Euler(58f, -30f, 0f);
        }

        // ------------------------------------------------------------------ ground

        private static void BuildGround(Palette pal)
        {
            var envRoot = new GameObject("Environment").transform;

            // platform slab: floor + visible thickness so it does not look like a floating plane
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "DungeonSlab";
            slab.transform.SetParent(envRoot, false);
            slab.transform.position = new Vector3(0f, -3.26f, 0f);
            slab.transform.localScale = new Vector3(26.6f, 6.4f, 26.6f);
            slab.GetComponent<Renderer>().sharedMaterial = pal.DarkVoid;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "SlateFloor";
            floor.transform.SetParent(envRoot, false);
            floor.transform.position = new Vector3(0f, 0f, 0f);
            floor.transform.localScale = new Vector3(2.6f, 1f, 2.6f); // 26 x 26 units
            var floorRend = floor.GetComponent<Renderer>();
            floorRend.sharedMaterial = pal.SlateFloor;
            SetTiling(floorRend, 7.8f, 7.8f);

            // foundation faces under the near parapet: the terrace reads as a thick stone block
            // dropping into the void instead of a thin plane
            var cliffS = CreateBox(envRoot, "CliffFace_S", new Vector3(0f, -1.35f, -13.52f), new Vector3(26.9f, 2.6f, 0.5f), pal.BrickDark);
            if (cliffS != null) SetTiling(cliffS.GetComponent<Renderer>(), 9f, 1f);
            var cliffW = CreateBox(envRoot, "CliffFace_W", new Vector3(-13.52f, -1.35f, 0f), new Vector3(0.5f, 2.6f, 26.9f), pal.BrickDark);
            if (cliffW != null) SetTiling(cliffW.GetComponent<Renderer>(), 9f, 1f);

            // sandstone chamber floor, slightly raised, in the north-west section
            var sand = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sand.name = "SandFloor";
            sand.transform.SetParent(envRoot, false);
            sand.transform.position = new Vector3(-6.6f, 0.025f, 6.6f);
            sand.transform.localScale = new Vector3(1.22f, 1f, 1.22f); // 12.2 x 12.2
            var sandRend = sand.GetComponent<Renderer>();
            sandRend.sharedMaterial = pal.SandFloor;
            SetTiling(sandRend, 2.5f, 2.5f);

            // stone rim around the walkway
            BuildRim(envRoot, pal);

            // floor decals
            CreateQuadDecal(envRoot, "SewerGrate", new Vector3(2.6f, 0.012f, -5.8f), new Vector3(1.5f, 1.5f, 1f), pal.GrateMat);
            CreateQuadDecal(envRoot, "SewerGrate2", new Vector3(9.4f, 0.012f, -10.2f), new Vector3(1.2f, 1.2f, 1f), pal.GrateMat);
            CreateQuadDecal(envRoot, "OccultSigil", new Vector3(-6.6f, 0.032f, 7.6f), new Vector3(3.6f, 3.6f, 1f), pal.SigilMat);
            CreateQuadDecal(envRoot, "OccultSigil2", new Vector3(-3.0f, 0.032f, 2.8f), new Vector3(2.4f, 2.4f, 1f), pal.SigilMat);
            CreateQuadDecal(envRoot, "OccultSigil3", new Vector3(7.2f, 0.032f, -7.4f), new Vector3(2.0f, 2.0f, 1f), pal.SigilMat);

            CreateQuadDecal(envRoot, "Stain_4", new Vector3(0.4f, 0.011f, -6.0f), new Vector3(3.4f, 2.4f, 1f), pal.Shadow);
            CreateQuadDecal(envRoot, "Stain_5", new Vector3(5.6f, 0.011f, -2.6f), new Vector3(2.8f, 2.0f, 1f), pal.Shadow);
            CreateQuadDecal(envRoot, "Stain_6", new Vector3(-3.4f, 0.011f, -4.4f), new Vector3(3.0f, 2.2f, 1f), pal.Shadow);
            CreateQuadDecal(envRoot, "Stain_7", new Vector3(8.2f, 0.011f, -9.2f), new Vector3(2.6f, 1.9f, 1f), pal.Shadow);
            CreateQuadDecal(envRoot, "Stain_8", new Vector3(-10.6f, 0.011f, 4.2f), new Vector3(2.8f, 2.0f, 1f), pal.Shadow);
            CreateQuadDecal(envRoot, "Stain_9", new Vector3(11.4f, 0.011f, 6.4f), new Vector3(2.2f, 1.6f, 1f), pal.Shadow);

            // Vazamentos sempre encostados nos ralos ou na base das paredes.
            CreateAcidPuddle(envRoot, "AcidPuddle_1", new Vector3(3.9f, 0.02f, -6.8f), new Vector3(1.9f, 1.6f, 1f), pal);
            CreateAcidPuddle(envRoot, "AcidPuddle_2", new Vector3(10.8f, 0.02f, -9.4f), new Vector3(1.7f, 1.4f, 1f), pal);
            CreateAcidPuddle(envRoot, "AcidPuddle_3", new Vector3(2.9f, 0.02f, -10.9f), new Vector3(1.5f, 1.2f, 1f), pal);
            CreateAcidPuddle(envRoot, "AcidPuddle_4", new Vector3(11.3f, 0.02f, 4.6f), new Vector3(1.6f, 1.3f, 1f), pal);
        }

        private static void BuildRim(Transform parent, Palette pal)
        {
            // low carved border running along the outside of the walkway
            const float y = 0.14f;
            CreateBox(parent, "Rim_South", new Vector3(0f, y, -12.35f), new Vector3(25.8f, 0.28f, 0.55f), pal.Curb);
            CreateBox(parent, "Rim_East", new Vector3(12.35f, y, 0f), new Vector3(0.55f, 0.28f, 25.8f), pal.Curb);

            // dark top strip just past the rim, reads as the void edge
            CreateBox(parent, "VoidEdge_S", new Vector3(0f, 0.05f, -13.95f), new Vector3(27f, 0.1f, 1.2f), pal.DarkVoid);
            CreateBox(parent, "VoidEdge_E", new Vector3(13.95f, 0.05f, 0f), new Vector3(1.2f, 0.1f, 27f), pal.DarkVoid);
        }

        // ------------------------------------------------------------------- walls

        private static void BuildWalls(Palette pal)
        {
            var root = new GameObject("Walls").transform;

            // far edges: tall outer walls
            IsoWall(root, "Wall_North", new Vector3(-13.0f, 0f, 13.0f), new Vector3(13.0f, 0f, 13.0f), 1.0f, 3.2f, pal.BrickFace, pal.WallTop);
            IsoWall(root, "Wall_East", new Vector3(13.0f, 0f, -13.0f), new Vector3(13.0f, 0f, 13.0f), 1.0f, 3.4f, pal.BrickFace, pal.WallTop);

            // near edges: thick carved parapet over the drop
            IsoWall(root, "Wall_South", new Vector3(-13.0f, 0f, -13.0f), new Vector3(13.0f, 0f, -13.0f), 0.9f, 1.35f, pal.BrickFaceWarm, pal.Curb, true);
            IsoWall(root, "Wall_West", new Vector3(-13.0f, 0f, -13.0f), new Vector3(-13.0f, 0f, 13.0f), 0.9f, 1.35f, pal.BrickFaceWarm, pal.Curb, true);

            // solid parapet corner: the drop reads as one continuous stone edge
            CreateBox(root, "CornerBlock", new Vector3(-12.55f, 0.68f, -12.55f), new Vector3(1.9f, 1.36f, 1.9f), pal.BrickFaceWarm);

            // divider enclosing the sandstone chamber (north-west quadrant)
            IsoWall(root, "Divider_A", new Vector3(-0.5f, 0f, 0.2f), new Vector3(-0.5f, 0f, 13.0f), 0.9f, 1.85f, pal.BrickFace, pal.WallTop);
            IsoWall(root, "Divider_B", new Vector3(-13.0f, 0f, 0.2f), new Vector3(-3.6f, 0f, 0.2f), 0.9f, 1.85f, pal.BrickFace, pal.WallTop);

            // gate posts on both sides of the chamber opening
            CreateBox(root, "GatePost_L", new Vector3(-3.85f, 1.05f, 0.2f), new Vector3(0.45f, 2.1f, 1.05f), pal.BrickFace);
            CreateBox(root, "GatePost_R", new Vector3(-0.85f, 1.05f, 0.2f), new Vector3(0.45f, 2.1f, 1.05f), pal.BrickFace);
            CreateBox(root, "GatePost_L_Cap", new Vector3(-3.85f, 2.19f, 0.2f), new Vector3(0.55f, 0.18f, 1.15f), pal.WallTop);
            CreateBox(root, "GatePost_R_Cap", new Vector3(-0.85f, 2.19f, 0.2f), new Vector3(0.55f, 0.18f, 1.15f), pal.WallTop);

            // interior divider crossing the eastern walkway, gives the bigger map structure
            IsoWall(root, "Divider_C", new Vector3(4.6f, 0f, -13.0f), new Vector3(4.6f, 0f, -8.2f), 0.8f, 1.05f, pal.BrickFace, pal.WallTop);

            // colunata: quatro pilares negros marcando a praÃ§a central em simetria
            CreatePillar(root, "BlackPillar_1", new Vector3(2.2f, 0f, 1.0f), pal);
            CreatePillar(root, "BlackPillar_2", new Vector3(9.2f, 0f, 1.0f), pal);
            CreatePillar(root, "BlackPillar_3", new Vector3(2.2f, 0f, 6.4f), pal);
            CreatePillar(root, "BlackPillar_4", new Vector3(9.2f, 0f, 6.4f), pal);

            // wall stains on the floor next to the walls
            CreateQuadDecal(root, "Stain_1", new Vector3(2.4f, 0.011f, 6.6f), new Vector3(2.6f, 1.8f, 1f), pal.Shadow);
            CreateQuadDecal(root, "Stain_2", new Vector3(-2.2f, 0.011f, -6.4f), new Vector3(3.0f, 2.0f, 1f), pal.Shadow);
            CreateQuadDecal(root, "Stain_3", new Vector3(8.6f, 0.011f, 3.2f), new Vector3(2.4f, 1.7f, 1f), pal.Shadow);
        }

        private static void IsoWall(Transform parent, string name, Vector3 a, Vector3 b, float thickness, float height, Material face, Material top, bool engravedTop = false)
        {
            float length = Vector3.Distance(a, b);
            Vector3 mid = (a + b) * 0.5f;
            bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);

            var body = CreateBox(parent, name, mid + Vector3.up * (height * 0.5f),
                alongX ? new Vector3(length, height, thickness) : new Vector3(thickness, height, length), face);
            if (body != null)
            {
                var r = body.GetComponent<Renderer>();
                SetTiling(r, length / 3.4f, Mathf.Max(1f, height / 2.6f));
            }

            var cap = CreateBox(parent, name + "_Cap", mid + Vector3.up * (height + 0.09f),
                alongX ? new Vector3(length + 0.22f, 0.18f, thickness + 0.22f) : new Vector3(thickness + 0.22f, 0.18f, length + 0.22f), top);
            if (cap != null) SetTiling(cap.GetComponent<Renderer>(), engravedTop ? length / 2.2f : length / 4f, engravedTop ? 1f : 0.5f);

            // base plinth: grounds the wall instead of it floating
            var plinth = CreateBox(parent, name + "_Base", mid + Vector3.up * 0.09f,
                alongX ? new Vector3(length + 0.1f, 0.18f, thickness + 0.12f) : new Vector3(thickness + 0.12f, 0.18f, length + 0.1f), top);
            if (plinth != null) SetTiling(plinth.GetComponent<Renderer>(), length / 3f, 0.4f);
        }

        // ------------------------------------------------------------------- props

        private static void BuildProps(Palette pal)
        {
            var root = new GameObject("Props").transform;

            // ChÃ£o do pÃ¡tio dividido em 3 ruas: os postes marcam duas fileiras retas,
            // alinhados na mesma malha do piso (z = 3 e z = -3.6).
            CreateLampPost(root, "Streetlamp_1", new Vector3(2.0f, 0f, 3.0f), pal);
            CreateLampPost(root, "Streetlamp_2", new Vector3(7.0f, 0f, 3.0f), pal);
            CreateLampPost(root, "Streetlamp_3", new Vector3(11.0f, 0f, 3.0f), pal);
            CreateLampPost(root, "Streetlamp_4", new Vector3(2.0f, 0f, -3.6f), pal);
            CreateLampPost(root, "Streetlamp_5", new Vector3(7.0f, 0f, -3.6f), pal);
            CreateLampPost(root, "Streetlamp_6", new Vector3(11.0f, 0f, -3.6f), pal);

            // CÃ¢mara de arenito: um braseiro em cada canto da sala e um no portÃ£o.
            CreateBrazier(root, "Brazier_1", new Vector3(-11.4f, 0f, 1.6f), pal);
            CreateBrazier(root, "Brazier_2", new Vector3(-1.8f, 0f, 1.6f), pal);
            CreateBrazier(root, "Brazier_3", new Vector3(-11.4f, 0f, 11.4f), pal);
            CreateBrazier(root, "Brazier_4", new Vector3(-1.8f, 0f, 11.4f), pal);
            CreateBrazier(root, "Brazier_5", new Vector3(-2.35f, 0f, -1.6f), pal);

            // Cristal verde na borda sul, ladeado pelo portÃ£o de ferro.
            CreateGreenCrystal(root, new Vector3(0.9f, 0f, -11.6f), pal);

            // DepÃ³sito encostado na parede leste: barris em duas fileiras.
            CreateBarrel(root, "Barrel_1", new Vector3(12.2f, 0f, 2.6f), pal);
            CreateBarrel(root, "Barrel_2", new Vector3(11.5f, 0f, 2.0f), pal);
            CreateBarrel(root, "Barrel_3", new Vector3(12.2f, 0f, 1.0f), pal);
            CreateBarrel(root, "Barrel_4", new Vector3(11.5f, 0f, 0.4f), pal);
            CreateBarrel(root, "Barrel_5", new Vector3(12.2f, 0f, -0.6f), pal);
            CreateBarrel(root, "Barrel_6", new Vector3(11.5f, 0f, -1.2f), pal);
            CreateBarrel(root, "Barrel_7", new Vector3(12.2f, 0f, 12.0f), pal);
            CreateBarrel(root, "Barrel_8", new Vector3(11.2f, 0f, 12.3f), pal);

            // Guindastes de poÃ§o recostados nas paredes, sempre virados para dentro.
            CreateWellCrane(root, "WellCrane_1", new Vector3(10.6f, 0f, 7.6f), 0f, pal);
            CreateWellCrane(root, "WellCrane_2", new Vector3(-11.2f, 0f, -4.6f), 90f, pal);
            CreateWellCrane(root, "WellCrane_3", new Vector3(8.2f, 0f, 11.8f), 0f, pal);
            CreateWellCrane(root, "WellCrane_4", new Vector3(-6.4f, 0f, -12.0f), 0f, pal);

            // PortÃ£o da cÃ¢mara e cercas acompanhando as paredes.
            CreateIronFence(root, "Gate_L", new Vector3(-2.95f, 0f, 0.2f), 0f, pal);
            CreateIronFence(root, "Gate_R", new Vector3(-1.2f, 0f, 0.2f), 0f, pal);
            CreateIronFence(root, "Fence_2", new Vector3(7.0f, 0f, -12.2f), 0f, pal);
            CreateIronFence(root, "Fence_3", new Vector3(12.2f, 0f, 5.0f), 90f, pal);

            // Entulho sÃ³ no pÃ© das paredes, deixando as ruas limpas.
            CreateRubble(root, "Rubble_1", new Vector3(-12.2f, 0f, -6.4f), pal);
            CreateRubble(root, "Rubble_2", new Vector3(-11.5f, 0f, -10.8f), pal);
            CreateRubble(root, "Rubble_3", new Vector3(-8.0f, 0f, -12.2f), pal);
            CreateRubble(root, "Rubble_4", new Vector3(-3.2f, 0f, -12.1f), pal);
            CreateRubble(root, "Rubble_5", new Vector3(1.0f, 0f, -12.2f), pal);
            CreateRubble(root, "Rubble_6", new Vector3(7.8f, 0f, -12.1f), pal);
            CreateRubble(root, "Rubble_7", new Vector3(11.0f, 0f, -12.2f), pal);
            CreateRubble(root, "Rubble_8", new Vector3(12.2f, 0f, -9.0f), pal);
            CreateRubble(root, "Rubble_9", new Vector3(12.2f, 0f, 8.4f), pal);
            CreateRubble(root, "Rubble_10", new Vector3(8.0f, 0f, 12.1f), pal);
            CreateRubble(root, "Rubble_11", new Vector3(2.0f, 0f, 12.0f), pal);
            CreateRubble(root, "Rubble_12", new Vector3(-12.2f, 0f, 9.4f), pal);
            CreateRubble(root, "Rubble_13", new Vector3(-12.2f, 0f, -2.0f), pal);
            CreateRubble(root, "Rubble_14", new Vector3(-5.0f, 0f, -12.2f), pal);

            // Caixotes empilhados no canto nordeste e junto Ã  parede sul.
            CreateCrate(root, "Crate_1", new Vector3(10.9f, 0f, 10.2f), pal);
            CreateCrate(root, "Crate_2", new Vector3(12.0f, 0f, 9.4f), pal);
            CreateCrate(root, "Crate_3", new Vector3(11.5f, 0f, 11.1f), pal);
            CreateCrate(root, "Crate_4", new Vector3(2.4f, 0f, -10.6f), pal);
            CreateCrate(root, "Crate_5", new Vector3(-8.6f, 0f, -11.4f), pal);

            // CemitÃ©rio esquecido: uma fileira reta de lÃ¡pides no sudoeste.
            CreateGrave(root, "Grave_1", new Vector3(-10.8f, 0f, -9.6f), -6f, pal);
            CreateGrave(root, "Grave_2", new Vector3(-9.6f, 0f, -9.6f), 4f, pal);
            CreateGrave(root, "Grave_3", new Vector3(-8.4f, 0f, -9.6f), -3f, pal);
            CreateGrave(root, "Grave_4", new Vector3(-7.2f, 0f, -9.6f), 7f, pal);
            CreateGrave(root, "Grave_5", new Vector3(-6.0f, 0f, -9.6f), -5f, pal);

            // Ãrea de treino: trÃªs bonecos em fileira no pÃ¡tio leste.
            CreateDummy(root, "Dummy_1", new Vector3(6.6f, 0f, -7.4f), pal);
            CreateDummy(root, "Dummy_2", new Vector3(8.2f, 0f, -7.4f), pal);
            CreateDummy(root, "Dummy_3", new Vector3(9.8f, 0f, -7.4f), pal);
        }

        private static void CreateLampPost(Transform parent, string name, Vector3 pos, Palette pal)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;

            // Modelo de poste em cartoon; luz amarela e halo ficam dentro do lampiÃ£o.
            AttachLampModel(root);

            var lampLight = CreateTransparentMat("LampHaloMat", TexDir + "/Gen/halo.png", new Color(1f, 0.74f, 0.26f, 0.95f), true);
            var bulbMat = EmissiveMat("LampBulbMat", new Color(1f, 0.74f, 0.18f), new Color(1f, 0.52f, 0.06f), 1.15f);
            CreatePart(root, "LampBulb", PrimitiveType.Sphere, new Vector3(0f, 2.06f, 0f), new Vector3(0.17f, 0.20f, 0.17f), bulbMat, null);
            CreateGlow(root, new Vector3(0f, 2.06f, 0f), 1.55f, lampLight);
            CreatePointLight(root, new Vector3(0f, 2.06f, 0f), new Color(1f, 0.74f, 0.34f), 8.5f, 2.8f, false);
            CreateGroundPool(root, "LampPool", new Vector3(0f, 0.012f, 0f), 5.4f, new Color(1f, 0.72f, 0.36f, 0.32f), pal);
        }

        // Instancia o PosteRua.glb, aplica o material toon e assenta a base em y = 0.
        private static void AttachLampModel(Transform root)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LampModelPath);
            if (prefab == null)
            {
                AssetDatabase.ImportAsset(LampModelPath,
                    ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LampModelPath);
            }
            if (prefab == null) return;

            var model = Object.Instantiate(prefab, root);
            model.name = "PosteRuaModel";
            model.transform.localRotation = Quaternion.identity;
            model.transform.localPosition = Vector3.zero;
            model.transform.localScale = Vector3.one;

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            var material = EnsureLampMaterial(renderers);
            foreach (var r in renderers)
            {
                if (material != null) r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            Bounds worldBounds = new Bounds();
            bool hasBounds = false;
            foreach (var r in renderers)
            {
                if (!hasBounds) { worldBounds = r.bounds; hasBounds = true; }
                else worldBounds.Encapsulate(r.bounds);
            }
            // glTFast deixa bounds vazios no editor; usa os vÃ©rtices como fallback.
            if (!hasBounds || worldBounds.size.y < 0.001f)
            {
                Bounds local;
                if (!TryComputeVertexBounds(model.transform, out local) || local.size.y < 0.001f) return;
                float sv = LampHeight / local.size.y;
                model.transform.localScale = Vector3.one * sv;
                model.transform.localPosition = new Vector3(-local.center.x * sv, -local.min.y * sv, -local.center.z * sv);
                return;
            }

            float s = LampHeight / worldBounds.size.y;
            model.transform.localScale = Vector3.one * s;
            Vector3 localCenter = root.InverseTransformPoint(worldBounds.center);
            Vector3 localMin = root.InverseTransformPoint(worldBounds.min);
            model.transform.localPosition = new Vector3(-localCenter.x * s, -localMin.y * s, -localCenter.z * s);
        }

        // Bounds reais a partir dos vÃ©rtices, no espaÃ§o local do modelo.
        private static bool TryComputeVertexBounds(Transform model, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            var matrix = model.worldToLocalMatrix;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || mesh.vertexCount == 0) continue;
                var m = matrix * mf.transform.localToWorldMatrix;
                var verts = mesh.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 p = m.MultiplyPoint3x4(verts[i]);
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            return any;
        }

        private static Material EnsureLampMaterial(Renderer[] renderers)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(LampMaterialPath);
            if (mat == null)
            {
                var shader = Shader.Find("Arkon/ToonOutline");
                if (shader == null) return null;
                Texture texture = null;
                foreach (var r in renderers)
                {
                    if (r.sharedMaterial != null && r.sharedMaterial.mainTexture != null)
                        texture = r.sharedMaterial.mainTexture;
                }
                mat = new Material(shader) { name = "PosteRuaToon" };
                mat.SetTexture("_BaseMap", texture);
                mat.SetTexture("_MainTex", texture);
                EnsureDir(MatDir);
                AssetDatabase.CreateAsset(mat, LampMaterialPath);
                AssetDatabase.SaveAssets();
            }
            else
            {
                foreach (var r in renderers)
                {
                    if (r.sharedMaterial != null && r.sharedMaterial.mainTexture != null)
                    {
                        mat.SetTexture("_BaseMap", r.sharedMaterial.mainTexture);
                        mat.SetTexture("_MainTex", r.sharedMaterial.mainTexture);
                        break;
                    }
                }
            }
            mat.shader = Shader.Find("Arkon/ToonOutline");
            mat.SetColor("_BaseColor", new Color(1.15f, 1.12f, 1.08f, 1f));
            mat.SetColor("_Color", Color.white);
            mat.SetColor("_OutlineColor", new Color(0.06f, 0.05f, 0.06f, 1f));
            mat.SetFloat("_OutlineWidth", 0.009f);
            mat.SetColor("_ShadowTint", new Color(0.70f, 0.72f, 0.82f, 1f));
            mat.SetColor("_RimColor", new Color(0.08f, 0.06f, 0.03f, 1f));
            mat.SetFloat("_RimPower", 3.4f);
            // Vidro do lampiÃ£o: branco frio da textura vira Ã¢mbar da luz.
            mat.SetColor("_GlowTint", new Color(1f, 0.69f, 0.13f, 1f));
            mat.SetFloat("_GlowStart", 0.24f);
            mat.SetFloat("_GlowBoost", 2.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreateBrazier(Transform parent, string name, Vector3 pos, Palette pal)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;

            CreatePart(root, "Leg1", PrimitiveType.Cylinder, new Vector3(0.22f, 0.3f, 0.16f), new Vector3(0.07f, 0.32f, 0.07f), pal.Iron, Quaternion.Euler(8f, 0f, -12f));
            CreatePart(root, "Leg2", PrimitiveType.Cylinder, new Vector3(-0.24f, 0.3f, 0.14f), new Vector3(0.07f, 0.32f, 0.07f), pal.Iron, Quaternion.Euler(8f, 0f, 12f));
            CreatePart(root, "Leg3", PrimitiveType.Cylinder, new Vector3(0f, 0.3f, -0.26f), new Vector3(0.07f, 0.32f, 0.07f), pal.Iron, Quaternion.Euler(-12f, 0f, 0f));
            CreatePart(root, "Bowl", PrimitiveType.Cylinder, new Vector3(0f, 0.66f, 0f), new Vector3(0.66f, 0.13f, 0.66f), pal.Iron, null);
            CreatePart(root, "BowlInner", PrimitiveType.Cylinder, new Vector3(0f, 0.72f, 0f), new Vector3(0.54f, 0.05f, 0.54f), pal.FireGlow, null);

            var fire = new GameObject("Fire").transform;
            fire.SetParent(root, false);
            fire.localPosition = new Vector3(0f, 0.78f, 0f);
            var ps = fire.gameObject.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.5f;
            main.startSpeed = 0.85f;
            main.startSize = 0.24f;
            main.startColor = new Color(1f, 0.55f, 0.14f, 0.95f);
            main.maxParticles = 60;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.13f;
            shape.angle = 8f;
            var emission = ps.emission;
            emission.rateOverTime = 26f;
            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0f), new GradientColorKey(new Color(0.95f, 0.35f, 0.06f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = grad;
            var psRend = fire.GetComponent<ParticleSystemRenderer>();
            psRend.sharedMaterial = LoadMat("FireParticleMat");

            CreateGlow(root, new Vector3(0f, 1.0f, 0f), 1.5f, pal.Halo);
            var light = CreatePointLight(root, new Vector3(0f, 1.25f, 0f), new Color(1f, 0.64f, 0.32f), 7.6f, 2.8f, false);
            light.gameObject.AddComponent<BrazierFlicker>().targetLight = light;
            CreateGroundPool(root, "BrazierPool", new Vector3(0f, 0.012f, 0f), 7.2f, new Color(1f, 0.6f, 0.22f, 0.38f), pal);
        }

        private static void CreateGreenCrystal(Transform parent, Vector3 pos, Palette pal)
        {
            var root = new GameObject("GreenCrystal").transform;
            root.SetParent(parent, false);
            root.position = pos;

            CreatePart(root, "RockBase", PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.9f, 0.09f, 0.9f), pal.WallTop, null);
            CreatePart(root, "Shard_Main", PrimitiveType.Cube, new Vector3(0f, 0.62f, 0f), new Vector3(0.26f, 1.05f, 0.26f), pal.Crystal, Quaternion.Euler(6f, 18f, -5f));
            CreatePart(root, "Shard_L", PrimitiveType.Cube, new Vector3(-0.24f, 0.36f, 0.1f), new Vector3(0.16f, 0.6f, 0.16f), pal.Crystal, Quaternion.Euler(-10f, 0f, 16f));
            CreatePart(root, "Shard_R", PrimitiveType.Cube, new Vector3(0.22f, 0.3f, -0.12f), new Vector3(0.14f, 0.5f, 0.14f), pal.Crystal, Quaternion.Euler(12f, 0f, -18f));

            CreateGlow(root, new Vector3(0f, 0.7f, 0f), 2.0f, pal.Halo);
            CreatePointLight(root, new Vector3(0f, 0.8f, 0f), new Color(0.5f, 1f, 0.45f), 4.6f, 2.2f, false);
            CreateGroundPool(root, "CrystalPool", new Vector3(0f, 0.012f, 0f), 4.6f, new Color(0.5f, 1f, 0.45f, 0.32f), pal);
        }

        private static void CreateBarrel(Transform parent, string name, Vector3 pos, Palette pal)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            CreatePart(root, "Body", PrimitiveType.Cylinder, new Vector3(0f, 0.42f, 0f), new Vector3(0.52f, 0.42f, 0.52f), pal.Wood, null);
            CreatePart(root, "HoopTop", PrimitiveType.Cylinder, new Vector3(0f, 0.7f, 0f), new Vector3(0.54f, 0.04f, 0.54f), pal.DarkIron, null);
            CreatePart(root, "HoopBottom", PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0f), new Vector3(0.54f, 0.04f, 0.54f), pal.DarkIron, null);
            CreateGroundShadow(root, 0.75f, pal);
        }

        private static void CreateWellCrane(Transform parent, string name, Vector3 pos, float yaw, Palette pal)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            CreatePart(root, "Post_A", PrimitiveType.Cube, new Vector3(-0.55f, 0.95f, 0f), new Vector3(0.18f, 1.9f, 0.18f), pal.WoodDark, null);
            CreatePart(root, "Post_B", PrimitiveType.Cube, new Vector3(0.85f, 0.95f, 0f), new Vector3(0.18f, 1.9f, 0.18f), pal.WoodDark, null);
            CreatePart(root, "Beam", PrimitiveType.Cube, new Vector3(0.15f, 1.82f, 0f), new Vector3(2.1f, 0.16f, 0.2f), pal.Wood, null);
            CreatePart(root, "Brace", PrimitiveType.Cube, new Vector3(-0.35f, 1.55f, 0f), new Vector3(0.75f, 0.1f, 0.14f), pal.WoodDark, Quaternion.Euler(0f, 0f, 32f));
            CreatePart(root, "Rope", PrimitiveType.Cylinder, new Vector3(1.05f, 1.2f, 0f), new Vector3(0.03f, 0.6f, 0.03f), pal.DarkIron, null);
            CreatePart(root, "Hook", PrimitiveType.Cube, new Vector3(1.05f, 0.58f, 0f), new Vector3(0.14f, 0.2f, 0.14f), pal.DarkIron, null);
            CreatePart(root, "Winch", PrimitiveType.Cylinder, new Vector3(-0.2f, 1.0f, 0f), new Vector3(0.055f, 0.18f, 0.44f), pal.DarkIron, Quaternion.Euler(0f, 0f, 90f));
            CreateGroundShadow(root, 1.9f, pal);
        }

        private static void CreateIronFence(Transform parent, string name, Vector3 pos, float yaw, Palette pal)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            for (int i = -3; i <= 3; i++)
            {
                CreatePart(root, "Bar_" + i, PrimitiveType.Cube, new Vector3(i * 0.24f, 0.52f, 0f), new Vector3(0.045f, 1.04f, 0.045f), pal.DarkIron, null);
                CreatePart(root, "Tip_" + i, PrimitiveType.Sphere, new Vector3(i * 0.24f, 1.08f, 0f), new Vector3(0.06f, 0.1f, 0.06f), pal.DarkIron, null);
            }
            CreatePart(root, "RailTop", PrimitiveType.Cube, new Vector3(0f, 0.9f, 0f), new Vector3(1.7f, 0.05f, 0.05f), pal.DarkIron, null);
            CreatePart(root, "RailBottom", PrimitiveType.Cube, new Vector3(0f, 0.2f, 0f), new Vector3(1.7f, 0.05f, 0.05f), pal.DarkIron, null);
        }

        private static void CreateGrave(Transform parent, string name, Vector3 pos, float yaw, Palette pal)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            CreatePart(root, "Base", PrimitiveType.Cube, new Vector3(0f, 0.07f, 0f), new Vector3(0.8f, 0.14f, 0.54f), pal.Curb, null);
            CreatePart(root, "Stone", PrimitiveType.Cube, new Vector3(0f, 0.53f, 0f), new Vector3(0.54f, 0.82f, 0.2f), pal.WallTop, Quaternion.Euler(-4f, 0f, 2f));
            CreatePart(root, "Top", PrimitiveType.Sphere, new Vector3(0f, 0.95f, 0f), new Vector3(0.54f, 0.24f, 0.2f), pal.WallTop, null);
            CreatePart(root, "CrossBar", PrimitiveType.Cube, new Vector3(0f, 0.6f, -0.13f), new Vector3(0.36f, 0.065f, 0.03f), pal.DarkIron, null);
            CreatePart(root, "CrossPost", PrimitiveType.Cube, new Vector3(0f, 0.58f, -0.13f), new Vector3(0.065f, 0.3f, 0.03f), pal.DarkIron, null);
            CreateGroundShadow(root, 0.6f, pal);
        }

        private static void CreateDummy(Transform parent, string name, Vector3 pos, Palette pal)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, 24f, 0f);

            CreatePart(root, "Pole", PrimitiveType.Cylinder, new Vector3(0f, 0.62f, 0f), new Vector3(0.09f, 0.62f, 0.09f), pal.WoodDark, null);
            CreatePart(root, "Cross", PrimitiveType.Cube, new Vector3(0f, 1.02f, 0f), new Vector3(0.92f, 0.08f, 0.08f), pal.WoodDark, null);
            CreatePart(root, "Sack", PrimitiveType.Capsule, new Vector3(0f, 0.86f, 0f), new Vector3(0.22f, 0.3f, 0.22f), pal.Bone, null);
            CreatePart(root, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.24f, 0f), new Vector3(0.18f, 0.18f, 0.18f), pal.Bone, null);
            CreatePart(root, "ArmL", PrimitiveType.Capsule, new Vector3(-0.46f, 0.98f, 0f), new Vector3(0.07f, 0.2f, 0.07f), pal.GhoulCloth, Quaternion.Euler(0f, 0f, 78f));
            CreatePart(root, "ArmR", PrimitiveType.Capsule, new Vector3(0.46f, 0.98f, 0f), new Vector3(0.07f, 0.2f, 0.07f), pal.GhoulCloth, Quaternion.Euler(0f, 0f, -78f));
            CreateGroundShadow(root, 0.7f, pal);
        }

        private static void CreateRubble(Transform parent, string name, Vector3 pos, Palette pal)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            var seed = Mathf.Abs(pos.x * 31f + pos.z * 17f);

            for (int i = 0; i < 5; i++)
            {
                float a = (i * 2.4f + seed) % 6.28f;
                float r = 0.12f + (i % 3) * 0.16f;
                var offset = new Vector3(Mathf.Cos(a) * r, 0.06f + (i % 2) * 0.05f, Mathf.Sin(a) * r);
                float s = 0.14f + (i % 3) * 0.06f;
                CreatePart(root, "Rock_" + i, PrimitiveType.Cube, offset, new Vector3(s, s * 0.7f, s * 0.9f), pal.WallTop,
                    Quaternion.Euler(i * 23f, i * 41f, i * 17f));
            }
            CreateGroundShadow(root, 0.7f, pal);
        }

        private static void CreateCrate(Transform parent, string name, Vector3 pos, Palette pal)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, 18f, 0f);
            CreatePart(root, "Box", PrimitiveType.Cube, new Vector3(0f, 0.34f, 0f), new Vector3(0.68f, 0.68f, 0.68f), pal.Wood, null);
            CreatePart(root, "BraceA", PrimitiveType.Cube, new Vector3(0f, 0.34f, -0.35f), new Vector3(0.72f, 0.08f, 0.05f), pal.WoodDark, Quaternion.Euler(0f, 0f, 42f));
            CreatePart(root, "BraceB", PrimitiveType.Cube, new Vector3(0f, 0.34f, 0.35f), new Vector3(0.72f, 0.08f, 0.05f), pal.WoodDark, Quaternion.Euler(0f, 0f, -42f));
            CreateGroundShadow(root, 0.9f, pal);
        }

        private static void CreatePillar(Transform parent, string name, Vector3 pos, Palette pal)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            CreatePart(root, "Body", PrimitiveType.Cylinder, new Vector3(0f, 0.95f, 0f), new Vector3(0.8f, 0.95f, 0.8f), GetOrCreate("BlackPillarMat", LitShader, new Color(0.10f, 0.105f, 0.13f)), null);
            CreatePart(root, "Top", PrimitiveType.Cylinder, new Vector3(0f, 1.92f, 0f), new Vector3(0.83f, 0.03f, 0.83f), GetOrCreate("BlackPillarMat", LitShader, new Color(0.10f, 0.105f, 0.13f)), null);
            CreateGroundShadow(root, 1.5f, pal);
        }

        private static void CreateAcidPuddle(Transform parent, string name, Vector3 pos, Vector3 scale, Palette pal)
        {
            // PoÃ§a puramente decorativa: sem collider nem dano.
            CreateQuadDecal(parent, name, pos, scale, pal.AcidMat);
        }

        // ------------------------------------------------------------------ player

        private class DespertarRig
        {
            public GameObject circle;
            public Light light;
        }

        private static DespertarRig BuildDespertar(Palette pal)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "DespertarMagicCircle";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(6.4f, 6.4f, 1f);
            var mat = CreateTransparentMat("DespertarCircleMat", TexDir + "/DespertarCircle.png", new Color(0.4f, 0.95f, 1f, 0.95f), true);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.SetActive(false);

            var lightGo = new GameObject("DespertarPointLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.25f, 0.88f, 1f);
            light.range = 8f;
            light.intensity = 4f;
            light.enabled = false;

            return new DespertarRig { circle = go, light = light };
        }

        private static GameObject BuildPlayer(Palette pal, ArkonHUD hud, GameObject despertarCircle, Light despertarLight)
        {
            var root = new GameObject("Player");
            var cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.radius = 0.36f;
            cc.height = 1.8f;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            var driver = root.AddComponent<PlayerAnimationDriver>();
            driver.visualRoot = visual;
            driver.speedParameter = "Speed";

            CreateGroundShadow(visual, 0.9f, pal);

            // Sigilo oculto sempre sob os pÃ©s do jogador, preso Ã  raiz (nÃ£o gira com o corpo).
            var sigilMat = CreateTransparentMat("PlayerSigilMat", TexDir + "/OccultSigil.png", Color.white, false);
            var sigil = CreateQuadDecal(root.transform, "PlayerSigil", new Vector3(0f, 0.022f, 0f), new Vector3(1.15f, 1.15f, 1f), sigilMat);
            sigil.transform.localPosition = new Vector3(0f, 0.022f, 0f);

            var playerComp = root.AddComponent<ArkonPlayer>();
            playerComp.visualRoot = visual;
            playerComp.hud = hud;

            var combat = root.AddComponent<PlayerCombat>();
            combat.despertarCircleObj = despertarCircle;
            combat.despertarLight = despertarLight;
            combat.lanceMaterial = pal.Lance;
            combat.slashMaterial = pal.Slash;
            combat.hud = hud;

            CharPrincipalSetup.Setup();

            AttachInventory(root);

            root.transform.position = new Vector3(1.6f, 0f, -1.2f);
            return root;
        }

        // InventÃ¡rio em papel-doll: slots de Asa/Arma/Escudo/AnÃ©is prontos e vazios.
        private static void AttachInventory(GameObject root)
        {
            root.AddComponent<InventoryUI>();
        }

        private static void BuildHunterFallback(Transform visual, Palette pal)
        {
            var coat = GetOrCreate("PlayerCoatMat", LitShader, new Color(0.58f, 0.56f, 0.5f));
            var cape = GetOrCreate("PlayerCapeMat", LitShader, new Color(0.4f, 0.38f, 0.35f));
            var hat = GetOrCreate("PlayerHatMat", LitShader, new Color(0.16f, 0.15f, 0.15f));
            var skin = GetOrCreate("PlayerSkinMat", LitShader, new Color(0.56f, 0.48f, 0.41f));
            var shaft = GetOrCreate("HalberdShaftMat", LitShader, new Color(0.30f, 0.27f, 0.23f));
            var blade = GetOrCreate("HalberdBladeMat", LitShader, new Color(0.82f, 0.85f, 0.9f));

            CreatePart(visual, "LegL", PrimitiveType.Capsule, new Vector3(-0.13f, 0.33f, 0f), new Vector3(0.14f, 0.3f, 0.14f), cape, null);
            CreatePart(visual, "LegR", PrimitiveType.Capsule, new Vector3(0.13f, 0.33f, 0f), new Vector3(0.14f, 0.3f, 0.14f), cape, null);
            CreatePart(visual, "CoatLower", PrimitiveType.Cylinder, new Vector3(0f, 0.52f, 0f), new Vector3(0.46f, 0.3f, 0.42f), coat, null);
            CreatePart(visual, "Coat", PrimitiveType.Cylinder, new Vector3(0f, 0.92f, 0f), new Vector3(0.38f, 0.28f, 0.34f), coat, null);
            CreatePart(visual, "Cape", PrimitiveType.Sphere, new Vector3(0f, 1.02f, -0.14f), new Vector3(0.5f, 0.44f, 0.32f), cape, null);
            CreatePart(visual, "Shoulders", PrimitiveType.Sphere, new Vector3(0f, 1.19f, 0f), new Vector3(0.44f, 0.18f, 0.3f), coat, null);
            CreatePart(visual, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.42f, 0.02f), new Vector3(0.24f, 0.26f, 0.24f), skin, null);
            CreatePart(visual, "HatBrim", PrimitiveType.Cylinder, new Vector3(0f, 1.55f, 0f), new Vector3(0.62f, 0.018f, 0.62f), hat, null);
            CreatePart(visual, "HatCrown", PrimitiveType.Cylinder, new Vector3(0f, 1.66f, 0f), new Vector3(0.28f, 0.1f, 0.28f), hat, null);
            CreatePart(visual, "ArmR", PrimitiveType.Capsule, new Vector3(0.3f, 1.02f, 0.1f), new Vector3(0.11f, 0.26f, 0.11f), coat, Quaternion.Euler(38f, 0f, -12f));
            CreatePart(visual, "ArmL", PrimitiveType.Capsule, new Vector3(-0.3f, 1.02f, 0.1f), new Vector3(0.11f, 0.26f, 0.11f), coat, Quaternion.Euler(38f, 0f, 12f));
            CreatePart(visual, "HalberdShaft", PrimitiveType.Cylinder, new Vector3(0.34f, 1.0f, 0.42f), new Vector3(0.04f, 1.05f, 0.04f), shaft, Quaternion.Euler(72f, 0f, 0f));
            CreatePart(visual, "HalberdBlade", PrimitiveType.Cube, new Vector3(0.34f, 1.05f, 1.42f), new Vector3(0.1f, 0.05f, 0.42f), blade, Quaternion.Euler(-12f, 0f, 0f));
            CreatePart(visual, "HalberdGuard", PrimitiveType.Cube, new Vector3(0.34f, 1.05f, 1.18f), new Vector3(0.22f, 0.05f, 0.07f), blade, null);
        }

        // ----------------------------------------------------------------- enemies

        private static void BuildEnemies(Palette pal)
        {
            // Inimigos espalhados por zona: cÃ¢mara (2), cemitÃ©rio (1), pÃ¡tio leste (2),
            // treino (1) e uma cria guardando o portÃ£o. Cada um tem uma rota de ronda.
            BuildEnemy(EnemyKind.Ghoul, new Vector3(-9.4f, 0f, 5.2f), pal, new[]
            {
                new Vector3(-9.4f, 0f, 5.2f),
                new Vector3(-3.6f, 0f, 5.2f),
                new Vector3(-3.6f, 0f, 10.4f),
                new Vector3(-9.4f, 0f, 10.4f)
            });
            BuildEnemy(EnemyKind.Ghoul, new Vector3(-11.0f, 0f, 10.6f), pal, new[]
            {
                new Vector3(-11.0f, 0f, 10.6f),
                new Vector3(-11.0f, 0f, 3.6f),
                new Vector3(-5.4f, 0f, 3.6f),
                new Vector3(-5.4f, 0f, 10.6f)
            });
            BuildEnemy(EnemyKind.Ghoul, new Vector3(-4.2f, 0f, -9.6f), pal, new[]
            {
                new Vector3(-3.4f, 0f, -7.6f),
                new Vector3(-9.8f, 0f, -7.6f),
                new Vector3(-9.8f, 0f, -11.4f),
                new Vector3(-3.4f, 0f, -11.4f)
            });
            BuildEnemy(EnemyKind.Ghoul, new Vector3(8.4f, 0f, -3.2f), pal, new[]
            {
                new Vector3(4.6f, 0f, -2.6f),
                new Vector3(11.4f, 0f, -2.6f),
                new Vector3(11.4f, 0f, -6.2f),
                new Vector3(4.6f, 0f, -6.2f)
            });
            BuildEnemy(EnemyKind.Chimera, new Vector3(-6.2f, 0f, 7.0f), pal, new[]
            {
                new Vector3(-6.2f, 0f, 7.0f),
                new Vector3(-2.8f, 0f, 7.0f),
                new Vector3(-2.8f, 0f, 3.2f),
                new Vector3(-6.2f, 0f, 3.2f)
            });
            BuildEnemy(EnemyKind.Imp, new Vector3(-2.4f, 0f, 2.6f), pal, new[]
            {
                new Vector3(-2.4f, 0f, 2.6f),
                new Vector3(-2.4f, 0f, -1.4f),
                new Vector3(0.6f, 0f, -1.4f),
                new Vector3(0.6f, 0f, 2.6f)
            });
            BuildEnemy(EnemyKind.Imp, new Vector3(11.4f, 0f, -6.6f), pal, new[]
            {
                new Vector3(9.0f, 0f, -6.6f),
                new Vector3(12.0f, 0f, -8.6f),
                new Vector3(9.8f, 0f, -9.4f)
            });
        }

        private static GameObject BuildEnemy(EnemyKind kind, Vector3 pos, Palette pal, Vector3[] route = null)
        {
            var root = new GameObject($"Enemy_{kind}");
            root.transform.position = pos;

            var cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.8f, 0f);
            cc.radius = kind == EnemyKind.Chimera ? 0.5f : 0.36f;
            cc.height = 1.6f;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            var ai = root.AddComponent<EnemyAI>();
            ai.kind = kind;
            ai.visualRoot = visual;
            ai.patrolPoints = route;

            float visualHeight;

            if (kind == EnemyKind.Ghoul)
            {
                ai.maxHp = 60f; ai.hp = 60f; ai.moveSpeed = 2.65f; ai.damage = 12f; ai.aggroRange = 3.4f;
            }
            else if (kind == EnemyKind.Chimera)
            {
                ai.maxHp = 220f; ai.hp = 220f; ai.moveSpeed = 2.2f; ai.damage = 12f; ai.aggroRange = 3.6f;
            }
            else
            {
                ai.maxHp = 85f; ai.hp = 85f; ai.moveSpeed = 2.4f; ai.damage = 10f; ai.aggroRange = 3.8f;
            }

            // Todos os monstros usam o Keron no mesmo tamanho, com visual cartoon.
            visualHeight = 1.8f;
            AttachMonsterVisual(visual, visualHeight);

            CreateGroundShadow(visual, visualHeight * 0.62f, pal);

            var hpRoot = new GameObject("HPBarRoot").transform;
            hpRoot.SetParent(root.transform, false);
            hpRoot.localPosition = new Vector3(0f, visualHeight + 0.32f, 0f);
            hpRoot.localRotation = Quaternion.Euler(26.565f, 0f, 0f);

            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(bg.GetComponent<Collider>());
            bg.transform.SetParent(hpRoot, false);
            bg.transform.localScale = new Vector3(1.05f, 0.13f, 1f);
            bg.GetComponent<Renderer>().sharedMaterial = GetOrCreate("HPBarBgMat", UnlitShader, new Color(0.05f, 0.05f, 0.06f, 1f));

            var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(fill.GetComponent<Collider>());
            fill.transform.SetParent(hpRoot, false);
            fill.transform.localPosition = new Vector3(0f, 0f, -0.012f);
            fill.transform.localScale = new Vector3(1f, 0.085f, 1f);
            fill.GetComponent<Renderer>().sharedMaterial = GetOrCreate("HPBarFillMat", UnlitShader, new Color(0.85f, 0.16f, 0.16f, 1f));

            ai.hpBarRoot = hpRoot.gameObject;
            ai.hpBarFill = fill.transform;
            hpRoot.gameObject.SetActive(false);

            var alertGo = new GameObject("AlertIcon");
            alertGo.transform.SetParent(root.transform, false);
            alertGo.transform.localPosition = new Vector3(0f, visualHeight + 0.5f, 0f);
            var tm = alertGo.AddComponent<TextMesh>();
            tm.text = "!";
            tm.fontSize = 48;
            tm.characterSize = 0.11f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(1f, 0.22f, 0.22f);
            ai.alertIcon = alertGo;
            alertGo.SetActive(false);

            return root;
        }

        // --------------------------------------------------- monster animation

        // O Keron do GLB usa rig Tripo. Monta-se um Avatar humanóide para ele e o
        // Unity retargeta os clipes Mixamo direto na pose de repouso do monstro,
        // com os pés apoiados e as proporções corretas.
        private static void PrepareMonsterAnimation()
        {
            EnsureDir("Assets/Animations");
            ConfigureAnimationSource(MonsterWalkFbx, "KeronAndando", true);
            ConfigureAnimationSource(MonsterAttackFbx, "KeronAtaque", false);

            var walk = BakeKeronClip(MonsterWalkFbx, "KeronAndando", MonsterWalkClipPath, true);
            var attack = BakeKeronClip(MonsterAttackFbx, "KeronAtaque", MonsterAttackClipPath, false);
            if (walk == null)
            {
                Debug.LogWarning("[ArkonSceneBuilder] Clipe de andar do Keron não encontrado.");
                return;
            }

            DeleteAssetIfExists(MonsterAvatarPath);

            BuildMonsterController(walk, attack);
        }

        private static AnimationClip BakeKeronClip(string fbxPath, string clipName, string outPath, bool loop)
        {
            var source = LoadMonsterClip(fbxPath, clipName);
            if (source == null) return null;
            return HumanoidClipBaker.Bake(source, MonsterModelPath, ArkonHumanoidAvatar.RigKind.Keron, outPath, loop, 30);
        }

        private static void DeleteAssetIfExists(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null) AssetDatabase.DeleteAsset(path);
        }

        private static void ConfigureAnimationSource(string path, string clipName, bool loop)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                changed = true;
            }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                changed = true;
            }
            if (!importer.importAnimation)
            {
                importer.importAnimation = true;
                changed = true;
            }

            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            if (clips != null && clips.Length > 0)
            {
                if (clips[0].name != clipName || clips[0].loopTime != loop)
                {
                    clips[0].name = clipName;
                    clips[0].loopTime = loop;
                    clips[0].loopPose = false;
                    importer.clipAnimations = clips;
                    changed = true;
                }
            }

            if (changed) importer.SaveAndReimport();
        }

        private static AnimationClip LoadMonsterClip(string path, string clipName)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var clip = asset as AnimationClip;
                if (clip != null && clip.name == clipName) return clip;
            }
            return null;
        }

        private static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        // ------------------------------------------------------- monster avatar

        // Clipes Mixamo retargetados pelo Avatar do Keron (sem assar frames).
        private static void BuildMonsterController(AnimationClip walk, AnimationClip attack)
        {
            var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(MonsterControllerPath);
            if (controller != null)
            {
                bool upToDate = controller.parameters.Length == 2;
                if (upToDate)
                {
                    foreach (var entry in controller.layers[0].stateMachine.states)
                    {
                        var state = entry.state;
                        if (state.name == "Andando" && state.motion != walk) upToDate = false;
                        if (state.name == "Atacar" && state.motion != attack) upToDate = false;
                    }
                }
                if (upToDate) return;
                AssetDatabase.DeleteAsset(MonsterControllerPath);
            }

            controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(MonsterControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

            var machine = controller.layers[0].stateMachine;
            var idle = machine.AddState("Parado");
            idle.writeDefaultValues = true;

            var walkState = machine.AddState("Andando");
            walkState.motion = walk;

            var attackState = machine.AddState("Atacar");
            if (attack != null) attackState.motion = attack;

            machine.defaultState = idle;

            var idleToWalk = idle.AddTransition(walkState);
            idleToWalk.hasExitTime = false;
            idleToWalk.duration = 0.12f;
            idleToWalk.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Greater, 0.1f, "Speed");

            var walkToIdle = walkState.AddTransition(idle);
            walkToIdle.hasExitTime = false;
            walkToIdle.duration = 0.12f;
            walkToIdle.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Less, 0.1f, "Speed");

            if (attack != null)
            {
                var idleToAttack = idle.AddTransition(attackState);
                idleToAttack.hasExitTime = false;
                idleToAttack.duration = 0.08f;
                idleToAttack.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Attack");

                var walkToAttack = walkState.AddTransition(attackState);
                walkToAttack.hasExitTime = false;
                walkToAttack.duration = 0.08f;
                walkToAttack.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Attack");

                var attackToIdle = attackState.AddTransition(idle);
                attackToIdle.hasExitTime = true;
                attackToIdle.exitTime = 0.92f;
                attackToIdle.duration = 0.1f;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }

        // ----------------------------------------------------------------- monsters

        // Troca o visual procedural pelo GLB do Keron, com material toon (contorno
        // escuro e sombreamento em degraus) e os pÃ©s assentados em y = 0.
        private static void AttachMonsterVisual(Transform visual, float targetHeight)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterModelPath);
            var sourceSkin = prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (prefab == null || sourceSkin == null || sourceSkin.sharedMesh == null)
            {
                // Primeira importaÃ§Ã£o do glTF pode ainda nÃ£o ter as malhas quando a cena
                // Ã© reconstruÃ­da; forÃ§a a importaÃ§Ã£o sÃ­ncrona antes de instanciar.
                AssetDatabase.ImportAsset(MonsterModelPath,
                    ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterModelPath);
            }
            if (prefab == null) return;

            var model = Object.Instantiate(prefab, visual);
            model.name = "MonstroKeronModel";
            // O GLB olha para -X local; o Visual aponta +Z para o alvo.
            var yaw = Quaternion.Euler(0f, 90f, 0f);
            model.transform.localRotation = yaw;
            model.transform.localPosition = Vector3.zero;
            model.transform.localScale = Vector3.one;

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MonsterMaterialPath);
            if (material == null) material = BuildMonsterMaterial(renderers);
            else
            {
                ConfigureMonsterMaterial(material);
                EditorUtility.SetDirty(material);
            }
            foreach (var r in renderers)
            {
                if (material != null) r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            Bounds worldBounds = new Bounds();
            bool hasBounds = false;
            foreach (var r in renderers)
            {
                if (!hasBounds) { worldBounds = r.bounds; hasBounds = true; }
                else worldBounds.Encapsulate(r.bounds);
            }
            // As malhas do glTFast nÃ£o expÃµem bounds no editor; usa os bounds do renderer.
            if (!hasBounds || worldBounds.size.y < 0.001f) return;

            float s = targetHeight / worldBounds.size.y;
            model.transform.localScale = Vector3.one * s;
            Vector3 localCenter = visual.InverseTransformPoint(worldBounds.center);
            Vector3 localMin = visual.InverseTransformPoint(worldBounds.min);
            model.transform.localPosition = new Vector3(-localCenter.x * s, -localMin.y * s, -localCenter.z * s);

            foreach (var r in renderers)
            {
                var skin = r as SkinnedMeshRenderer;
                if (skin != null) skin.updateWhenOffscreen = true;
            }

            // Andar/atacar do Keron: clipes Mixamo assados no rig Tripo (retarget no
            // editor). Em runtime o Animator fica sem avatar, só tocando as curvas.
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
            if (controller != null)
            {
                var animator = model.AddComponent<Animator>();
                animator.avatar = null;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        }

        private static Material BuildMonsterMaterial(Renderer[] renderers)
        {
            var shader = Shader.Find("Arkon/ToonOutline");
            if (shader == null) return null;

            Texture texture = null;
            foreach (var r in renderers)
            {
                if (r.sharedMaterial != null && r.sharedMaterial.mainTexture != null)
                    texture = r.sharedMaterial.mainTexture;
            }

            var mat = new Material(shader) { name = "MonstroKeronToon" };
            mat.SetTexture("_BaseMap", texture);
            mat.SetTexture("_MainTex", texture);
            ConfigureMonsterMaterial(mat);
            EnsureDir(MatDir);
            AssetDatabase.CreateAsset(mat, MonsterMaterialPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        // Contorno fino e sombra clara: a textura do Keron jï¿½ ï¿½ escura, entï¿½o o
        // contorno grosso virava uma silhueta preta estourada na tela.
        private static void ConfigureMonsterMaterial(Material mat)
        {
            var shader = Shader.Find("Arkon/ToonOutline");
            if (shader != null && mat.shader != shader) mat.shader = shader;
            mat.SetColor("_BaseColor", new Color(1.5f, 1.5f, 1.55f, 1f));
            mat.SetColor("_Color", new Color(2.6f, 2.45f, 2.55f, 1f));
            mat.SetColor("_OutlineColor", new Color(0.06f, 0.05f, 0.07f, 1f));
            mat.SetFloat("_OutlineWidth", 0.010f);
            mat.SetColor("_ShadowTint", new Color(0.88f, 0.86f, 1.00f, 1f));
            mat.SetColor("_RimColor", new Color(0.30f, 0.26f, 0.40f, 1f));
            mat.SetFloat("_RimPower", 2.8f);
            // A textura do Keron é muito escura (média ~0.14): sem um mínimo de
            // emissão ele vira silhueta preta na luz da cena.
            mat.SetColor("_Emission", new Color(0.035f, 0.030f, 0.050f, 1f));
            mat.SetFloat("_Saturation", 1.5f);
        }

        // ------------------------------------------------------------------ camera

        private static void BuildCamera(Transform target)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6.0f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;
            cam.backgroundColor = new Color(0.018f, 0.022f, 0.032f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.allowHDR = true;

            // true 2:1 dimetric framing, fixed like the reference
            camGo.transform.rotation = Quaternion.Euler(26.565f, 45f, 0f);
            var iso = camGo.AddComponent<IsometricCamera>();
            iso.target = target;
            iso.offset = new Vector3(-11f, 7.78f, -11f);
            iso.smoothSpeed = 6f;
            iso.focusOffset = new Vector3(-0.85f, 0f, 0.85f);
            iso.minOrthoSize = 4.2f;
            iso.maxOrthoSize = 10.5f;
            iso.clampToBounds = false;
            iso.minBounds = new Vector2(-8f, -8f);
            iso.maxBounds = new Vector2(8f, 8f);
            camGo.transform.position = target.position + iso.focusOffset + iso.offset;

            var data = camGo.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
        }

        private static void BuildPostProcessing()
        {
            const string path = "Assets/Settings/ArkonPost.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null)
                AssetDatabase.DeleteAsset(path);

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.34f);
            bloom.threshold.Override(1.42f);
            bloom.scatter.Override(0.62f);
            bloom.tint.Override(new Color(1f, 0.84f, 0.66f));

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.5f);
            vignette.smoothness.Override(0.6f);
            vignette.color.Override(new Color(0.02f, 0.025f, 0.05f));

            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.42f);
            ca.contrast.Override(18f);
            ca.saturation.Override(10f);
            ca.colorFilter.Override(new Color(1f, 0.98f, 0.94f));

            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Color(0.42f, 0.52f, 0.9f, 0.5f));
            smh.highlights.Override(new Color(1f, 0.9f, 0.72f, 0.22f));

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            foreach (var component in profile.components)
            {
                component.hideFlags = HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volGo = new GameObject("PostFX");
            var volume = volGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        // --------------------------------------------------------------------- HUD

        private static ArkonHUD BuildHUD()
        {
            var hudGo = new GameObject("ArkonHUD");
            return hudGo.AddComponent<ArkonHUD>();
        }

        // ----------------------------------------------------------------- helpers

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

            try
            {
                urpAsset.supportsHDR = true;
                urpAsset.shadowDistance = 34f;
            }
            catch { /* property set can be unavailable on some URP versions */ }

            // additional-light shadows and soft shadows are serialized-only in some URP versions
            var urpSo = new SerializedObject(urpAsset);
            SetBool(urpSo, "m_AdditionalLightShadowsSupported", true);
            SetBool(urpSo, "m_SoftShadowsSupported", true);
            SetBool(urpSo, "m_MainLightShadowsSupported", true);
            urpSo.ApplyModifiedPropertiesWithoutUndo();

            GraphicsSettings.defaultRenderPipeline = urpAsset;
            QualitySettings.renderPipeline = urpAsset;
            AssetDatabase.SaveAssets();
        }

        private static void BakeTextures()
        {
            WritePng(BakeFlagstones(1024, new Color(0.22f, 0.245f, 0.30f), new Color(0.30f, 0.325f, 0.38f), 128, 11), TexDir + "/Gen/slate_floor.png");
            WritePng(BakeFlagstones(1024, new Color(0.52f, 0.455f, 0.36f), new Color(0.62f, 0.55f, 0.44f), 128, 27), TexDir + "/Gen/sand_floor.png");
            WritePng(BakeBricks(1024, 512, new Color(0.66f, 0.58f, 0.45f), 5), TexDir + "/Gen/brick_warm.png");
            WritePng(BakeBricks(1024, 512, new Color(0.55f, 0.51f, 0.45f), 9), TexDir + "/Gen/brick_cool.png");
            WritePng(BakeSlabTop(512), TexDir + "/Gen/wall_top.png");
            WritePng(BakeCurb(1024, 256), TexDir + "/Gen/curb.png");
            WritePng(BakeRadial(256, 1.0f), TexDir + "/Gen/halo.png");
            WritePng(BakeRadial(256, 1.6f), TexDir + "/Gen/shadow.png");
            WritePng(BakeSigil(512), TexDir + "/Gen/sigil.png");
            WritePng(BakeGrate(256), TexDir + "/Gen/grate.png");
            WritePng(BakeAcid(512), TexDir + "/Gen/acid.png");
            WritePng(BakeMagicCircle(512), TexDir + "/Gen/despertar.png");
            WritePng(BakeSlash(256), TexDir + "/Gen/slash.png");
        }

        // periodic value noise so every baked texture tiles seamlessly
        private static float Hash(int x, int y, int seed)
        {
            int h = x * 374761393 + y * 668265263 + seed * 144665;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0x7fffffff) / (float)0x7fffffff;
        }

        private static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            x0 = ((x0 % period) + period) % period;
            y0 = ((y0 % period) + period) % period;
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed);
            float c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Fbm(float u, float v, int basePeriod, int seed, int octaves = 4)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            int p = basePeriod;
            for (int i = 0; i < octaves; i++)
            {
                sum += ValueNoise(u * p, v * p, p, seed + i * 31) * amp;
                norm += amp;
                amp *= 0.5f;
                p *= 2;
            }
            return sum / norm;
        }

        private static Texture2D BakeFlagstones(int size, Color baseCol, Color hiCol, int stonePx, int seed)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            int stones = size / stonePx;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int sx = x / stonePx, sy = y / stonePx;
                    int lx = x % stonePx, ly = y % stonePx;

                    float u = x / (float)size, v = y / (float)size;
                    float grime = Fbm(u, v, 8, seed + 3);
                    float fine = ValueNoise(x * 0.12f, y * 0.12f, 64, seed + 17);

                    float stoneTint = Hash(sx, sy, seed) * 0.5f + Hash(sx, sy, seed + 5) * 0.5f;
                    Color c = Color.Lerp(baseCol, hiCol, stoneTint * 0.75f + grime * 0.35f);

                    // mortar / grout
                    int grout = 3;
                    bool isGrout = lx < grout || ly < grout;
                    if (isGrout)
                    {
                        c = Color.Lerp(c, new Color(0.055f, 0.06f, 0.08f), 0.82f);
                    }
                    else
                    {
                        // bevel: light along top-left edge, dark along bottom-right
                        if (lx < grout + 3 || ly < grout + 3)
                            c = Color.Lerp(c, hiCol * 1.22f, 0.5f);
                        if (lx > stonePx - 4 || ly > stonePx - 4)
                            c = Color.Lerp(c, c * 0.55f, 0.55f);

                        // speckle and wear
                        c *= 0.92f + fine * 0.2f;

                        // cracks
                        float crack = Mathf.Abs(Mathf.Sin((lx * 0.09f + ly * 0.17f + Hash(sx, sy, seed + 9) * 6f) * 3.14159f));
                        if (crack < 0.045f && grime > 0.35f)
                            c = Color.Lerp(c, new Color(0.05f, 0.055f, 0.07f), 0.55f);
                    }

                    c.a = 1f;
                    px[y * size + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        private static Texture2D BakeBricks(int w, int h, Color baseCol, int seed)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            int rowH = 42;
            int brickW = 128;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int row = y / rowH;
                    int offset = (row % 2) * (brickW / 2);
                    int bx = ((x + offset) / brickW) % (w / brickW);
                    int lx = (x + offset) % brickW;
                    int ly = y % rowH;

                    float grime = Fbm(x / (float)w, y / (float)h, 6, seed);
                    float tint = Hash(bx, row, seed) * 0.6f + Hash(bx, row, seed + 11) * 0.4f;
                    Color c = Color.Lerp(baseCol * 0.82f, baseCol * 1.18f, tint);
                    c *= 0.88f + grime * 0.28f;

                    bool mortar = lx < 4 || ly < 4;
                    if (mortar) c = new Color(0.20f, 0.18f, 0.16f);

                    if (lx < 8 && ly > 5) c = Color.Lerp(c, Color.white * 0.9f, 0.11f);
                    if (ly < 9 && lx > 5) c = Color.Lerp(c, Color.white * 0.9f, 0.08f);
                    if (ly > rowH - 7) c *= 0.86f;

                    float chip = ValueNoise(x * 0.3f, y * 0.3f, 32, seed + 21);
                    if (chip > 0.93f) c *= 0.75f;

                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        private static Texture2D BakeSlabTop(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            var baseCol = new Color(0.31f, 0.33f, 0.38f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = Fbm(x / (float)size, y / (float)size, 10, 5);
                    float speck = ValueNoise(x * 0.5f, y * 0.5f, 32, 13);
                    Color c = baseCol * (0.88f + n * 0.3f + speck * 0.08f);
                    if (speck > 0.95f) c *= 0.7f;
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        private static Texture2D BakeCurb(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            var baseCol = new Color(0.34f, 0.36f, 0.42f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float n = Fbm(x / (float)w, y / (float)h, 16, 23);
                    Color c = baseCol * (0.85f + n * 0.3f);

                    // engraved band top and bottom
                    if (y < 10 || y > h - 11) c *= 0.78f;
                    if (y > 12 && y < 16) c *= 1.12f;

                    // relief circles
                    float cell = 128f;
                    float cx = (x % cell) - cell * 0.5f;
                    float cy = y - h * 0.5f;
                    float r = Mathf.Sqrt(cx * cx + cy * cy);
                    float ring = Mathf.Abs(r - 34f);
                    if (ring < 6f) c = Color.Lerp(c, baseCol * 0.42f, 0.9f);
                    if (r < 27f) c *= 0.94f;
                    if (r < 24f && Mathf.Abs(cx) < 4f) c *= 0.8f;
                    if (Mathf.Abs(cx) < 3f && y > 18 && y < h - 18) c *= 0.82f;

                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        private static Texture2D BakeRadial(int size, float power)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                    float a = Mathf.Clamp01(1f - d);
                    a = Mathf.Pow(a, power * 2.2f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        private static Texture2D BakeSigil(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half, dy = y - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    Color c = new Color(0, 0, 0, 0);

                    bool ringA = Mathf.Abs(r - half * 0.92f) < 3f;
                    bool ringB = Mathf.Abs(r - half * 0.72f) < 2.5f;
                    bool spokes = r < half * 0.72f && Mathf.Abs(Mathf.Sin(ang * 3f)) < 0.05f;
                    bool star = r < half * 0.62f && Mathf.Abs(Mathf.Sin(ang * 5f + 0.4f)) < 0.035f;

                    if (ringA || ringB || spokes || star)
                        c = new Color(0.05f, 0.055f, 0.07f, 0.72f);

                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BakeGrate(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool frame = x < 14 || x > size - 15 || y < 14 || y > size - 15;
                    bool bar = (x % 34) < 12;
                    Color c;
                    if (frame) c = new Color(0.30f, 0.32f, 0.37f, 1f);
                    else if (bar) c = new Color(0.24f, 0.26f, 0.30f, 1f);
                    else c = new Color(0.03f, 0.035f, 0.045f, 1f);
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BakeAcid(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float wobble = (Fbm(x / (float)size, y / (float)size, 4, 41) - 0.5f) * 0.55f;
                    float edge = d + wobble * 0.6f;

                    Color c = new Color(0, 0, 0, 0);
                    if (edge < 0.9f)
                    {
                        Color core = Color.Lerp(new Color(0.34f, 0.55f, 0.16f, 0.9f), new Color(0.62f, 0.82f, 0.36f, 0.9f), Fbm(x / 26f, y / 26f, 4, 7));
                        if (edge > 0.62f) core = new Color(0.09f, 0.12f, 0.05f, 0.92f);
                        float bubbles = ValueNoise(x * 0.25f, y * 0.25f, 16, 3);
                        if (bubbles > 0.9f) core = Color.Lerp(core, new Color(0.8f, 0.95f, 0.55f), 0.3f);
                        c = core;
                    }
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BakeMagicCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float half = size * 0.5f;
            var cyan = new Color(0.30f, 0.92f, 1f, 0.95f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half, dy = y - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    bool outer = Mathf.Abs(r - half * 0.94f) < 3.5f;
                    bool inner = Mathf.Abs(r - half * 0.78f) < 2.5f;
                    bool innerRing = Mathf.Abs(r - half * 0.34f) < 3f;
                    bool ticks = r > half * 0.8f && r < half * 0.92f && Mathf.Abs(Mathf.Sin(ang * 8f)) < 0.06f;
                    bool xMark = r < half * 0.28f && Mathf.Abs(Mathf.Abs(dx) - Mathf.Abs(dy)) < 5f;

                    Color c = new Color(0, 0, 0, 0);
                    if (outer || inner || innerRing || ticks || xMark) c = cyan;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BakeSlash(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float arc = Mathf.Abs(v - (0.5f - Mathf.Pow((u - 0.5f) * 2f, 2f) * 0.28f));
                    float a = Mathf.Clamp01(1f - arc * 14f) * Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 1.6f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static void WritePng(Texture2D tex, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        // ------------------------------------------------------- material / mesh helpers

        private static Material LoadMat(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");
        }

        private static Material GetOrCreate(string name, Shader shader, Color col)
        {
            var path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material TexturedMat(string name, string texPath, Color tint, float smoothness = 0.05f)
        {
            var mat = GetOrCreate(name, LitShader, tint);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EmissiveMat(string name, Color col, Color emission, float intensity = 1f)
        {
            var mat = GetOrCreate(name, LitShader, col);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission * intensity);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateTransparentMat(string name, string texPath, Color col, bool additive)
        {
            var mat = GetOrCreate(name, UnlitShader, col);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SetTiling(Renderer r, float tx, float ty)
        {
            if (r == null) return;
            // PropertyBlock nÃ£o Ã© serializado na cena: em play a textura voltava para
            // tiling 1,1 e o piso mudava. Instancia o material e grava o tiling nele.
            var mat = r.material;
            if (mat == null) return;
            mat.mainTextureScale = new Vector2(tx, ty);
            if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", new Vector2(tx, ty));
            if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", new Vector2(tx, ty));
            EditorUtility.SetDirty(mat);
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreatePart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, Quaternion? rot)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateQuadDecal(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void CreateGlow(Transform parent, Vector3 localPos, float size, Material halo)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Glow";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<Renderer>().sharedMaterial = halo;
            go.AddComponent<Billboard>();
        }

        private static void CreateGroundPool(Transform parent, string name, Vector3 localPos, float size, Color col, Palette pal)
        {
            var mat = CreateTransparentMat(name, TexDir + "/Gen/halo.png", col, true);
            var go = CreateQuadDecal(parent, "GroundGlow_" + name, localPos, new Vector3(size, size, 1f), mat);
            go.transform.localPosition = localPos;
        }

        private static void CreateGroundShadow(Transform parent, float size, Palette pal)
        {
            var go = CreateQuadDecal(parent, "ContactShadow", new Vector3(0f, 0.014f, 0f), new Vector3(size, size * 0.9f, 1f), pal.Shadow);
            go.transform.localPosition = new Vector3(0f, 0.014f, 0f);
        }

        private static Light CreatePointLight(Transform parent, Vector3 localPos, Color col, float range, float intensity, bool shadows)
        {
            var go = new GameObject("PointLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.intensity = intensity;
            // point-light shadow maps produce fan artifacts on the large flat floor; blob decals do the job
            l.shadows = LightShadows.None;
            return l;
        }

        private static Color C(float r, float g, float b) => new Color(r, g, b);

        private static void SetBool(SerializedObject so, string propertyName, bool value)
        {
            var prop = so.FindProperty(propertyName);
            if (prop != null) prop.boolValue = value;
        }

        private static void EnsureDir(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        }
    }
}


