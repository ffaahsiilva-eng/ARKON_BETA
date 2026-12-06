using UnityEngine;

namespace Arkon
{
    public enum EnemyKind { Ghoul, Chimera, Imp }

    public class EnemyAI : MonoBehaviour
    {
        public EnemyKind kind = EnemyKind.Ghoul;
        public float maxHp = 60f;
        public float hp = 60f;
        public float moveSpeed = 2.6f;
        public float damage = 12f;
        public float aggroRange = 5.2f;
        public float attackRange = 1.45f;

        public Transform visualRoot;
        public Transform hpBarFill;
        public GameObject hpBarRoot;
        public GameObject alertIcon;

        private ArkonPlayer _player;
        private CharacterController _cc;
        private Camera _cam;
        private Animator _animator;
        private Renderer[] _renderers;
        private Color[] _origColors;
        private Color[] _origEmission;

        private bool _aggro;
        private float _attackCooldown = 0.8f;
        private float _hitFlashTimer;
        private float _alertTimer;
        private Vector3 _knockbackVel;

        private void Start()
        {
            _player = Object.FindAnyObjectByType<ArkonPlayer>();
            _cc = GetComponent<CharacterController>();
            _cam = Camera.main;

            if (visualRoot != null)
            {
                _animator = visualRoot.GetComponentInChildren<Animator>(true);
                _renderers = visualRoot.GetComponentsInChildren<Renderer>();
                _origColors = new Color[_renderers.Length];
                _origEmission = new Color[_renderers.Length];
                for (int i = 0; i < _renderers.Length; i++)
                {
                    var mat = _renderers[i].material;
                    if (mat.HasProperty("_Color")) _origColors[i] = mat.color;
                    if (mat.HasProperty("_Emission")) _origEmission[i] = mat.GetColor("_Emission");
                }
            }
            if (alertIcon != null) alertIcon.SetActive(false);
            if (hpBarRoot != null) hpBarRoot.SetActive(false);
        }

        private void Update()
        {
            if (_player == null || _player.IsDead) return;

            _attackCooldown = Mathf.Max(0f, _attackCooldown - Time.deltaTime);

            if (_alertTimer > 0f)
            {
                _alertTimer -= Time.deltaTime;
                if (_alertTimer <= 0f && alertIcon != null) alertIcon.SetActive(false);
            }

            if (_cam != null)
            {
                if (hpBarRoot != null) hpBarRoot.transform.rotation = _cam.transform.rotation;
                if (alertIcon != null) alertIcon.transform.rotation = _cam.transform.rotation;
            }

            UpdateHitFlash();

            Vector3 toPlayer = _player.transform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            if (!_aggro && dist <= aggroRange)
            {
                _aggro = true;
                _alertTimer = 1.1f;
                if (alertIcon != null) alertIcon.SetActive(true);
                if (hpBarRoot != null) hpBarRoot.SetActive(true);
            }

            Vector3 move = _knockbackVel;
            _knockbackVel = Vector3.Lerp(_knockbackVel, Vector3.zero, 1f - Mathf.Exp(-10f * Time.deltaTime));

            bool walking = false;
            bool attacked = false;

            if (_aggro)
            {
                Vector3 dir = dist > 0.01f ? toPlayer / dist : Vector3.forward;
                if (visualRoot != null)
                    visualRoot.rotation = Quaternion.LookRotation(dir, Vector3.up);

                if (dist > attackRange)
                {
                    move += dir * moveSpeed;
                    walking = true;
                }
                else if (_attackCooldown <= 0f)
                {
                    _attackCooldown = 1.15f;
                    if (_animator != null)
                    {
                        _animator.speed = 1f;
                        _animator.SetTrigger("Attack");
                        attacked = true;
                    }
                    _player.TakeDamage(damage);
                }
            }

            UpdateAnimation(walking, attacked);

            move.y = -4f;
            if (_cc != null) _cc.Move(move * Time.deltaTime);
        }

        public void TakeDamage(float amount, Vector3 sourcePos, float knockback)
        {
            hp -= amount;
            _aggro = true;
            _hitFlashTimer = 0.14f;
            if (hpBarRoot != null) hpBarRoot.SetActive(true);

            Vector3 kb = transform.position - sourcePos;
            kb.y = 0f;
            if (kb.sqrMagnitude > 0.001f)
                _knockbackVel = kb.normalized * knockback;

            Color numColor = amount >= 100f ? new Color(1f, 0.96f, 0.7f) : Color.white;
            FloatingText.Spawn(transform.position + Vector3.up * 2.0f, Mathf.RoundToInt(amount).ToString(), numColor, 44);

            if (hpBarFill != null)
            {
                float pct = Mathf.Clamp01(hp / maxHp);
                hpBarFill.localScale = new Vector3(pct, 1f, 1f);
                hpBarFill.localPosition = new Vector3((pct - 1f) * 0.5f, 0f, -0.01f);
            }

            if (hp <= 0f)
                Destroy(gameObject);
        }

        private void UpdateAnimation(bool walking, bool attacking)
        {
            if (_animator == null) return;

            _animator.SetFloat("Speed", walking ? 1f : 0f);
            if (attacking) return;
            // O clipe de andar tem passo fixo; acerta a cadência pela velocidade do monstro.
            _animator.speed = walking ? Mathf.Clamp(moveSpeed / 2.2f, 0.75f, 1.5f) : 1f;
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
                        r.material.color = Color.white;
                    // O material toon não muda com _Color: o flash vem da emissão.
                    if (r.material.HasProperty("_Emission"))
                        r.material.SetColor("_Emission", new Color(0.55f, 0.5f, 0.45f, 1f));
                }
            }
            else
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    var mat = _renderers[i].material;
                    if (mat.HasProperty("_Color")) mat.color = _origColors[i];
                    if (mat.HasProperty("_Emission")) mat.SetColor("_Emission", _origEmission[i]);
                }
            }
        }
    }
}
