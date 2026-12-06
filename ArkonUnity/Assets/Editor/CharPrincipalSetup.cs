using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arkon.Editor
{
    public static class CharPrincipalSetup
    {
        private const string GlbPath = "Assets/Models/CharPrincipal.glb";
        private const string AvatarPath = "Assets/Models/CharPrincipalAvatar.asset";
        private const string ControllerPath = "Assets/Animations/PlayerArkon.controller";
        private const string HairGlbPath = "Assets/Models/CebeloInicial.glb";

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
                Debug.LogError("[CharPrincipalSetup] CharPrincipal.glb not found.");
                return;
            }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(glb, visual);
            model.name = "CharPrincipalModel";
            model.transform.localPosition = Vector3.zero;
            // Toes em CharPrincipal.glb apontam -X; +90° em Y alinha a frente exatamente para +Z (Visual.forward)
            model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            // Escala para ~1.85m de altura e apoia os pés em y = 0
            var smr = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            float scale = 1.688f;
            if (smr != null)
            {
                smr.updateWhenOffscreen = true;
                Bounds b = smr.bounds;
                if (b.size.y > 0.01f)
                    scale = 1.85f / b.size.y;
            }
            model.transform.localScale = Vector3.one * scale;
            if (smr != null)
            {
                Bounds b2 = smr.bounds;
                model.transform.position += new Vector3(0f, -b2.min.y, 0f);
            }

            // Cria Humanoid Avatar mapeando os ossos mixamorig:*
            var avatar = BuildMixamoAvatar(model);
            AssetDatabase.CreateAsset(avatar, AvatarPath);

            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.avatar = avatar;
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            anim.applyRootMotion = false;

            // Anexa cabelo CebeloInicial.glb no osso Head
            Transform headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            var hairPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HairGlbPath);
            if (headBone != null && hairPrefab != null)
            {
                var pivot = new GameObject("HairPivot");
                pivot.transform.SetParent(headBone, false);
                float headScale = Mathf.Max(0.01f, headBone.lossyScale.y);
                pivot.transform.localScale = Vector3.one * (0.31f / headScale);
                pivot.transform.localPosition = new Vector3(0f, 0.068f, -0.01f);
                pivot.transform.localRotation = Quaternion.identity;

                var hairInst = (GameObject)PrefabUtility.InstantiatePrefab(hairPrefab, pivot.transform);
                hairInst.name = "CebeloInicial";
                hairInst.transform.localPosition = Vector3.zero;
                hairInst.transform.localRotation = Quaternion.identity;
                hairInst.transform.localScale = Vector3.one;

                var wind = pivot.AddComponent<Arkon.HairWindPhysics>();
                wind.playerRoot = player.transform;
            }

            var ap = player.GetComponent<Arkon.ArkonPlayer>();
            if (ap != null) ap.visualRoot = visual;

            var drv = player.GetComponent<Arkon.PlayerAnimationDriver>();
            if (drv != null) drv.visualRoot = visual;

            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(player.scene);
            EditorSceneManager.SaveScene(player.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[CharPrincipalSetup] CharPrincipal configured successfully! avatar.isHuman=" + avatar.isHuman + " isValid=" + avatar.isValid);
        }

        private static Avatar BuildMixamoAvatar(GameObject root)
        {
            var map = new (string human, string mixamo)[]
            {
                ("Hips", "mixamorig:Hips"),
                ("Spine", "mixamorig:Spine"),
                ("Chest", "mixamorig:Spine1"),
                ("UpperChest", "mixamorig:Spine2"),
                ("Neck", "mixamorig:Neck"),
                ("Head", "mixamorig:Head"),
                ("LeftShoulder", "mixamorig:LeftShoulder"),
                ("LeftUpperArm", "mixamorig:LeftArm"),
                ("LeftLowerArm", "mixamorig:LeftForeArm"),
                ("LeftHand", "mixamorig:LeftHand"),
                ("RightShoulder", "mixamorig:RightShoulder"),
                ("RightUpperArm", "mixamorig:RightArm"),
                ("RightLowerArm", "mixamorig:RightForeArm"),
                ("RightHand", "mixamorig:RightHand"),
                ("LeftUpperLeg", "mixamorig:LeftUpLeg"),
                ("LeftLowerLeg", "mixamorig:LeftLeg"),
                ("LeftFoot", "mixamorig:LeftFoot"),
                ("LeftToes", "mixamorig:LeftToeBase"),
                ("RightUpperLeg", "mixamorig:RightUpLeg"),
                ("RightLowerLeg", "mixamorig:RightLeg"),
                ("RightFoot", "mixamorig:RightFoot"),
                ("RightToes", "mixamorig:RightToeBase"),
            };

            var byName = new Dictionary<string, Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                byName[t.name] = t;

            var humanBones = new List<HumanBone>();
            foreach (var (human, mixamo) in map)
            {
                if (byName.ContainsKey(mixamo))
                {
                    humanBones.Add(new HumanBone
                    {
                        humanName = human,
                        boneName = mixamo,
                        limit = new HumanLimit { useDefaultValues = true }
                    });
                }
            }

            var skeletonBones = new List<SkeletonBone>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                skeletonBones.Add(new SkeletonBone
                {
                    name = t.name,
                    position = t.localPosition,
                    rotation = t.localRotation,
                    scale = t.localScale
                });
            }

            var desc = new HumanDescription
            {
                human = humanBones.ToArray(),
                skeleton = skeletonBones.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false
            };

            var avatar = AvatarBuilder.BuildHumanAvatar(root, desc);
            avatar.name = "CharPrincipalAvatar";
            return avatar;
        }
    }
}
