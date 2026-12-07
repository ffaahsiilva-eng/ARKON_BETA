using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arkon.Editor
{
    /// <summary>
    /// Monstro Ch30 (Mixamo): troca o visual dos inimigos pelo FBX, assa os clipes
    /// (parado/alerta/andando/ataque) no rig do próprio modelo e liga o Animator +
    /// EnemyAI. Usado pelo "Arkon/Setup Monster" e pelo rebuild da cena.
    /// </summary>
    public static class MonsterCh30Setup
    {
        public const string ModelPath = "Assets/Models/MonstroCh30.fbx";
        public const string MaterialPath = "Assets/Materials/MonstroCh30Toon.mat";
        public const string MaterialPathBody = "Assets/Materials/MonstroCh30BodyToon.mat";
        public const string ControllerPath = "Assets/Animations/MonsterCh30.controller";
        public const string TexturePath = "Assets/Textures/Ch30_1002_Diffuse.png";
        // O Ch30 tem duas malhas (submeshes) com atlas distintos: o corpo/cabeça
        // usa o 1001 e o resto o 1002. Faltando um deles, aquela parte cai no
        // material branco do importador.
        public const string TexturePathBody = "Assets/Textures/Ch30_1001_Diffuse.png";

        private const string WalkFbx = "Assets/Animations/MonsterWalkSource.fbx";
        private const string AttackFbx = "Assets/Animations/MonsterAttackSource.fbx";
        private const string IdleClipPath = "Assets/Animations/MonsterIdle.anim";
        private const string AlertClipPath = "Assets/Animations/MonsterAlert.anim";
        private const string WalkClipPath = "Assets/Animations/MonsterWalk.anim";
        private const string AttackClipPath = "Assets/Animations/MonsterAttack.anim";
        private const int BakeFrameRate = 30;
        public const float VisualHeight = 1.8f;
        // O clipe de caminhada anda 1,29 m em 4,03 s (0,32 m/s). Andar nessa
        // velocidade mantém cada passo do monstro casado com o chão, sem deslizar.
        public const float WalkSpeed = 0.34f;
        // O golpe toca acelerado para o dano sair mais cedo.
        public const float AttackSpeed = 1.2f;
        // Fração do golpe em que o dano entra (braço descendo).
        public const float AttackHitFraction = 0.68f;

        /// <summary>Duração do alerta (detecção) em segundos.</summary>
        public static float AlertLength => ClipLength(AlertClipPath);
        /// <summary>Duração do golpe em segundos; o dano entra no fim.</summary>
        public static float AttackLength => ClipLength(AttackClipPath);

        private static float ClipLength(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            return clip != null ? clip.length : 1f;
        }

        [MenuItem("Arkon/Setup Monster")]
        public static void Setup()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[MonsterCh30Setup] Saia do play mode antes de rodar o setup.");
                return;
            }

            EnsureModelImport();
            EnsureClipImport(WalkFbx);
            EnsureClipImport(AttackFbx);

            // Alerta/parado vêm do próprio modelo; andar e ataque dos FBX Mixamo.
            var alertClip = BakeClip(ModelPath, AlertClipPath, false) ?? LoadClipAsset(AlertClipPath);
            var walkClip = BakeClip(WalkFbx, WalkClipPath, true) ?? LoadClipAsset(WalkClipPath);
            var attackClip = BakeClip(AttackFbx, AttackClipPath, false) ?? LoadClipAsset(AttackClipPath);
            var idleClip = BuildPoseClip(alertClip, IdleClipPath) ?? LoadClipAsset(IdleClipPath);

            var controller = BuildController(idleClip, alertClip, walkClip, attackClip);

            int swapped = ApplyToScene(controller);

            var scene = EditorSceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[MonsterCh30Setup] Monstro configurado: inimigos=" + swapped
                + " idle=" + (idleClip != null) + " alerta=" + (alertClip != null)
                + " andando=" + (walkClip != null) + " ataque=" + (attackClip != null));
        }

        // Todos os inimigos da cena passam a usar o Ch30 com o mesmo controller.
        private static int ApplyToScene(RuntimeAnimatorController controller)
        {
            var enemies = Object.FindObjectsByType<Arkon.EnemyAI>(FindObjectsInactive.Exclude);
            foreach (var ai in enemies)
            {
                var visual = ai.visualRoot != null ? ai.visualRoot : ai.transform.Find("Visual");
                if (visual == null) continue;

                var animator = AttachVisual(visual, VisualHeight, controller);
                if (animator == null) continue;

                ai.animator = animator;
                ai.alertDuration = AlertLength;
                ai.attackDuration = AttackLength / AttackSpeed;
                ai.attackHitFraction = AttackHitFraction;
                // Passo do clipe e velocidade do corpo na mesma medida.
                ai.moveSpeed = WalkSpeed;
                ai.patrolSpeed = WalkSpeed;
                EditorUtility.SetDirty(ai);
            }
            return enemies.Length;
        }

        /// <summary>
        /// Instancia o modelo dentro do Visual, aplica o material toon, assenta os
        /// pés em y = 0 e liga o Animator sem avatar (curvas genéricas assadas).
        /// </summary>
        public static Animator AttachVisual(Transform visual, float targetHeight, RuntimeAnimatorController controller)
        {
            var prefab = LoadModelPrefab();
            if (prefab == null) return null;

            // Remove o visual antigo, mantendo a sombra de contato do chão.
            for (int i = visual.childCount - 1; i >= 0; i--)
            {
                var child = visual.GetChild(i);
                if (child.name == "ContactShadow") continue;
                Object.DestroyImmediate(child.gameObject);
            }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, visual);
            model.name = "MonstroCh30Model";
            model.transform.localPosition = Vector3.zero;
            // Mixamo exporta o personagem de frente para +Z, igual ao Visual.
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                // A malha do Ch30 tem dois submeshes com atlas diferentes (1001 e
                // 1002). Preencher todos os slots evita que o segundo submesh fique
                // com o material branco do importador.
                var sources = r.sharedMaterials;
                int slots = Mathf.Max(1, sources.Length);
                var mats = new Material[slots];
                for (int i = 0; i < slots; i++)
                {
                    var src = sources.Length > i ? sources[i] : null;
                    mats[i] = EnsureMaterial(src != null ? src.mainTexture : null);
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
                var skin = r as SkinnedMeshRenderer;
                if (skin != null) skin.updateWhenOffscreen = true;
            }

            Bounds worldBounds = new Bounds();
            bool hasBounds = false;
            foreach (var r in renderers)
            {
                if (!hasBounds) { worldBounds = r.bounds; hasBounds = true; }
                else worldBounds.Encapsulate(r.bounds);
            }
            if (hasBounds && worldBounds.size.y > 0.001f)
            {
                float s = targetHeight / worldBounds.size.y;
                model.transform.localScale = Vector3.one * s;
                Vector3 localCenter = visual.InverseTransformPoint(worldBounds.center);
                Vector3 localMin = visual.InverseTransformPoint(worldBounds.min);
                model.transform.localPosition = new Vector3(-localCenter.x * s, -localMin.y * s, -localCenter.z * s);
            }

            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.avatar = null;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.Normal;
            return animator;
        }

        private static GameObject LoadModelPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (prefab != null) return prefab;

            AssetDatabase.ImportAsset(ModelPath,
                ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        }

        private static void EnsureModelImport()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[MonsterCh30Setup] Importer não encontrado para " + ModelPath);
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

            if (AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath) == null)
            {
                importer.ExtractTextures("Assets/Textures");
                AssetDatabase.Refresh();
            }
        }

        // FBX Mixamo: humanóide com avatar próprio (o bake usa esse avatar para
        // retargetar sem distorcer as pernas) e sem material importado.
        private static void EnsureClipImport(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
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

        private static AnimationClip LoadClipAsset(string path)
        {
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        }

        private static AnimationClip BakeClip(string fbxPath, string outPath, bool loop)
        {
            var source = LoadClip(fbxPath);
            if (source == null) return null;
            return HumanoidClipBaker.Bake(source, ModelPath, Arkon.ArkonHumanoidAvatar.RigKind.Keron,
                outPath, loop, BakeFrameRate, true);
        }

        // Parado: primeira pose do alerta gravada como pose fixa em loop de 1s.
        // Copia os valores das curvas em t = 0 (SampleAnimation não aplica a pose
        // nos rigs Mixamo deste projeto) e achata em duas chaves.
        private static AnimationClip BuildPoseClip(AnimationClip source, string outPath)
        {
            if (source == null) return null;

            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
            if (existing != null) AssetDatabase.DeleteAsset(outPath);

            var clip = new AnimationClip { name = System.IO.Path.GetFileNameWithoutExtension(outPath), frameRate = BakeFrameRate };
            AssetDatabase.CreateAsset(clip, outPath);

            foreach (var binding in AnimationUtility.GetCurveBindings(source))
            {
                var curve = AnimationUtility.GetEditorCurve(source, binding);
                if (curve == null || curve.length == 0) continue;
                float v = curve.Evaluate(0f);
                var flat = new AnimationCurve(new Keyframe(0f, v), new Keyframe(1f, v));
                AnimationUtility.SetEditorCurve(clip, binding, flat);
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

        private static RuntimeAnimatorController BuildController(AnimationClip idle, AnimationClip alert,
            AnimationClip walk, AnimationClip attack)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller != null) AssetDatabase.DeleteAsset(ControllerPath);
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Alert", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Parado");
            idleState.motion = idle;
            idleState.writeDefaultValues = true;
            var alertState = AddState(machine, "Alerta", alert);
            var walkState = AddState(machine, "Andando", walk);
            var attackState = AddState(machine, "Ataque", attack);
            attackState.speed = AttackSpeed;
            machine.defaultState = idleState;

            // Locomoção normal.
            AddSpeedTransition(idleState, walkState, true, 0.15f);
            AddSpeedTransition(walkState, idleState, false, 0.15f);

            // Alerta de detecção: toca inteiro e emenda na caminhada (ou no parado).
            var idleToAlert = idleState.AddTransition(alertState);
            idleToAlert.hasExitTime = false;
            idleToAlert.duration = 0.1f;
            idleToAlert.AddCondition(AnimatorConditionMode.If, 0f, "Alert");

            var walkToAlert = walkState.AddTransition(alertState);
            walkToAlert.hasExitTime = false;
            walkToAlert.duration = 0.1f;
            walkToAlert.AddCondition(AnimatorConditionMode.If, 0f, "Alert");

            AddExitTransition(alertState, walkState, true);
            AddExitTransition(alertState, idleState, false);

            // Golpe: entra de qualquer locomoção e volta ao terminar.
            if (attack != null)
            {
                var idleToAttack = idleState.AddTransition(attackState);
                idleToAttack.hasExitTime = false;
                idleToAttack.duration = 0.08f;
                idleToAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

                var walkToAttack = walkState.AddTransition(attackState);
                walkToAttack.hasExitTime = false;
                walkToAttack.duration = 0.08f;
                walkToAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

                AddExitTransition(attackState, walkState, true);
                AddExitTransition(attackState, idleState, false);
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorState AddState(AnimatorStateMachine machine, string name, AnimationClip clip)
        {
            var state = machine.AddState(name);
            state.motion = clip;
            state.writeDefaultValues = true;
            return state;
        }

        private static void AddSpeedTransition(AnimatorState from, AnimatorState to, bool moving, float duration)
        {
            var tr = from.AddTransition(to);
            tr.hasExitTime = false;
            tr.duration = duration;
            if (moving) tr.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            else tr.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        }

        private static void AddExitTransition(AnimatorState from, AnimatorState to, bool moving)
        {
            var tr = from.AddTransition(to);
            tr.hasExitTime = true;
            tr.exitTime = 1f;
            tr.duration = 0.15f;
            if (moving) tr.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            else tr.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        }

        // Material toon do monstro: mesma receita escura do Keron, contorno fino.
        // Um material por atlas (1001 corpo, 1002 restante), escolhido pela textura
        // original do slot, para nenhuma parte herdar o branco do importador.
        private static Material EnsureMaterial(Texture sourceTex)
        {
            var shader = Shader.Find("Arkon/ToonOutline");
            if (shader == null) return null;

            bool body = sourceTex != null && sourceTex.name.Contains("1001");
            string matPath = body ? MaterialPathBody : MaterialPath;
            string texPath = body ? TexturePathBody : TexturePath;

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = body ? "MonstroCh30BodyToon" : "MonstroCh30Toon" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = shader;

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) tex = sourceTex as Texture2D;
            if (tex == null && !body)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                var smr = prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
                if (smr != null && smr.sharedMaterial != null) tex = smr.sharedMaterial.mainTexture as Texture2D;
            }
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTexture("_MainTex", tex);
            }

            mat.SetColor("_BaseColor", new Color(1.42f, 1.38f, 1.30f, 1f));
            mat.SetColor("_Color", Color.white);
            mat.SetColor("_OutlineColor", new Color(0.06f, 0.05f, 0.07f, 1f));
            mat.SetFloat("_OutlineWidth", 0.010f);
            mat.SetColor("_ShadowTint", new Color(0.72f, 0.74f, 0.84f, 1f));
            mat.SetColor("_RimColor", new Color(0.10f, 0.07f, 0.04f, 1f));
            mat.SetFloat("_RimPower", 3.4f);
            mat.SetColor("_Emission", new Color(0.008f, 0.006f, 0.010f, 1f));
            mat.SetFloat("_Saturation", 1.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
