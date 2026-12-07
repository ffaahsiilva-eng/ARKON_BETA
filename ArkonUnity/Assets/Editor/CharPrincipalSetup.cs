using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arkon.Editor
{
    public static class CharPrincipalSetup
    {
        private const string GlbPath = "Assets/Models/PersonagemAbobora.fbx";
        private const string MaterialPath = "Assets/Materials/PlayerAboboraToon.mat";
        private const string TexturePath = "Assets/Textures/PersonagemAbobora_BaseColor.jpg";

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

            // Sem animação: remove qualquer Animator que venha dentro do FBX.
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

            // Animações removidas: o personagem fica na pose de repouso do FBX até
            // uma nova animação ser montada.
            var anim = model.GetComponent<Animator>();
            if (anim != null) Object.DestroyImmediate(anim);

            var ap = player.GetComponent<Arkon.ArkonPlayer>();
            if (ap != null) ap.visualRoot = visual;

            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(player.scene);
            // Cena sem caminho abriria o diálogo "Salvar Cena"; o BuildAll salva no fim.
            if (!string.IsNullOrEmpty(player.scene.path))
                EditorSceneManager.SaveScene(player.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[CharPrincipalSetup] CharPrincipal configured (sem animação).");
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
