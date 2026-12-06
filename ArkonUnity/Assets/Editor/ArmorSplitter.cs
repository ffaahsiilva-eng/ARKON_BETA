using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arkon.Editor
{
    public static class ArmorSplitter
    {
        private const string ArmorGlbPath = "Assets/Models/ArmorSetInicial.glb";
        private const string OutDir = "Assets/ArmorParts";
        private const string MatOutPath = "Assets/Materials/ArmorSetMat.mat";

        private class Island
        {
            public List<int> triIndices = new List<int>();
            public Bounds bounds;
        }

        [MenuItem("Arkon/Split Armor Set")]
        public static void SplitArmor()
        {
            var armorGo = AssetDatabase.LoadAssetAtPath<GameObject>(ArmorGlbPath);
            if (armorGo == null)
            {
                Debug.LogError("[ArmorSplitter] ArmorSetInicial.glb not found.");
                return;
            }

            var mf = armorGo.GetComponentInChildren<MeshFilter>(true);
            var mr = armorGo.GetComponentInChildren<MeshRenderer>(true);
            if (mf == null || mf.sharedMesh == null)
            {
                Debug.LogError("[ArmorSplitter] Mesh not found in ArmorSetInicial.glb.");
                return;
            }

            if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);

            // Salva cópia do material da armadura
            if (mr != null && mr.sharedMaterial != null)
            {
                var matCopy = new Material(mr.sharedMaterial);
                AssetDatabase.CreateAsset(matCopy, MatOutPath);
            }

            Mesh src = mf.sharedMesh;
            Vector3[] verts = src.vertices;
            Vector3[] norms = src.normals;
            Vector2[] uvs = src.uv;
            int[] tris = src.triangles;
            int vCount = verts.Length;

            // Union-Find por posição quantizada para juntar vértices duplicados de UV seam
            int[] parent = new int[vCount];
            for (int i = 0; i < vCount; i++) parent[i] = i;

            int Find(int x)
            {
                while (parent[x] != x)
                {
                    parent[x] = parent[parent[x]];
                    x = parent[x];
                }
                return x;
            }

            void Union(int a, int b)
            {
                int ra = Find(a);
                int rb = Find(b);
                if (ra != rb) parent[rb] = ra;
            }

            // Mapeia posições quantizadas (0.5mm) para unir vértices colocalizados
            var posMap = new Dictionary<long, int>(vCount);
            for (int i = 0; i < vCount; i++)
            {
                Vector3 p = verts[i];
                long hx = Mathf.RoundToInt(p.x * 2000f) + 50000L;
                long hy = Mathf.RoundToInt(p.y * 2000f) + 50000L;
                long hz = Mathf.RoundToInt(p.z * 2000f) + 50000L;
                long key = (hx << 40) | (hy << 20) | hz;
                if (posMap.TryGetValue(key, out int first))
                    Union(first, i);
                else
                    posMap[key] = i;
            }

            for (int t = 0; t < tris.Length; t += 3)
            {
                Union(tris[t], tris[t + 1]);
                Union(tris[t], tris[t + 2]);
            }

            var islandMap = new Dictionary<int, Island>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int root = Find(tris[t]);
                if (!islandMap.TryGetValue(root, out var isl))
                {
                    isl = new Island();
                    isl.bounds = new Bounds(verts[tris[t]], Vector3.zero);
                    islandMap[root] = isl;
                }
                isl.triIndices.Add(t);
                isl.bounds.Encapsulate(verts[tris[t]]);
                isl.bounds.Encapsulate(verts[tris[t + 1]]);
                isl.bounds.Encapsulate(verts[tris[t + 2]]);
            }

            var major = new List<Island>();
            foreach (var kv in islandMap)
            {
                if (kv.Value.triIndices.Count >= 500)
                    major.Add(kv.Value);
            }
            major.Sort((a, b) => b.triIndices.Count.CompareTo(a.triIndices.Count));

            Debug.Log($"[ArmorSplitter] Found {major.Count} major islands:");
            for (int i = 0; i < major.Count; i++)
            {
                var isl = major[i];
                Debug.Log($"  Island #{i}: tris={isl.triIndices.Count} center={isl.bounds.center.ToString("F3")} size={isl.bounds.size.ToString("F3")}");
            }

            // Classificação pelas coordenadas reais da prancha (Y = altura, Z = esquerda/direita)
            // Câmera olhou -X: tela-topo=+Y, tela-baixo=-Y, tela-esq=-Z, tela-dir=+Z
            Island helmet = null;
            Island chest = null;
            Island thighs = null;
            var boots = new List<Island>();
            var gloves = new List<Island>();

            foreach (var isl in major)
            {
                Vector3 c = isl.bounds.center;
                // Capacete: topo-direita (Y > 0.14, Z > 0.18)
                if (c.y > 0.14f && c.z > 0.18f)
                {
                    if (helmet == null || isl.triIndices.Count > helmet.triIndices.Count) helmet = isl;
                }
                // Peitoral: centro (|Z| < 0.06, Y > -0.05 && Y < 0.18)
                else if (Mathf.Abs(c.z) < 0.06f && c.y > -0.05f && c.y < 0.18f)
                {
                    if (chest == null || isl.triIndices.Count > chest.triIndices.Count) chest = isl;
                }
                // Coxas / Calça armada: baixo-direita (Y < -0.10, Z > 0.12)
                else if (c.y < -0.10f && c.z > 0.12f)
                {
                    if (thighs == null || isl.triIndices.Count > thighs.triIndices.Count) thighs = isl;
                }
                // Botas: baixo-esquerda (Y < -0.10, Z < -0.05 && Z > -0.32)
                else if (c.y < -0.10f && c.z < -0.04f && c.z > -0.32f)
                {
                    boots.Add(isl);
                }
                // Luvas: par direito (Z ~ +0.29, Y entre -0.08 e +0.16) e par esquerdo (Z ~ -0.12, Y entre -0.08 e +0.16)
                else if (c.y >= -0.08f && c.y <= 0.16f && ((c.z > 0.23f && c.z < 0.34f) || (c.z > -0.18f && c.z < -0.07f)))
                {
                    gloves.Add(isl);
                }
            }

            if (helmet != null) SaveIslandMesh(helmet, verts, norms, uvs, tris, "Capacete");
            if (chest != null) SaveIslandMesh(chest, verts, norms, uvs, tris, "Peitoral");

            if (thighs != null)
            {
                float splitZ = thighs.bounds.center.z;
                SaveIslandHalf(thighs, verts, norms, uvs, tris, splitZ, true, "Coxa_L");
                SaveIslandHalf(thighs, verts, norms, uvs, tris, splitZ, false, "Coxa_R");
            }

            boots.Sort((a, b) => a.bounds.center.z.CompareTo(b.bounds.center.z));
            if (boots.Count >= 2)
            {
                SaveIslandMesh(boots[0], verts, norms, uvs, tris, "Bota_L");
                SaveIslandMesh(boots[boots.Count - 1], verts, norms, uvs, tris, "Bota_R");
            }
            else if (boots.Count == 1)
            {
                float sz = boots[0].bounds.center.z;
                SaveIslandHalf(boots[0], verts, norms, uvs, tris, sz, true, "Bota_L");
                SaveIslandHalf(boots[0], verts, norms, uvs, tris, sz, false, "Bota_R");
            }

            // Agrupa ilhas de luvas por lado (esquerda Z < 0, direita Z > 0)
            var leftGloveTris = new List<int>();
            var rightGloveTris = new List<int>();
            Bounds leftGloveB = new Bounds(), rightGloveB = new Bounds();
            bool hasLG = false, hasRG = false;
            foreach (var g in gloves)
            {
                if (g.bounds.center.z < 0f)
                {
                    leftGloveTris.AddRange(g.triIndices);
                    if (!hasLG) { leftGloveB = g.bounds; hasLG = true; } else leftGloveB.Encapsulate(g.bounds);
                }
                else
                {
                    rightGloveTris.AddRange(g.triIndices);
                    if (!hasRG) { rightGloveB = g.bounds; hasRG = true; } else rightGloveB.Encapsulate(g.bounds);
                }
            }
            if (leftGloveTris.Count > 0) BuildAndSaveMesh(leftGloveTris, leftGloveB.center, verts, norms, uvs, tris, "Luva_L");
            if (rightGloveTris.Count > 0) BuildAndSaveMesh(rightGloveTris, rightGloveB.center, verts, norms, uvs, tris, "Luva_R");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArmorSplitter] Armor split complete!");
        }

        private static void SaveIslandMesh(Island isl, Vector3[] srcV, Vector3[] srcN, Vector2[] srcUV, int[] srcT, string name)
        {
            BuildAndSaveMesh(isl.triIndices, isl.bounds.center, srcV, srcN, srcUV, srcT, name);
        }

        private static void SaveIslandHalf(Island isl, Vector3[] srcV, Vector3[] srcN, Vector2[] srcUV, int[] srcT, float splitZ, bool leftSide, string name)
        {
            var filtered = new List<int>(isl.triIndices.Count / 2);
            Bounds b = new Bounds();
            bool hasB = false;
            foreach (int t in isl.triIndices)
            {
                float cz = (srcV[srcT[t]].z + srcV[srcT[t + 1]].z + srcV[srcT[t + 2]].z) / 3f;
                if ((leftSide && cz <= splitZ) || (!leftSide && cz > splitZ))
                {
                    filtered.Add(t);
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 p = srcV[srcT[t + k]];
                        if (!hasB) { b = new Bounds(p, Vector3.zero); hasB = true; }
                        else b.Encapsulate(p);
                    }
                }
            }
            if (filtered.Count > 0)
                BuildAndSaveMesh(filtered, b.center, srcV, srcN, srcUV, srcT, name);
        }

        private static void BuildAndSaveMesh(List<int> triStarts, Vector3 pivotCenter, Vector3[] srcV, Vector3[] srcN, Vector2[] srcUV, int[] srcT, string name)
        {
            var remap = new Dictionary<int, int>(triStarts.Count);
            var outV = new List<Vector3>();
            var outN = new List<Vector3>();
            var outUV = new List<Vector2>();
            var outT = new List<int>(triStarts.Count * 3);

            bool hasN = srcN != null && srcN.Length == srcV.Length;
            bool hasUV = srcUV != null && srcUV.Length == srcV.Length;

            foreach (int t in triStarts)
            {
                for (int k = 0; k < 3; k++)
                {
                    int oldIdx = srcT[t + k];
                    if (!remap.TryGetValue(oldIdx, out int newIdx))
                    {
                        newIdx = outV.Count;
                        remap[oldIdx] = newIdx;
                        // Rotaciona -90° em Y para frente da peça apontar +Z (alinhado ao personagem)
                        Vector3 local = srcV[oldIdx] - pivotCenter;
                        outV.Add(new Vector3(local.z, local.y, -local.x));
                        if (hasN)
                        {
                            Vector3 n = srcN[oldIdx];
                            outN.Add(new Vector3(n.z, n.y, -n.x));
                        }
                        if (hasUV) outUV.Add(srcUV[oldIdx]);
                    }
                    outT.Add(newIdx);
                }
            }

            var mesh = new Mesh { name = name };
            if (outV.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(outV);
            if (hasN) mesh.SetNormals(outN);
            if (hasUV) mesh.SetUVs(0, outUV);
            mesh.SetTriangles(outT, 0);
            mesh.RecalculateBounds();

            AssetDatabase.CreateAsset(mesh, $"{OutDir}/{name}.asset");
            Debug.Log($"[ArmorSplitter] Saved {name}.asset (verts={outV.Count}, tris={outT.Count / 3}, size={mesh.bounds.size.ToString("F3")})");
        }
    }
}
