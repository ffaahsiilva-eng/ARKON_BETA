using System.Collections;
using UnityEngine;

namespace Arkon
{
    public class PlayerCombat : MonoBehaviour
    {
        public GameObject despertarCircleObj;
        public Light despertarLight;
        public Material lanceMaterial;
        public Material slashMaterial;
        public ArkonHUD hud;

        private ArkonPlayer _player;
        private Animator _animator;
        private InventoryUI _inventory;
        private float _slashCooldown;
        private float _lanceCooldown;

        private const string AttackTrigger = "Attack";
        private const string SwordAttackTrigger = "AttackSword";
        private const string AttackStateTag = "Attack";

        private bool _despertarActive;
        private float _despertarTimer;
        private float _despertarCooldown;
        private const float DespertarDuration = 6.0f;        private const float DespertarMaxCooldown = 9.0f;
        private const float DespertarRadius = 3.2f;

        private void Start()
        {
            _player = GetComponent<ArkonPlayer>();
            _animator = GetComponentInChildren<Animator>(true);
            _inventory = GetComponent<InventoryUI>();
            if (despertarCircleObj != null) despertarCircleObj.SetActive(false);
            if (despertarLight != null) despertarLight.enabled = false;
            if (hud != null) hud.UpdateDespertar(false, 0f, 0f);
        }

        private void Update()
        {
            if (_player == null || _player.IsDead) return;

            _slashCooldown = Mathf.Max(0f, _slashCooldown - Time.deltaTime);
            _lanceCooldown = Mathf.Max(0f, _lanceCooldown - Time.deltaTime);

            if (_despertarActive)
            {
                _despertarTimer -= Time.deltaTime;
                if (despertarCircleObj != null)
                    despertarCircleObj.transform.Rotate(Vector3.up, 22f * Time.deltaTime, Space.World);

                if (_despertarTimer <= 0f)
                {
                    _despertarActive = false;
                    _despertarCooldown = DespertarMaxCooldown;
                    if (despertarCircleObj != null) despertarCircleObj.SetActive(false);
                    if (despertarLight != null) despertarLight.enabled = false;
                }
            }
            else if (_despertarCooldown > 0f)
            {
                _despertarCooldown = Mathf.Max(0f, _despertarCooldown - Time.deltaTime);
            }

            if (hud != null)
                hud.UpdateDespertar(_despertarActive, _despertarTimer, _despertarCooldown);

            if (InventoryUI.BlockingInput) return;

            // DESPERTAR (Q ou R)
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.R))
                TriggerDespertar();

