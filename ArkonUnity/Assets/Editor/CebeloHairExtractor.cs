using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Arkon.Editor
{
    /// O GLB do cabelo (CebeloInicial) veio do Tripo com a cabeça-manequim inteira
    /// colada na juba. Para usar só o cabelo, este utilitário remove os triângulos
    /// que ficam dentro do elipsoide do crânio do manequim (a pele: rosto, orelhas,
    /// pescoço) e guarda a casca de cabelo, que fica por fora.
    public static class CebeloHairExtractor
    {
        private const string SourcePath = "Assets/Models/CebeloInicial.glb";
        private const string TargetPath = "Assets/Models/CebeloHair.asset";
        /// Quando verdadeiro soma o corte por cor da textura ao corte geométrico.
        private const bool KeepTextureCut = true;

        // Elipsoide da face/pescoço no espaço local do GLB (eixos: x = profundidade,
        // y = altura, z = largura). Medido pelos vértices de pele da textura.
        private static readonly Vector3 SkullCenter = new Vector3(-0.12f, -0.06f, 0f);
        private static readonly Vector3 SkullRadius = new Vector3(0.30f, 0.28f, 0.26f);

        [MenuItem("Arkon/Extrair Cabelo do CebeloInicial")]
        public static void Extract()
        {
            Debug.Log("Extraindo cabelo (corte por " + (KeepTextureCut ? "textura + elipsoide" : "elipsoide") + ")");

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
            if (source == null)
            {
                Debug.LogError("CebeloInicial.glb não encontrado em " + SourcePath);
                return;
            }

            var meshFilter = source.GetComponent<MeshFilter>();
            if (meshFilter == null || meshFilter.sharedMesh == null)
            {
                Debug.LogError("CebeloInicial.glb não tem MeshFilter na raiz.");
                return;
            }

            var sourceMesh = meshFilter.sharedMesh;
            var renderer = source.GetComponent<MeshRenderer>();
            var texture = renderer != null && renderer.sharedMaterial != null
                ? renderer.sharedMaterial.mainTexture as Texture2D
                : null;
            if (texture == null)
            {
                Debug.LogError("CebeloInicial.glb não tem textura principal.");
                return;
            }

            var readable = CopyToReadable(texture);
            var vertices = sourceMesh.vertices;
            var normals = sourceMesh.normals;
            var uvs = sourceMesh.uv;
            var triangles = sourceMesh.triangles;

            var keptTriangles = new List<int>(triangles.Length);
            for (var i = 0; i + 2 < triangles.Length; i += 3)
            {
                var ia = triangles[i];
                var ib = triangles[i + 1];
                var ic = triangles[i + 2];
                // Só remove quando os três vértices são pele do manequim: assim o
                // cabelo que encosta no rosto (franja, costeletas) não é cortado.
                if (KeepTextureCut && IsSkin(readable.GetPixelBilinear(uvs[ia].x, uvs[ia].y)) &&
                    IsSkin(readable.GetPixelBilinear(uvs[ib].x, uvs[ib].y)) &&
                    IsSkin(readable.GetPixelBilinear(uvs[ic].x, uvs[ic].y)))
                {
                    continue;
                }

                var centroid = (vertices[ia] + vertices[ib] + vertices[ic]) / 3f;
                if (IsInsideSkull(centroid) && IsInsideSkull(vertices[ia]) &&
                    IsInsideSkull(vertices[ib]) && IsInsideSkull(vertices[ic]))
                {
                    continue;
                }

                keptTriangles.Add(ia);
                keptTriangles.Add(ib);
                keptTriangles.Add(ic);
            }

            Object.DestroyImmediate(readable);

            if (keptTriangles.Count == 0)
            {
                Debug.LogError("Nenhum triângulo sobrou depois do corte.");
                return;
            }

            var remap = new Dictionary<int, int>(vertices.Length);
            var newVertices = new List<Vector3>(vertices.Length);
            var newNormals = new List<Vector3>(vertices.Length);
            var newUvs = new List<Vector2>(vertices.Length);
            var newTriangles = new int[keptTriangles.Count];

            for (var i = 0; i < keptTriangles.Count; i++)
            {
                var oldIndex = keptTriangles[i];
                int newIndex;
                if (!remap.TryGetValue(oldIndex, out newIndex))
                {
                    newIndex = newVertices.Count;
                    remap.Add(oldIndex, newIndex);
                    newVertices.Add(vertices[oldIndex]);
                    newNormals.Add(normals.Length > oldIndex ? normals[oldIndex] : Vector3.up);
                    newUvs.Add(uvs[oldIndex]);
                }

                newTriangles[i] = newIndex;
            }

            var hairMesh = new Mesh { name = "CebeloHair" };
            // O GLB tem ~700 mil vértices: sem UInt32 os índices estouram em 65535.
            hairMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            hairMesh.SetVertices(newVertices);
            if (newNormals.Count == newVertices.Count) hairMesh.SetNormals(newNormals);
            hairMesh.SetUVs(0, newUvs);
            hairMesh.SetTriangles(newTriangles, 0, true);
            hairMesh.RecalculateBounds();

            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(TargetPath);
            if (existing != null) AssetDatabase.DeleteAsset(TargetPath);
            AssetDatabase.CreateAsset(hairMesh, TargetPath);
            AssetDatabase.SaveAssets();

            Debug.Log("Cabelo extraído: " + newVertices.Count + " vértices, " +
                      (newTriangles.Length / 3) + " triângulos de " + (triangles.Length / 3) +
                      " originais -> " + TargetPath);
        }

        private static Texture2D CopyToReadable(Texture2D source)
        {
            var previous = RenderTexture.active;
            var renderTexture = RenderTexture.GetTemporary(
                source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(source, renderTexture);

            RenderTexture.active = renderTexture;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(renderTexture);
            return copy;
        }

        private static bool IsSkin(Color color)
        {
            var max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            var min = Mathf.Min(color.r, Mathf.Min(color.g, color.b));
            var saturation = max > 0.001f ? (max - min) / max : 0f;
            return saturation < 0.15f && max > 0.55f;
        }

        private static bool IsInsideSkull(Vector3 localPoint)
        {
            var d = localPoint - SkullCenter;
            var nx = d.x / SkullRadius.x;
            var ny = d.y / SkullRadius.y;
            var nz = d.z / SkullRadius.z;
            return nx * nx + ny * ny + nz * nz <= 1f;
        }
    }
}
