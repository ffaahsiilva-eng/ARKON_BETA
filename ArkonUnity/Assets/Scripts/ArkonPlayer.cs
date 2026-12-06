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
        public PlayerAnimator animator;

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

            UpdateAim();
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

        private void UpdateAim()
        {
            if (_cam == null) return;
            Ray ray = _cam.ScreenPointToRay(Input.mousePosition);
            Plane ground = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
            if (ground.Raycast(ray, out float enter))
            {
                Vector3 hit = ray.GetPoint(enter);
                Vector3 dir = hit - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    AimDirection = dir.normalized;
                    if (visualRoot != null)
                        visualRoot.rotation = Quaternion.LookRotation(AimDirection, Vector3.up);
                }
            }
        }

        private void UpdateMovement()
        {
            _dashCooldown = Mathf.Max(0f, _dashCooldown - Time.deltaTime);

            if (Input.GetKeyDown(KeyCode.LeftShift) && _dashCooldown <= 0f)
            {
                _dashTimer = 0.14f;
                _dashCooldown = 0.85f;
                _dashDir = AimDirection;
                if (animator != null) animator.TriggerSlide();
            }

            Vector3 move = Vector3.zero;
            if (_dashTimer > 0f)
            {
                _dashTimer -= Time.deltaTime;
                move = _dashDir * 13f;
            }
            else
            {
                float h = Input.GetAxisRaw("Horizontal");
                float v = Input.GetAxisRaw("Vertical");
                if (Mathf.Abs(h) > 0.01f || Mathf.Abs(v) > 0.01f)
                {
                    // Alinhado à câmera isométrica (45°)
                    Vector3 camFwd = Vector3.ProjectOnPlane(_cam.transform.forward, Vector3.up).normalized;
                    Vector3 camRight = Vector3.ProjectOnPlane(_cam.transform.right, Vector3.up).normalized;
                    Vector3 dir = (camFwd * v + camRight * h).normalized;
                    move = dir * moveSpeed;

                    if (visualRoot != null)
                    {
                        float bob = Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.06f;
                        visualRoot.localPosition = new Vector3(0f, bob, 0f);
                    }
                }
                else if (visualRoot != null)
                {
                    visualRoot.localPosition = Vector3.zero;
                }
            }

            move.y = -4f;
            _cc.Move(move * Time.deltaTime);
        }

        public bool TryConsumeEnergy(float amount)
        {
            if (energy < amount) return false;
            energy = Mathf.Max(0f, energy - amount);
            if (hud != null) hud.UpdateBars(energy, maxEnergy, hp, maxHp);
            return true;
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