            // Corte Arcano Ciano (Clique Esquerdo ou J)
            if ((Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J)) && _slashCooldown <= 0f)
                TriggerSlash();

            // Lança Prateada (Clique Direito, Espaço ou E)
            if ((Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E)) && _lanceCooldown <= 0f)
                TriggerLance();
        }

        public bool IsInsideDespertar(Vector3 pos)
        {
            if (!_despertarActive || despertarCircleObj == null) return false;
            Vector3 c = despertarCircleObj.transform.position;
            c.y = pos.y;
            return Vector3.Distance(pos, c) <= DespertarRadius;
        }

        private void TriggerDespertar()
        {
            if (_despertarActive || _despertarCooldown > 0f) return;
            _despertarActive = true;
            _despertarTimer = DespertarDuration;

            if (despertarCircleObj != null)
            {
                despertarCircleObj.transform.position = new Vector3(transform.position.x, 0.03f, transform.position.z);
                despertarCircleObj.SetActive(true);
            }
            if (despertarLight != null)
            {
                despertarLight.transform.position = new Vector3(transform.position.x, 1.1f, transform.position.z);
                despertarLight.enabled = true;
            }
        }

        private void TriggerSlash()
        {
            _slashCooldown = 0.34f;
            PlayAttack();
            Vector3 dir = _player.AimDirection;
            float dmg = IsInsideDespertar(transform.position) ? 26f : 20f;

            StartCoroutine(SpawnSlashArc(transform.position + Vector3.up * 0.85f, dir));

            Collider[] hits = Physics.OverlapSphere(transform.position, 2.5f);
            foreach (var col in hits)
            {
                var enemy = col.GetComponent<EnemyAI>();
                if (enemy == null) continue;
                Vector3 toEnemy = enemy.transform.position - transform.position;
                toEnemy.y = 0f;
                if (toEnemy.magnitude < 1.1f || Vector3.Angle(dir, toEnemy.normalized) <= 80f)
                {
                    enemy.TakeDamage(dmg, transform.position, 4f);
                }
            }
        }

        // Golpe conforme o equipamento: uppercut desarmado, corte horizontal com
        // espada. Não reinicia enquanto o golpe anterior está em execução.
        private void PlayAttack()
        {
            if (_animator == null) return;
            if (_animator.GetCurrentAnimatorStateInfo(0).IsTag(AttackStateTag)) return;
            bool armed = _inventory != null && _inventory.IsWeaponEquipped;
            _animator.SetTrigger(armed ? SwordAttackTrigger : AttackTrigger);
        }

        private void TriggerLance()
        {
            if (!_player.TryConsumeEnergy(25f)) return;
            _lanceCooldown = 0.48f;

            Vector3 dir = _player.AimDirection;
            float range = 7.2f;
            float dmg = IsInsideDespertar(transform.position) ? 120f : 86f;

            Vector3 start = transform.position + Vector3.up * 0.95f + dir * 0.5f;
            StartCoroutine(SpawnLanceBeam(start, dir, range));

            RaycastHit[] hits = Physics.SphereCastAll(start, 0.6f, dir, range);
            foreach (var h in hits)
            {
                var enemy = h.collider.GetComponent<EnemyAI>();
                if (enemy != null)
                    enemy.TakeDamage(dmg, transform.position, 5.5f);
            }
        }

        private IEnumerator SpawnLanceBeam(Vector3 start, Vector3 dir, float length)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "SilverLanceVFX";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = start + dir * (length * 0.5f);
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            go.transform.localScale = new Vector3(0.18f, 0.12f, length);

            var rend = go.GetComponent<Renderer>();
            if (lanceMaterial != null) rend.material = lanceMaterial;
            else rend.material.color = Color.white;

            float t = 0.22f;
            while (t > 0f)
            {
                t -= Time.deltaTime;
                float s = Mathf.Clamp01(t / 0.22f);
                go.transform.localScale = new Vector3(0.22f * s, 0.14f * s, length);
                yield return null;
            }
            Destroy(go);
        }

        private IEnumerator SpawnSlashArc(Vector3 center, Vector3 dir)
        {
            var root = new GameObject("CyanSlashVFX");
            root.transform.position = center;
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            // Arco curvo ciano feito de segmentos de malha suaves
            int segs = 9;
            float radius = 1.95f;
            for (int i = 0; i < segs; i++)
            {
                float a = Mathf.Lerp(-75f, 75f, i / (float)(segs - 1)) * Mathf.Deg2Rad;
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(seg.GetComponent<Collider>());
                seg.transform.SetParent(root.transform, false);
                seg.transform.localPosition = new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius);
                seg.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                float taper = 1f - Mathf.Abs((i - (segs - 1) * 0.5f) / (segs * 0.5f)) * 0.65f;
                seg.transform.localScale = new Vector3(0.55f, 0.08f, 0.24f * taper);
                var r = seg.GetComponent<Renderer>();
                if (slashMaterial != null) r.material = slashMaterial;
                else r.material.color = new Color(0.2f, 0.85f, 1f);
            }

            float t = 0.2f;
            while (t > 0f)
            {
                t -= Time.deltaTime;
                float s = Mathf.Clamp01(t / 0.2f);
                root.transform.localScale = new Vector3(1.1f - s * 0.15f, s, 1.1f - s * 0.15f);
                yield return null;
            }
            Destroy(root);
        }
    }
}
