using System.Collections.Generic;
using UnityEngine;

namespace Arkon
{
    public enum ArmorSlot
    {
        Capacete,
        Peitoral,
        Coxas,
        Botas,
        Luvas
    }

    public class ArmorEquipment : MonoBehaviour
    {
        [Header("Material da Armadura")]
        public Material armorMaterial;

        [Header("Malhas Separadas")]
        public Mesh capaceteMesh;
        public Mesh peitoralMesh;
        public Mesh coxaLMesh;
        public Mesh coxaRMesh;
        public Mesh botaLMesh;
        public Mesh botaRMesh;
        public Mesh luvaLMesh;
        public Mesh luvaRMesh;

        private readonly Dictionary<ArmorSlot, List<GameObject>> _spawned = new Dictionary<ArmorSlot, List<GameObject>>();
        private readonly Dictionary<ArmorSlot, bool> _equipped = new Dictionary<ArmorSlot, bool>();
        private Animator _anim;
        private GameObject _hairPivot;

        // Ocultação dinâmica das partes do corpo sob a armadura equipada
        private SkinnedMeshRenderer _bodySmr;
        private Mesh _runtimeBodyMesh;
        private int[] _origTris;
        private BoneWeight[] _boneWeights;
        private ArmorSlot?[] _boneToSlot;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_anim == null) _anim = GetComponentInChildren<Animator>(true);
            if (_hairPivot == null)
            {
                var hair = GetComponentInChildren<HairWindPhysics>(true);
                if (hair != null) _hairPivot = hair.gameObject;
            }
            if (_spawned.Count == 0)
            {
                foreach (ArmorSlot slot in System.Enum.GetValues(typeof(ArmorSlot)))
                {
                    _spawned[slot] = new List<GameObject>();
                    _equipped[slot] = false;
                }
            }
            if (_bodySmr == null && Application.isPlaying)
                InitBodyMask();
        }

        private void InitBodyMask()
        {
            _bodySmr = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (_bodySmr == null || _bodySmr.sharedMesh == null || !_bodySmr.sharedMesh.isReadable) return;

            _runtimeBodyMesh = Instantiate(_bodySmr.sharedMesh);
            _runtimeBodyMesh.name = _bodySmr.sharedMesh.name + "_Masked";
            _origTris = _runtimeBodyMesh.triangles;
            _boneWeights = _runtimeBodyMesh.boneWeights;
            _bodySmr.sharedMesh = _runtimeBodyMesh;

            var bones = _bodySmr.bones;
            _boneToSlot = new ArmorSlot?[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                string n = bones[i].name;
                if (n.Contains("Head")) _boneToSlot[i] = ArmorSlot.Capacete;
                else if (n.Contains("Spine")) _boneToSlot[i] = ArmorSlot.Peitoral;
                else if (n.Contains("Hips") || n.Contains("UpLeg")) _boneToSlot[i] = ArmorSlot.Coxas;
                else if (n.Contains("Foot") || n.Contains("Toe")) _boneToSlot[i] = ArmorSlot.Botas;
                else if (n.Contains("ForeArm") || n.Contains("Hand")) _boneToSlot[i] = ArmorSlot.Luvas;
            }
        }

        private void RebuildBodyVisibility()
        {
            if (!Application.isPlaying || _runtimeBodyMesh == null || _origTris == null || _boneToSlot == null) return;

            var filtered = new List<int>(_origTris.Length);
            for (int t = 0; t < _origTris.Length; t += 3)
            {
                int i0 = _origTris[t];
                int i1 = _origTris[t + 1];
                int i2 = _origTris[t + 2];

                if (IsVertexHidden(i0) || IsVertexHidden(i1) || IsVertexHidden(i2))
                    continue;

                filtered.Add(i0);
                filtered.Add(i1);
                filtered.Add(i2);
            }
            _runtimeBodyMesh.SetTriangles(filtered, 0);
        }

        private bool IsVertexHidden(int vertIdx)
        {
            if (vertIdx < 0 || vertIdx >= _boneWeights.Length) return false;
            int bIdx = _boneWeights[vertIdx].boneIndex0;
            if (bIdx < 0 || bIdx >= _boneToSlot.Length) return false;
            ArmorSlot? slot = _boneToSlot[bIdx];
            return slot.HasValue && IsEquipped(slot.Value);
        }

        public bool IsEquipped(ArmorSlot slot) => _equipped.TryGetValue(slot, out bool v) && v;

        public void ToggleSlot(ArmorSlot slot)
        {
            if (IsEquipped(slot)) Unequip(slot);
            else Equip(slot);
        }

        public void EquipAll()
        {
            foreach (ArmorSlot slot in System.Enum.GetValues(typeof(ArmorSlot)))
                Equip(slot);
        }

        public void UnequipAll()
        {
            foreach (ArmorSlot slot in System.Enum.GetValues(typeof(ArmorSlot)))
                Unequip(slot);
        }

        public void Equip(ArmorSlot slot)
        {
            EnsureInitialized();
            if (IsEquipped(slot)) return;
            if (_anim == null || !_anim.isHuman) return;

            var list = _spawned[slot];
            switch (slot)
            {
                case ArmorSlot.Capacete:
                    // (0, -90, 0) coloca o visor na frente do rosto e tamanho natural
                    AttachPiece(list, "Equip_Capacete", capaceteMesh, HumanBodyBones.Head, new Vector3(-0.015f, 0.068f, 0f), new Vector3(0f, -90f, 0f), 0.28f, Vector3.one);
                    if (_hairPivot != null) _hairPivot.SetActive(false);
                    break;

                case ArmorSlot.Peitoral:
                    AttachPiece(list, "Equip_Peitoral", peitoralMesh, HumanBodyBones.Chest, new Vector3(-0.015f, 0.025f, 0f), new Vector3(0f, 90f, 0f), 0.45f, new Vector3(1.02f, 1.0f, 1.02f));
                    break;

                case ArmorSlot.Coxas:
                    AttachPiece(list, "Equip_Coxa_L", coxaLMesh, HumanBodyBones.LeftUpperLeg, new Vector3(-0.01f, 0.12f, 0f), new Vector3(0f, -90f, 180f), 0.40f, new Vector3(1.05f, 1.0f, 1.05f));
                    AttachPiece(list, "Equip_Coxa_R", coxaRMesh, HumanBodyBones.RightUpperLeg, new Vector3(-0.01f, 0.12f, 0f), new Vector3(0f, -90f, 180f), 0.40f, new Vector3(1.05f, 1.0f, 1.05f));
                    break;

                case ArmorSlot.Botas:
                    AttachPiece(list, "Equip_Bota_L", botaLMesh, HumanBodyBones.LeftLowerLeg, new Vector3(-0.03f, 0.24f, 0f), new Vector3(0f, -90f, 180f), 0.40f, new Vector3(1.02f, 1.0f, 1.05f));
                    AttachPiece(list, "Equip_Bota_R", botaRMesh, HumanBodyBones.RightLowerLeg, new Vector3(-0.03f, 0.24f, 0f), new Vector3(0f, -90f, 180f), 0.40f, new Vector3(1.02f, 1.0f, 1.05f));
                    break;

                case ArmorSlot.Luvas:
                    AttachPiece(list, "Equip_Luva_L", luvaLMesh, HumanBodyBones.LeftLowerArm, new Vector3(0f, 0.145f, 0f), new Vector3(0f, -90f, 180f), 0.29f, new Vector3(1.02f, 1.0f, 1.02f));
                    AttachPiece(list, "Equip_Luva_R", luvaRMesh, HumanBodyBones.RightLowerArm, new Vector3(0f, 0.145f, 0f), new Vector3(0f, 0f, 180f), 0.29f, new Vector3(1.02f, 1.0f, 1.02f));
                    break;
            }

            _equipped[slot] = true;
            RebuildBodyVisibility();
        }

        public void Unequip(ArmorSlot slot)
        {
            EnsureInitialized();
            if (!IsEquipped(slot)) return;
            var list = _spawned[slot];
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null)
                {
                    if (Application.isPlaying) Destroy(list[i]);
                    else DestroyImmediate(list[i]);
                }
            }
            list.Clear();
            _equipped[slot] = false;

            if (slot == ArmorSlot.Capacete && _hairPivot != null)
                _hairPivot.SetActive(true);

            RebuildBodyVisibility();
        }

        private void AttachPiece(List<GameObject> list, string goName, Mesh mesh, HumanBodyBones bone, Vector3 localOffset, Vector3 localEuler, float targetWorldHeight, Vector3 proportionScale)
        {
            if (mesh == null) return;
            Transform boneT = _anim.GetBoneTransform(bone);
            if (boneT == null) return;

            var go = new GameObject(goName);
            go.transform.SetParent(boneT, false);
            go.transform.localPosition = localOffset;
            go.transform.localRotation = Quaternion.Euler(localEuler);

            float boneScale = Mathf.Max(0.01f, boneT.lossyScale.y);
            float meshHeight = Mathf.Max(0.01f, mesh.bounds.size.y);
            float s = (targetWorldHeight / meshHeight) / boneScale;
            go.transform.localScale = proportionScale * s;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (armorMaterial != null) mr.sharedMaterial = armorMaterial;

            list.Add(go);
        }
    }
}
