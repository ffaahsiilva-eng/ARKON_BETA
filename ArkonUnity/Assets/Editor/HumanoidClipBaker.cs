using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Arkon.Editor
{
    /// <summary>
    /// Assa um clipe humanóide (Mixamo) nos ossos de um rig qualquer: monta o Avatar
    /// do rig de destino, deixa o Unity retargetar o clipe nele e grava o resultado
    /// como curvas genéricas de rotação/posição. O Animator em runtime fica sem
    /// avatar, então a pose é exatamente a mesma do retarget (sem deformar o rig).
    /// </summary>
    public static class HumanoidClipBaker
    {
        public static AnimationClip Bake(
            AnimationClip sourceClip,
            string targetModelPath,
            ArkonHumanoidAvatar.RigKind kind,
            string outPath,
            bool loop,
            int frameRate,
            bool useTargetAvatar = false,
            bool keepRootMotion = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(targetModelPath);
            if (sourceClip == null || prefab == null) return null;

            var target = Object.Instantiate(prefab);
            target.transform.position = Vector3.zero;

            // Clipe do mesmo rig do modelo: o avatar importado conhece os eixos
            // reais dos ossos e reproduz a animação sem distorcer joelhos/ombros.
            // O avatar sintético fica para clipes de rigs diferentes.
            var animator = target.GetComponent<Animator>();
            if (animator == null) animator = target.AddComponent<Animator>();
            var avatar = useTargetAvatar ? animator.avatar : null;
            if (avatar == null) avatar = ArkonHumanoidAvatar.Build(target, kind);
            if (avatar == null)
            {
                Object.DestroyImmediate(target);
                Debug.LogWarning("[HumanoidClipBaker] Avatar inválido para " + targetModelPath);
                return null;
            }

            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var all = target.GetComponentsInChildren<Transform>(true);
            var bones = new List<Transform>();
            foreach (var t in all)
                if (t != target.transform) bones.Add(t);

            // Pose de repouso + sola de referência, antes de qualquer clipe entrar.
            var restRot = new Quaternion[bones.Count];
            var restPos = new Vector3[bones.Count];
            for (int i = 0; i < bones.Count; i++)
            {
                restRot[i] = bones[i].localRotation;
                restPos[i] = bones[i].localPosition;
            }
            var skinned = target.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var probeMesh = new Mesh();
            float restSole = float.MaxValue;
            foreach (var smr in skinned)
                restSole = Mathf.Min(restSole, LowestPoint(smr, probeMesh));

            int frames = Mathf.Max(1, Mathf.RoundToInt(sourceClip.length * frameRate));
            var rotSamples = new Quaternion[bones.Count][];
            var posSamples = new Vector3[bones.Count][];
            for (int i = 0; i < bones.Count; i++)
            {
                rotSamples[i] = new Quaternion[frames + 1];
                posSamples[i] = new Vector3[frames + 1];
            }

            for (int f = 0; f <= frames; f++)
            {
                float time = sourceClip.length * (f / (float)frames);
                sourceClip.SampleAnimation(target, time);
                for (int i = 0; i < bones.Count; i++)
                {
                    rotSamples[i][f] = bones[i].localRotation;
                    posSamples[i][f] = bones[i].localPosition;
                }
            }

            // O clipe Mixamo carrega a translação do quadril (anda para frente).
            // O Animator em runtime não usa root motion, então essa translação
            // viraria um deslize e um "salto" a cada loop: remove só a parte
            // horizontal do movimento (no espaço do pai, seja qual for o eixo
            // vertical do rig) e mantém o balanço para cima e para baixo.
            int hips = -1;
            for (int i = 0; i < bones.Count; i++)
                if (bones[i].name.EndsWith("Hips")) { hips = i; break; }

            if (!keepRootMotion && hips >= 0 && bones[hips].parent != null)
            {
                Quaternion toParent = Quaternion.Inverse(bones[hips].parent.rotation);
                Vector3 first = posSamples[hips][0];
                for (int f = 1; f <= frames; f++)
                {
                    Vector3 world = bones[hips].parent.rotation * (posSamples[hips][f] - first);
                    Vector3 local = toParent * new Vector3(0f, world.y, 0f);
                    posSamples[hips][f] = first + local;
                }
            }

            // Chão: se algum frame afunda abaixo da sola da pose de repouso,
            // sobe o quadril do clipe inteiro por essa diferença. Vale para pose
            // agachada de ataque, passada larga ou rig com eixos trocados.
            if (skinned.Length > 0 && hips >= 0 && bones[hips].parent != null)
            {
                float clipSole = float.MaxValue;
                int steps = Mathf.Min(12, frames);
                for (int s = 0; s <= steps; s++)
                {
                    int frame = Mathf.RoundToInt(frames * (s / (float)steps));
                    for (int i = 0; i < bones.Count; i++)
                    {
                        bones[i].localRotation = rotSamples[i][frame];
                        bones[i].localPosition = posSamples[i][frame];
                    }
                    foreach (var smr in skinned)
                        clipSole = Mathf.Min(clipSole, LowestPoint(smr, probeMesh));
                }

                float lift = restSole - clipSole;
                if (lift > 0.0005f)
                {
                    Quaternion toParent = Quaternion.Inverse(bones[hips].parent.rotation);
                    Vector3 up = toParent * new Vector3(0f, lift, 0f);
                    // Frame 0 também sobe, senão o loop começa com um quadro afundado.
                    for (int f = 0; f <= frames; f++)
                        posSamples[hips][f] += up;
                }
            }

            Object.DestroyImmediate(probeMesh);

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
            if (clip != null) AssetDatabase.DeleteAsset(outPath);
            clip = new AnimationClip { name = System.IO.Path.GetFileNameWithoutExtension(outPath), frameRate = frameRate };
            AssetDatabase.CreateAsset(clip, outPath);

            var rotComponents = new[] { "localRotation.x", "localRotation.y", "localRotation.z", "localRotation.w" };
            var posComponents = new[] { "localPosition.x", "localPosition.y", "localPosition.z" };

            for (int i = 0; i < bones.Count; i++)
            {
                string path = AnimationUtility.CalculateTransformPath(bones[i], target.transform);

                for (int c = 0; c < 4; c++)
                {
                    if (!VariesRot(rotSamples[i], c)) continue;
                    var keys = new Keyframe[frames + 1];
                    for (int f = 0; f <= frames; f++)
                        keys[f] = new Keyframe(sourceClip.length * (f / (float)frames), Component(rotSamples[i][f], c));
                    AnimationUtility.SetEditorCurve(clip,
                        EditorCurveBinding.FloatCurve(path, typeof(Transform), rotComponents[c]),
                        new AnimationCurve(keys));
                }

                for (int c = 0; c < 3; c++)
                {
                    if (!VariesPos(posSamples[i], c)) continue;
                    var keys = new Keyframe[frames + 1];
                    for (int f = 0; f <= frames; f++)
                        keys[f] = new Keyframe(sourceClip.length * (f / (float)frames), Component(posSamples[i][f], c));
                    AnimationUtility.SetEditorCurve(clip,
                        EditorCurveBinding.FloatCurve(path, typeof(Transform), posComponents[c]),
                        new AnimationCurve(keys));
                }
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.startTime = 0f;
            settings.stopTime = sourceClip.length;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();

            Object.DestroyImmediate(target);
            return clip;
        }

        // Ponto mais baixo da malha vestida (mundo), para assentar o clipe no chão.
        private static float LowestPoint(SkinnedMeshRenderer smr, Mesh mesh)
        {
            if (smr == null || smr.sharedMesh == null) return float.MaxValue;
            smr.BakeMesh(mesh);
            var verts = mesh.vertices;
            Matrix4x4 m = smr.transform.localToWorldMatrix;
            float min = float.MaxValue;
            for (int i = 0; i < verts.Length; i++)
            {
                float y = m.MultiplyPoint3x4(verts[i]).y;
                if (y < min) min = y;
            }
            return min;
        }

        private static float Component(Quaternion q, int c)
        {
            if (c == 0) return q.x;
            if (c == 1) return q.y;
            if (c == 2) return q.z;
            return q.w;
        }
        private static float Component(Vector3 v, int c)
        {
            if (c == 0) return v.x;
            if (c == 1) return v.y;
            return v.z;
        }

        private static bool VariesRot(Quaternion[] samples, int c)
        {
            float lo = Component(samples[0], c), hi = lo;
            for (int i = 1; i < samples.Length; i++)
            {
                float v = Component(samples[i], c);
                if (v < lo) lo = v;
                if (v > hi) hi = v;
            }
            return hi - lo > 0.00002f;
        }

        private static bool VariesPos(Vector3[] samples, int c)
        {
            float lo = Component(samples[0], c), hi = lo;
            for (int i = 1; i < samples.Length; i++)
            {
                float v = Component(samples[i], c);
                if (v < lo) lo = v;
                if (v > hi) hi = v;
            }
            return hi - lo > 0.00002f;
        }
    }
}
