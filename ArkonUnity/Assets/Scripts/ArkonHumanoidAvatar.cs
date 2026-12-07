using UnityEngine;

namespace Arkon
{
    /// <summary>
    /// Monta o Avatar humanóide de um rig a partir do próprio esqueleto. Usado no
    /// editor para assar os clipes Mixamo já retargetados nas proporções do modelo
    /// (o retarget em runtime com avatar gerado por AvatarBuilder deforma o
    /// esqueleto; o clipe assado dispensa avatar no Animator).
    /// </summary>
    public static class ArkonHumanoidAvatar
    {
        public enum RigKind { Abobora, Keron }

        public static Avatar Build(GameObject root, RigKind kind)
        {
            if (root == null) return null;

            var map = kind == RigKind.Keron ? KeronMap : AboboraMap;
            var bones = root.GetComponentsInChildren<Transform>(true);
            var humanBones = new System.Collections.Generic.List<HumanBone>();

            for (int i = 0; i < map.GetLength(0); i++)
            {
                var bone = FindBone(bones, map[i, 1]);
                if (bone == null) continue;
                humanBones.Add(new HumanBone
                {
                    humanName = map[i, 0],
                    boneName = bone.name,
                    limit = new HumanLimit { useDefaultValues = true }
                });
            }

            var skeleton = new System.Collections.Generic.List<SkeletonBone>();
            foreach (var t in bones)
            {
                // A raiz entra na lista: sem ela o AvatarBuilder gera um esqueleto
                // deslocado e o retarget colapsa o tronco.
                skeleton.Add(new SkeletonBone
                {
                    name = t.name,
                    position = t.localPosition,
                    rotation = t.localRotation,
                    scale = t.localScale
                });
            }

            var description = new HumanDescription
            {
                human = humanBones.ToArray(),
                skeleton = skeleton.ToArray()
            };

            var avatar = AvatarBuilder.BuildHumanAvatar(root, description);
            if (avatar == null || !avatar.isValid || !avatar.isHuman) return null;
            avatar.name = root.name + "_Avatar";
            return avatar;
        }

        private static Transform FindBone(Transform[] bones, string shortName)
        {
            foreach (var t in bones)
            {
                if (t.name == shortName || t.name.EndsWith(":" + shortName)) return t;
            }
            return null;
        }

        private static readonly string[,] AboboraMap =
        {
            { "Hips", "Hips" },
            { "Spine", "Spine" },
            { "Chest", "Spine1" },
            { "UpperChest", "Spine2" },
            { "Neck", "Neck" },
            { "Head", "Head" },
            { "LeftShoulder", "LeftShoulder" },
            { "LeftUpperArm", "LeftArm" },
            { "LeftLowerArm", "LeftForeArm" },
            { "LeftHand", "LeftHand" },
            { "RightShoulder", "RightShoulder" },
            { "RightUpperArm", "RightArm" },
            { "RightLowerArm", "RightForeArm" },
            { "RightHand", "RightHand" },
            { "LeftUpperLeg", "LeftUpLeg" },
            { "LeftLowerLeg", "LeftLeg" },
            { "LeftFoot", "LeftFoot" },
            { "LeftToes", "LeftToeBase" },
            { "RightUpperLeg", "RightUpLeg" },
            { "RightLowerLeg", "RightLeg" },
            { "RightFoot", "RightFoot" },
            { "RightToes", "RightToeBase" }
        };

        private static readonly string[,] KeronMap =
        {
            { "Hips", "Hip" },
            { "Spine", "Waist" },
            { "Chest", "Spine01" },
            { "UpperChest", "Spine02" },
            { "Neck", "NeckTwist01" },
            { "Head", "Head" },
            { "LeftShoulder", "L_Clavicle" },
            { "LeftUpperArm", "L_Upperarm" },
            { "LeftLowerArm", "L_Forearm" },
            { "LeftHand", "L_Hand" },
            { "RightShoulder", "R_Clavicle" },
            { "RightUpperArm", "R_Upperarm" },
            { "RightLowerArm", "R_Forearm" },
            { "RightHand", "R_Hand" },
            { "LeftUpperLeg", "L_Thigh" },
            { "LeftLowerLeg", "L_Calf" },
            { "LeftFoot", "L_Foot" },
            { "RightUpperLeg", "R_Thigh" },
            { "RightLowerLeg", "R_Calf" },
            { "RightFoot", "R_Foot" }
        };
    }
}
