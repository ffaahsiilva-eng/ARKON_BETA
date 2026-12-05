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
        private Renderer[] _renderers;
        private Color[] _origColors;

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
                _renderers = visualRoot.GetComponentsInChildren<Renderer>();
                _origColors = new Color[_renderers.Length];
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i].material.HasProperty("_Color"))
                        _origColors[i] = _renderers[i].material.color;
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

            if (_aggro)
            {
                Vector3 dir = dist > 0.01f ? toPlayer / dist : Vector3.forward;
                if (visualRoot != null)
                    visualRoot.rotation = Quaternion.LookRotation(dir, Vector3.up);

                if (dist > attackRange)
                {
                    move += dir * moveSpeed;
                    if (visualRoot != null)
                    {
                        float bob = Mathf.Abs(Mathf.Sin(Time.time * 10f + transform.position.x)) * 0.05f;
                        visualRoot.localPosition = new Vector3(0f, bob, 0f);
                    }
                }
                else if (_attackCooldown <= 0f)
                {
                    _attackCooldown = 1.15f;
                    _player.TakeDamage(damage);
                }
            }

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
