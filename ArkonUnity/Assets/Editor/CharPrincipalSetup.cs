using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arkon.Editor
{
    public static class CharPrincipalSetup
    {
        private const string GlbPath = "Assets/Models/PersonagemAbobora.fbx";
        private const string AvatarPath = "Assets/Models/CharPrincipalAvatar.asset";
        private const string ControllerPath = "Assets/Animations/PlayerArkon.controller";
        private const string MaterialPath = "Assets/Materials/PlayerAboboraToon.mat";
        private const string TexturePath = "Assets/Textures/PersonagemAbobora_BaseColor.jpg";

        private const string IdleFbx = "Assets/Animations/PARADOSEMARMA.fbx";
        private const string WalkFbx = "Assets/Animations/AndandoSemArma.fbx";
        private const string IdleClipPath = "Assets/Animations/PlayerIdle.anim";
        private const string WalkClipPath = "Assets/Animations/PlayerWalk.anim";
        private const int BakeFrameRate = 30;

        [MenuItem("Arkon/Setup CharPrincipal")]
        public static void Setup()
        {
            var player = GameObject.Find("Player");
            if (player == null)
            {
                Debug.LogError("[CharPrincipalSetup] Player not found.");
                return;
            }

            var visual = player.transform.Find("Visual");
            if (visual == null)
            {
                var vGo = new GameObject("Visual");
                vGo.transform.SetParent(player.transform, false);
                visual = vGo.transform;
            }

            // Remove apenas modelos de personagem antigos (preserva ContactShadow)
            for (int i = visual.childCount - 1; i >= 0; i--)
            {
                var ch = visual.GetChild(i);
                if (ch.name != "ContactShadow")
                    Object.DestroyImmediate(ch.gameObject);
            }

            var glb = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
            if (glb == null)
            {
                Debug.LogError("[CharPrincipalSetup] PersonagemAbobora.fbx not found.");
                return;
            }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(glb, visual);
            model.name = "CharPrincipalModel";
            model.transform.localPosition = Vector3.zero;
            // O personagem abóbora olha para -X; +90° em Y alinha a frente para +Z dentro de Visual
            model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            model.transform.localScale = Vector3.one;

            // Remove Animator interno se existir; o Animator será recriado no modelo.
            var innerAnim = model.GetComponent<Animator>();
            if (innerAnim != null) Object.DestroyImmediate(innerAnim);

            // Escala para ~2.0m de altura com pés no chão (y = 0)
            var smr = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            float scale = 1.82f;
            if (smr != null)
            {
                smr.updateWhenOffscreen = true;
                Bounds b = smr.bounds;
                if (b.size.y > 0.01f)
                    scale = 2.0f / b.size.y;
            }
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = Vector3.zero;

            // Pés no chão: desloca o modelo pela base real do renderer.
            if (smr != null)
            {
                Bounds sb = smr.bounds;
                float bottom = visual.InverseTransformPoint(sb.min).y;
                if (Mathf.Abs(bottom) > 0.001f)
                    model.transform.localPosition = new Vector3(0f, -bottom, 0f);
            }

            // Visual cartoon: material toon com a textura embutida do FBX.
            var toon = EnsurePlayerMaterial();
            if (toon != null)
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = toon;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }
            }

            // Retarget humanóide assado: o Unity converte os clipes Mixamo nas
            // proporções/pose de repouso da abóbora (via Avatar) e o resultado é
            // gravado em PlayerIdle/PlayerWalk. Em runtime o Animator fica sem
            // avatar, só tocando essas curvas — sem deformar o esqueleto.
            var idleClip = BakeClip(IdleFbx, IdleClipPath);
            var walkClip = BakeClip(WalkFbx, WalkClipPath);
            var controller = BuildPlayerController(idleClip, walkClip);

            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.avatar = null;
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Avatar em asset não é mais usado pelo player.
            DeleteAssetIfExists(AvatarPath);

            var ap = player.GetComponent<Arkon.ArkonPlayer>();
            if (ap != null) ap.visualRoot = visual;

            var drv = player.GetComponent<Arkon.PlayerAnimationDriver>();
            if (drv != null) drv.visualRoot = visual;

            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(player.scene);
            // Cena sem caminho abriria o diálogo "Salvar Cena"; o BuildAll salva no fim.
            if (!string.IsNullOrEmpty(player.scene.path))
                EditorSceneManager.SaveScene(player.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[CharPrincipalSetup] CharPrincipal configured! idle=" + (idleClip != null)
                + " walk=" + (walkClip != null) + " controller=" + (controller != null));
        }

        private static void DeleteAssetIfExists(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null) AssetDatabase.DeleteAsset(path);
        }

        private static AnimationClip LoadClip(string fbxPath)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                var clip = asset as AnimationClip;
                if (clip != null && !clip.name.StartsWith("__preview")) return clip;
            }
            return null;
        }

        private static AnimationClip BakeClip(string fbxPath, string outPath)
        {
            var source = LoadClip(fbxPath);
            if (source == null)
            {
                Debug.LogWarning("[CharPrincipalSetup] Clipe não encontrado em " + fbxPath);
                return null;
            }
            return HumanoidClipBaker.Bake(source, GlbPath, Arkon.ArkonHumanoidAvatar.RigKind.Abobora,
                outPath, true, BakeFrameRate);
        }

        private static RuntimeAnimatorController BuildPlayerController(AnimationClip idle, AnimationClip walk)
        {
            var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath);
            bool upToDate = controller != null
                && controller.layers.Length == 1
                && controller.layers[0].stateMachine.states.Length == 2;
            if (upToDate)
            {
                foreach (var entry in controller.layers[0].stateMachine.states)
                {
                    if (entry.state.name == "Parado" && entry.state.motion != idle) upToDate = false;
                    if (entry.state.name == "Andando" && entry.state.motion != walk) upToDate = false;
                }
            }
            if (upToDate) return controller;

            if (controller != null) AssetDatabase.DeleteAsset(ControllerPath);
            controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Parado");
            idleState.motion = idle;
            var walkState = machine.AddState("Andando");
            walkState.motion = walk;
            machine.defaultState = idleState;

            var toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0.15f;
            toWalk.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Greater, 0.1f, "Speed");

            var toIdle = walkState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.15f;
            toIdle.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Less, 0.1f, "Speed");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        // Material toon do personagem: mantém a textura pintada do FBX e aplica
        // sombreamento em degraus com contorno fino.
        private static Material EnsurePlayerMaterial()
        {
            var shader = Shader.Find("Arkon/ToonOutline");
            if (shader == null) return null;

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                    AssetDatabase.CreateFolder("Assets", "Materials");
                mat = new Material(shader) { name = "PlayerAboboraToon" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }

            mat.shader = shader;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTexture("_MainTex", tex);
            }
            mat.SetColor("_BaseColor", new Color(2.35f, 2.12f, 1.80f, 1f));
            mat.SetColor("_Color", new Color(1.32f, 1.25f, 1.16f, 1f));
            mat.SetColor("_OutlineColor", new Color(0.05f, 0.04f, 0.05f, 1f));
            mat.SetFloat("_OutlineWidth", 0.0075f);
            mat.SetColor("_ShadowTint", new Color(0.94f, 0.86f, 0.96f, 1f));
            mat.SetColor("_RimColor", new Color(0.75f, 0.42f, 0.16f, 1f));
            mat.SetFloat("_RimPower", 2.0f);
            mat.SetFloat("_Saturation", 1.85f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
