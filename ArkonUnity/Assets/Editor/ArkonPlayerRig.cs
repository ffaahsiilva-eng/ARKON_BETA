using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Arkon.EditorTools
{
    /// Prepara o rig do personagem para tocar clipes prontos (Mixamo).
    /// O GLB do CharInicial não traz avatar Humanoid, então ele é montado aqui
    /// mapeando o esqueleto do modelo para os ossos humanos, e o controlador
    /// alterna entre parado e andando conforme a velocidade do jogador.
    public static class ArkonPlayerRig
    {
        public const string AvatarPath = "Assets/Animations/CharInicialAvatar.asset";
        public const string ControllerPath = "Assets/Animations/PlayerArkon.controller";
        public const string IdleFbxPath = "Assets/Animations/PARADOSEMARMA.fbx";
        public const string WalkFbxPath = "Assets/Animations/AndandoSemArma.fbx";
        public const string SpeedParam = "Speed";

        private static readonly (string human, string bone)[] BoneMap =
        {
            ("Hips", "Hip"),
            ("Spine", "Spine01"),
            ("Chest", "Spine02"),
            ("Neck", "NeckTwist01"),
            ("Head", "Head"),
            ("LeftShoulder", "L_Clavicle"),
            ("LeftUpperArm", "L_Upperarm"),
            ("LeftLowerArm", "L_Forearm"),
            ("LeftHand", "L_Hand"),
            ("RightShoulder", "R_Clavicle"),
            ("RightUpperArm", "R_Upperarm"),
            ("RightLowerArm", "R_Forearm"),
            ("RightHand", "R_Hand"),
            ("LeftUpperLeg", "L_Thigh"),
            ("LeftLowerLeg", "L_Calf"),
            ("LeftFoot", "L_Foot"),
            ("LeftToes", "L_ToeBase"),
            ("RightUpperLeg", "R_Thigh"),
            ("RightLowerLeg", "R_Calf"),
            ("RightFoot", "R_Foot"),
            ("RightToes", "R_ToeBase"),
        };

        public static void EnsureHumanoid(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return;
            if (importer.animationType == ModelImporterAnimationType.Human) return;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.SaveAndReimport();
        }

        public static AnimationClip LoadClip(string path)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(path);
            AnimationClip fallback = null;
            foreach (var a in assets)
            {
                var clip = a as AnimationClip;
                if (clip == null) continue;
                if (clip.name.StartsWith("__preview__")) continue;
                if (clip.name == "mixamo.com") return clip;
                if (fallback == null) fallback = clip;
            }
            return fallback;
        }

        /// Monta o avatar a partir de uma cópia do modelo em escala 1. Usar a instância
        /// normalizada da cena faria o retarget multiplicar a altura do quadril de novo.
        public static Avatar EnsureAvatar(GameObject avatarSource, Quaternion rootRotation)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath);
            if (existing != null && existing.isValid) return existing;
            if (avatarSource == null) return null;

            var temp = Object.Instantiate(avatarSource);
            temp.name = "CharInicialAvatarSource";
            temp.transform.SetParent(null);
            temp.transform.position = Vector3.zero;
            // Mesma rotação usada na cena: o avatar precisa "enxergar" o corpo virado para +Z,
            // senão o retarget lê os braços em T-pose como se apontassem para a frente.
            temp.transform.rotation = rootRotation;
            temp.transform.localScale = Vector3.one;
            var modelRoot = temp;

            var bones = new Dictionary<string, Transform>();
            foreach (var t in modelRoot.GetComponentsInChildren<Transform>(true))
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;

            var human = new List<HumanBone>();
            foreach (var pair in BoneMap)
            {
                if (!bones.ContainsKey(pair.bone)) continue;
                human.Add(new HumanBone
                {
                    boneName = pair.bone,
                    humanName = pair.human,
                    limit = new HumanLimit { useDefaultValues = true },
                });
            }

            var skeleton = new List<SkeletonBone>();
            foreach (var t in modelRoot.GetComponentsInChildren<Transform>(true))
            {
                skeleton.Add(new SkeletonBone
                {
                    name = t.name,
                    position = t.localPosition,
                    rotation = t.localRotation,
                    scale = t.localScale,
                });
            }

            var description = new HumanDescription
            {
                human = human.ToArray(),
                skeleton = skeleton.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false,
            };

            var avatar = AvatarBuilder.BuildHumanAvatar(modelRoot, description);
            avatar.name = "CharInicialAvatar";

            if (existing != null) AssetDatabase.DeleteAsset(AvatarPath);
            AssetDatabase.CreateAsset(avatar, AvatarPath);
            AssetDatabase.SaveAssets();
            Object.DestroyImmediate(temp);
            return avatar;
        }

        public static AnimatorController EnsureController(AnimationClip idle, AnimationClip walk)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter(SpeedParam, AnimatorControllerParameterType.Float);

            var machine = controller.layers[0].stateMachine;

            var idleState = machine.AddState("Parado");
            idleState.motion = idle;
            idleState.writeDefaultValues = true;
            machine.defaultState = idleState;

            var walkState = machine.AddState("Andando");
            walkState.motion = walk;
            walkState.writeDefaultValues = true;

            var toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0.14f;
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.15f, SpeedParam);

            var toIdle = walkState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0.18f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.15f, SpeedParam);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// Anexa (ou reaproveita) o Animator no modelo e devolve o componente.
        public static Animator Attach(GameObject modelRoot, GameObject avatarSource, Quaternion rootRotation, AnimationClip idle, AnimationClip walk)
        {
            if (modelRoot == null || idle == null) return null;
            var avatar = EnsureAvatar(avatarSource != null ? avatarSource : modelRoot, rootRotation);
            if (avatar == null || !avatar.isValid)
            {
                Debug.LogWarning("ArkonPlayerRig: avatar Humanoid inválido, animação não aplicada.");
                return null;
            }
            var controller = EnsureController(idle, walk);

            var animator = modelRoot.GetComponent<Animator>();
            if (animator == null) animator = modelRoot.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return animator;
        }
    }
}
