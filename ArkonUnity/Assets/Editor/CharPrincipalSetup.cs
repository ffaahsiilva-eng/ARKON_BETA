using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arkon.Editor
{
    public static class CharPrincipalSetup
    {
        private const string GlbPath = "Assets/Models/CharPrincipalAbobora.fbx";
        private const string ControllerPath = "Assets/Animations/PlayerArkon.controller";
        private const string MaterialPath = "Assets/Materials/PlayerAboboraToon.mat";
        private const string TexturePath = "Assets/Textures/tripo_rgb_492fe5e2-a3b3-451b-8a92-edd5cb4df4c3.jpg";

        // Clipes Mixamo retargetados para os ossos do personagem.
        private const string WalkFbx = "Assets/Animations/PlayerWalkSource.fbx";
        private const string IdleFbx = "Assets/Animations/PlayerIdleSource.fbx";
        private const string SwordFbx = "Assets/Animations/PlayerSwordAttackSource.fbx";
        private const string UppercutFbx = "Assets/Animations/PlayerUppercutSource.fbx";
        private const string IdleClipPath = "Assets/Animations/PlayerIdle.anim";
        private const string WalkClipPath = "Assets/Animations/PlayerWalk.anim";
        private const string AttackClipPath = "Assets/Animations/PlayerUppercut.anim";
        private const string SwordClipPath = "Assets/Animations/PlayerSwordAttack.anim";
        private const int BakeFrameRate = 30;
        // Idle é lento e longo: 12 fps mantém a suavidade com uma fração dos keys.
        private const int IdleBakeFrameRate = 12;
        // O corte desenha o arco na hora; tocar o clipe mais rápido encaixa o
        // golpe no efeito em vez de arrastar por 2,5 s.
        private const float AttackPlaybackSpeed = 1.35f;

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

            EnsurePlayerImport();

            var glb = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
            if (glb == null)
            {
                Debug.LogError("[CharPrincipalSetup] Modelo não encontrado em " + GlbPath);
                return;
            }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(glb, visual);
            model.name = "CharPrincipalModel";
            model.transform.localPosition = Vector3.zero;
            // Tripo/Mixamo exporta o rig já alinhado com +Z na frente.
            model.transform.localRotation = Quaternion.identity;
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
            // proporções/pose de repouso do personagem (via Avatar) e o resultado
            // é gravado em PlayerIdle/PlayerWalk/PlayerUppercut. Em runtime o
            // Animator fica sem avatar, só tocando essas curvas — sem deformar o
            // esqueleto.
            EnsureHumanoidImport(WalkFbx);
            var walkClip = BakeClip(WalkFbx, WalkClipPath, true, BakeFrameRate);
            EnsureHumanoidImport(IdleFbx);
            var idleClip = BakeClip(IdleFbx, IdleClipPath, true, IdleBakeFrameRate);
            if (idleClip == null) idleClip = BuildIdleClip(model, IdleClipPath);
            EnsureHumanoidImport(UppercutFbx);
            var attackClip = BakeClip(UppercutFbx, AttackClipPath, false, BakeFrameRate);
            EnsureHumanoidImport(SwordFbx);
            var swordClip = BakeClip(SwordFbx, SwordClipPath, false, BakeFrameRate);
            var controller = BuildPlayerController(idleClip, walkClip, attackClip, swordClip);

            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.avatar = null;
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.updateMode = AnimatorUpdateMode.Normal;

            var ap = player.GetComponent<Arkon.ArkonPlayer>();
            if (ap != null) ap.visualRoot = visual;

            var drv = player.GetComponent<Arkon.PlayerAnimationDriver>();
            if (drv == null) drv = player.AddComponent<Arkon.PlayerAnimationDriver>();
            drv.visualRoot = visual;

            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(player.scene);
            // Cena sem caminho abriria o diálogo "Salvar Cena"; o BuildAll salva no fim.
            if (!string.IsNullOrEmpty(player.scene.path))
                EditorSceneManager.SaveScene(player.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[CharPrincipalSetup] CharPrincipal configured! idle=" + (idleClip != null)
                + " walk=" + (walkClip != null) + " attack=" + (attackClip != null)
                + " sword=" + (swordClip != null) + " controller=" + (controller != null));
        }

        // Modelo do jogador: humanóide com avatar próprio para o retarget do Mixamo,
        // materiais/textura importados para o toon.
        private static void EnsurePlayerImport()
        {
            var importer = AssetImporter.GetAtPath(GlbPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[CharPrincipalSetup] Importer não encontrado para " + GlbPath);
                return;
            }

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
            if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                changed = true;
            }

            if (changed) importer.SaveAndReimport();

            // Textura embutida no FBX: extrai uma vez para o material toon.
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath) == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Textures"))
                    AssetDatabase.CreateFolder("Assets", "Textures");
                importer.ExtractTextures("Assets/Textures");
                AssetDatabase.Refresh();
            }
        }

        // O FBX de animação do Mixamo precisa estar como Humanoid para o Unity
        // retargetar o clipe nas proporções do personagem durante a gravação.
        private static void EnsureHumanoidImport(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[CharPrincipalSetup] Importer não encontrado para " + fbxPath);
                return;
            }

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
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                changed = true;
            }

            if (changed) importer.SaveAndReimport();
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

        private static AnimationClip BakeClip(string fbxPath, string outPath, bool loop, int frameRate)
        {
            var source = LoadClip(fbxPath);
            if (source == null)
            {
                Debug.LogWarning("[CharPrincipalSetup] Clipe não encontrado em " + fbxPath);
                return null;
            }
            return HumanoidClipBaker.Bake(source, GlbPath, Arkon.ArkonHumanoidAvatar.RigKind.Abobora,
                outPath, loop, frameRate, true);
        }

        // Pose de repouso do modelo em um clipe de 1s: o estado parado mantém a
        // pose original e a transição de andar para parado continua suave.
        private static AnimationClip BuildIdleClip(GameObject model, string outPath)
        {
            var old = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
            if (old != null) AssetDatabase.DeleteAsset(outPath);

            var clip = new AnimationClip { name = Path.GetFileNameWithoutExtension(outPath), frameRate = BakeFrameRate };
            AssetDatabase.CreateAsset(clip, outPath);

            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t == model.transform) continue;

                string path = AnimationUtility.CalculateTransformPath(t, model.transform);
                Vector3 p = t.localPosition;
                Quaternion q = t.localRotation;

                SetConstantCurve(clip, path, "localPosition.x", p.x);
                SetConstantCurve(clip, path, "localPosition.y", p.y);
                SetConstantCurve(clip, path, "localPosition.z", p.z);
                SetConstantCurve(clip, path, "localRotation.x", q.x);
                SetConstantCurve(clip, path, "localRotation.y", q.y);
                SetConstantCurve(clip, path, "localRotation.z", q.z);
                SetConstantCurve(clip, path, "localRotation.w", q.w);
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.startTime = 0f;
            settings.stopTime = 1f;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();
            return clip;
        }

        private static void SetConstantCurve(AnimationClip clip, string path, string property, float value)
        {
            var curve = new AnimationCurve(new Keyframe(0f, value), new Keyframe(1f, value));
            AnimationUtility.SetEditorCurve(clip,
                EditorCurveBinding.FloatCurve(path, typeof(Transform), property), curve);
        }

        private static RuntimeAnimatorController BuildPlayerController(AnimationClip idle, AnimationClip walk, AnimationClip attack, AnimationClip sword)
        {
            var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath);
            if (controller != null) AssetDatabase.DeleteAsset(ControllerPath);

            controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("AttackSword", AnimatorControllerParameterType.Trigger);

            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Parado");
            idleState.motion = idle;
            idleState.writeDefaultValues = true;
            var walkState = machine.AddState("Andando");
            walkState.motion = walk;
            walkState.writeDefaultValues = true;
            machine.defaultState = idleState;

            var toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0.15f;
            toWalk.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Greater, 0.1f, "Speed");

            var toIdle = walkState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.15f;
            toIdle.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Less, 0.1f, "Speed");

            // Cada golpe toca uma vez, do parado ou andando, e volta ao estado de
            // locomoção quando o clipe termina.
            if (attack != null)
                AddAttackState(machine, idleState, walkState, attack, "Ataque", "Attack");
            if (sword != null)
                AddAttackState(machine, idleState, walkState, sword, "AtaqueEspada", "AttackSword");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void AddAttackState(UnityEditor.Animations.AnimatorStateMachine machine,
            UnityEditor.Animations.AnimatorState idleState, UnityEditor.Animations.AnimatorState walkState,
            AnimationClip clip, string stateName, string trigger)
        {
            var attackState = machine.AddState(stateName);
            attackState.motion = clip;
            attackState.writeDefaultValues = true;
            attackState.tag = "Attack";
            attackState.speed = AttackPlaybackSpeed;

            var idleToAttack = idleState.AddTransition(attackState);
            idleToAttack.hasExitTime = false;
            idleToAttack.duration = 0.08f;
            idleToAttack.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, trigger);

            var walkToAttack = walkState.AddTransition(attackState);
            walkToAttack.hasExitTime = false;
            walkToAttack.duration = 0.08f;
            walkToAttack.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, trigger);

            var attackToIdle = attackState.AddTransition(idleState);
            attackToIdle.hasExitTime = true;
            attackToIdle.exitTime = 1f;
            attackToIdle.duration = 0.12f;
            attackToIdle.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Less, 0.1f, "Speed");

            var attackToWalk = attackState.AddTransition(walkState);
            attackToWalk.hasExitTime = true;
            attackToWalk.exitTime = 1f;
            attackToWalk.duration = 0.12f;
            attackToWalk.AddCondition(UnityEditor.Animations.AnimatorConditionMode.Greater, 0.1f, "Speed");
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
            if (tex == null)
            {
                var glb = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
                var smr = glb != null ? glb.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
                if (smr != null && smr.sharedMaterial != null) tex = smr.sharedMaterial.mainTexture as Texture2D;
            }
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTexture("_MainTex", tex);
            }
            mat.SetColor("_BaseColor", new Color(1.30f, 1.22f, 1.12f, 1f));
            mat.SetColor("_Color", new Color(1.30f, 1.22f, 1.12f, 1f));
            mat.SetColor("_OutlineColor", new Color(0.04f, 0.035f, 0.05f, 1f));
            // Contorno fino: o modelo é escalado ~1.84x, então a largura em espaço
            // local tem que ser pequena para não virar borrão preto no tecido.
            mat.SetFloat("_OutlineWidth", 0.0026f);
            mat.SetColor("_ShadowTint", new Color(0.66f, 0.62f, 0.76f, 1f));
            mat.SetColor("_RimColor", new Color(0.90f, 0.50f, 0.18f, 1f));
            mat.SetFloat("_RimPower", 2.5f);
            mat.SetFloat("_Saturation", 2.50f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
