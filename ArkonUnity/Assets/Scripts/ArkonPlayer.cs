using UnityEngine;

namespace Arkon
{
    [RequireComponent(typeof(CharacterController))]
    public class ArkonPlayer : MonoBehaviour
    {
        public float moveSpeed = 4.5f;
        public float maxHp = 90f;
        public float hp = 90f;
        public float maxEnergy = 100f;
        public float energy = 100f;

        public Transform visualRoot;
        public ArkonHUD hud;

        private CharacterController _cc;
        private Camera _cam;
        private Renderer[] _renderers;
        private Color[] _origColors;
        private float _hitFlashTimer;
        private float _dashTimer;
        private float _dashCooldown;
        private Vector3 _dashDir;
        private bool _dead;

        public Vector3 AimDirection { get; private set; } = Vector3.forward;
        public bool IsDead => _dead;
        /// Velocidade horizontal real do CharacterController (m/s), usada pela animação.
        public float PlanarSpeed { get; private set; }

        private void Start()
        {
            _cc = GetComponent<CharacterController>();
            _cam = Camera.main;
            if (visualRoot != null)
            {
                _renderers = visualRoot.GetComponentsInChildren<Renderer>();
                _origColors = new Color[_renderers.Length];
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i].material.HasProperty("_Color"))
                        _origColors[i] = _renderers[i].material.color;
                }
            }
            if (hud != null) hud.UpdateBars(energy, maxEnergy, hp, maxHp);
        }

        private void Update()
        {
            if (_dead)
            {
                if (Input.GetKeyDown(KeyCode.R) && hud != null)
                    hud.RestartScene();
                return;
            }

            UpdateMovement();
            UpdateHitFlash();

            // Regeneração suave de energia
            var combat = GetComponent<PlayerCombat>();
            float regen = (combat != null && combat.IsInsideDespertar(transform.position)) ? 9f : 4.5f;
            if (energy < maxEnergy)
            {
                energy = Mathf.Min(maxEnergy, energy + regen * Time.deltaTime);
            }

            if (hud != null)
                hud.UpdateBars(energy, maxEnergy, hp, maxHp);
        }

        private void UpdateMovement()
        {
            _dashCooldown = Mathf.Max(0f, _dashCooldown - Time.deltaTime);

            // Inventário aberto: segura o personagem no lugar, só aplica gravidade.
            if (InventoryUI.BlockingInput)
            {
                if (_cc != null) _cc.Move(new Vector3(0f, -4f, 0f) * Time.deltaTime);
                PlanarSpeed = 0f;
                return;
            }

            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            Vector3 inputDir = Vector3.zero;
            if ((Mathf.Abs(h) > 0.01f || Mathf.Abs(v) > 0.01f) && _cam != null)
            {
                // Alinhado à câmera isométrica (45°)
                Vector3 camFwd = Vector3.ProjectOnPlane(_cam.transform.forward, Vector3.up).normalized;
                Vector3 camRight = Vector3.ProjectOnPlane(_cam.transform.right, Vector3.up).normalized;
                inputDir = (camFwd * v + camRight * h).normalized;
            }

            if (Input.GetKeyDown(KeyCode.LeftShift) && _dashCooldown <= 0f)
            {
                _dashTimer = 0.14f;
                _dashCooldown = 0.85f;
                _dashDir = inputDir.sqrMagnitude > 0.001f ? inputDir : AimDirection;
            }

            Vector3 move = Vector3.zero;
            if (_dashTimer > 0f)
            {
                _dashTimer -= Time.deltaTime;
                move = _dashDir * 13f;
                AimDirection = _dashDir;
            }
            else if (inputDir.sqrMagnitude > 0.001f)
            {
                move = inputDir * moveSpeed;
                AimDirection = inputDir;
            }

            // Personagem sempre gira suavemente para a direção do movimento no teclado (nunca anda de costas)
            if (visualRoot != null && AimDirection.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(AimDirection, Vector3.up);
                visualRoot.rotation = Quaternion.Slerp(visualRoot.rotation, targetRot, 14f * Time.deltaTime);
            }

            move.y = -4f;
            _cc.Move(move * Time.deltaTime);

            Vector3 planarVelocity = _cc.velocity;
            planarVelocity.y = 0f;
            PlanarSpeed = planarVelocity.magnitude;
        }

        public bool TryConsumeEnergy(float amount)
        {
            if (energy < amount) return false;
            energy = Mathf.Max(0f, energy - amount);
            if (hud != null) hud.UpdateBars(energy, maxEnergy, hp, maxHp);
            return true;
        }

        public void Heal(float amount)
        {
            hp = Mathf.Min(maxHp, hp + Mathf.Max(0f, amount));
            if (hud != null) hud.UpdateBars(energy, maxEnergy, hp, maxHp);
        }

        public void RestoreEnergy(float amount)
        {
            energy = Mathf.Min(maxEnergy, energy + Mathf.Max(0f, amount));
            if (hud != null) hud.UpdateBars(energy, maxEnergy, hp, maxHp);
        }

        public void TakeDamage(float amount)
        {
            if (_dead) return;
            hp = Mathf.Max(0f, hp - amount);
            _hitFlashTimer = 0.16f;
            FloatingText.Spawn(transform.position + Vector3.up * 2.1f, $"-{Mathf.RoundToInt(amount)}", new Color(1f, 0.42f, 0.42f), 40);

            if (hud != null) hud.UpdateBars(energy, maxEnergy, hp, maxHp);

            if (hp <= 0f)
            {
                _dead = true;
                if (hud != null) hud.ShowGameOver();
            }
        }

        private void UpdateHitFlash()
        {
            if (_renderers == null) return;
            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= Time.deltaTime;
                foreach (var r in _renderers)
                {
                    if (r.material.HasProperty("_Color"))
                        r.material.color = new Color(1f, 0.5f, 0.5f);
                }
            }
            else
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i].material.HasProperty("_Color"))
                        _renderers[i].material.color = _origColors[i];
                }
            }
        }
    }
}
