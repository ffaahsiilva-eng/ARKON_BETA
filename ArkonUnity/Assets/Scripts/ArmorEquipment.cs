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

        private void Awake()
        {
            _anim = GetComponentInChildren<Animator>(true);
            var hair = GetComponentInChildren<HairWindPhysics>(true);
            if (hair != null) _hairPivot = hair.gameObject;

            foreach (ArmorSlot slot in System.Enum.GetValues(typeof(ArmorSlot)))
            {
                _spawned[slot] = new List<GameObject>();
                _equipped[slot] = false;
            }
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
            if (IsEquipped(slot)) return;
            if (_anim == null) _anim = GetComponentInChildren<Animator>(true);
            if (_anim == null || !_anim.isHuman) return;

            var list = _spawned[slot];
            switch (slot)
            {
                case ArmorSlot.Capacete:
                    AttachPiece(list, "Equip_Capacete", capaceteMesh, HumanBodyBones.Head, new Vector3(0f, 0.065f, 0.005f), Vector3.zero, 0.34f);
                    if (_hairPivot != null) _hairPivot.SetActive(false);
                    break;

                case ArmorSlot.Peitoral:
                    AttachPiece(list, "Equip_Peitoral", peitoralMesh, HumanBodyBones.Chest, new Vector3(0f, -0.02f, 0.01f), Vector3.zero, 0.48f);
                    break;

                case ArmorSlot.Coxas:
                    AttachPiece(list, "Equip_Coxa_L", coxaLMesh, HumanBodyBones.LeftUpperLeg, new Vector3(0f, -0.11f, 0f), Vector3.zero, 0.42f);
                    AttachPiece(list, "Equip_Coxa_R", coxaRMesh, HumanBodyBones.RightUpperLeg, new Vector3(0f, -0.11f, 0f), Vector3.zero, 0.42f);
                    break;

                case ArmorSlot.Botas:
                    AttachPiece(list, "Equip_Bota_L", botaLMesh, HumanBodyBones.LeftLowerLeg, new Vector3(0f, -0.16f, 0.02f), Vector3.zero, 0.40f);
                    AttachPiece(list, "Equip_Bota_R", botaRMesh, HumanBodyBones.RightLowerLeg, new Vector3(0f, -0.16f, 0.02f), Vector3.zero, 0.40f);
                    break;

                case ArmorSlot.Luvas:
                    AttachPiece(list, "Equip_Luva_L", luvaLMesh, HumanBodyBones.LeftLowerArm, new Vector3(0f, -0.11f, 0f), new Vector3(0f, 0f, 90f), 0.34f);
                    AttachPiece(list, "Equip_Luva_R", luvaRMesh, HumanBodyBones.RightLowerArm, new Vector3(0f, -0.11f, 0f), new Vector3(0f, 0f, -90f), 0.34f);
                    break;
            }

            _equipped[slot] = true;
        }

        public void Unequip(ArmorSlot slot)
        {
            if (!IsEquipped(slot)) return;
            var list = _spawned[slot];
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null) Destroy(list[i]);
            }
            list.Clear();
            _equipped[slot] = false;

            if (slot == ArmorSlot.Capacete && _hairPivot != null)
                _hairPivot.SetActive(true);
        }

        private void AttachPiece(List<GameObject> list, string goName, Mesh mesh, HumanBodyBones bone, Vector3 localOffset, Vector3 localEuler, float targetWorldHeight)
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
            go.transform.localScale = Vector3.one * s;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (armorMaterial != null) mr.sharedMaterial = armorMaterial;

            list.Add(go);
        }
    }
}
