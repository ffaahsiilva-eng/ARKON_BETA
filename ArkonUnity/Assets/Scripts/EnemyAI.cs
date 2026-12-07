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

        private bool _aggro;
        private float _attackCooldown = 0.8f;
        private float _alertTimer;
        private Vector3 _knockbackVel;
        private Vector3 _hpFillScale = new Vector3(1f, 0.085f, 1f);

        // Ronda: o monstro caminha entre pontos até o jogador entrar no raio de agressão.
        public Vector3[] patrolPoints;
        public float patrolSpeed = 1.15f;
        public float patrolWait = 1.4f;
        private int _patrolIndex;
        private float _patrolWaitTimer;
        private float _patrolStuckTimer;
        private Vector3 _patrolLastPos;
        private float _walkSpeed = 2.2f;

        private void Start()
        {
            _player = Object.FindAnyObjectByType<ArkonPlayer>();
            _cc = GetComponent<CharacterController>();
            _cam = Camera.main;

            if (visualRoot != null)
            {
                _animator = visualRoot.GetComponentInChildren<Animator>(true);
            }
            if (alertIcon != null) alertIcon.SetActive(false);
            if (hpBarRoot != null) hpBarRoot.SetActive(false);
            if (hpBarFill != null) _hpFillScale = hpBarFill.localScale;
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

            Vector3 toPlayer = _player.transform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            if (!_aggro && dist <= aggroRange)
            {
                _aggro = true;
                _alertTimer = 1.1f;
                _patrolWaitTimer = 0f;
                if (alertIcon != null) alertIcon.SetActive(true);
                if (hpBarRoot != null) hpBarRoot.SetActive(true);
            }
            else if (_aggro && dist > aggroRange * 2.1f)
            {
                // Perdeu o jogador: volta a rondar de onde parou.
                _aggro = false;
                _patrolWaitTimer = 0.4f;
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
                    _walkSpeed = moveSpeed;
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
            else
            {
                PatrolStep(ref move, ref walking);
            }

            UpdateAnimation(walking, attacked);

            move.y = -4f;
            if (_cc != null) _cc.Move(move * Time.deltaTime);
        }

        public void TakeDamage(float amount, Vector3 sourcePos, float knockback)
        {
            hp -= amount;
            _aggro = true;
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
                // A escala original da barra (fina) é preservada; só a largura encolhe.
                hpBarFill.localScale = new Vector3(_hpFillScale.x * pct, _hpFillScale.y, _hpFillScale.z);
                hpBarFill.localPosition = new Vector3((pct - 1f) * _hpFillScale.x * 0.5f, 0f, -0.012f);
            }

            if (hp <= 0f)
                Destroy(gameObject);
        }

        private void UpdateAnimation(bool walking, bool attacking)
        {
            if (_animator == null) return;

            _animator.SetFloat("Speed", walking ? 1f : 0f);
            if (attacking) return;
            // O clipe de andar tem passo fixo; acerta a cadência pela velocidade real.
            _animator.speed = walking ? Mathf.Clamp(_walkSpeed / 2.2f, 0.55f, 1.5f) : 1f;
        }

        // Ronda normal: caminha até o próximo ponto, para um instante e segue.
        // Se ficar preso em um canto, pula o ponto para não travar a rota.
        private void PatrolStep(ref Vector3 move, ref bool walking)
        {
            if (patrolPoints == null || patrolPoints.Length == 0) return;

            if (_patrolWaitTimer > 0f)
            {
                _patrolWaitTimer -= Time.deltaTime;
                return;
            }

            Vector3 target = patrolPoints[_patrolIndex % patrolPoints.Length];
            Vector3 delta = target - transform.position;
            delta.y = 0f;
            float d = delta.magnitude;
            if (d < 0.35f)
            {
                _patrolIndex = (_patrolIndex + 1) % patrolPoints.Length;
                _patrolWaitTimer = patrolWait;
                _patrolStuckTimer = 0f;
                return;
            }

            Vector3 dir = delta / d;
            if (visualRoot != null)
                visualRoot.rotation = Quaternion.Slerp(visualRoot.rotation, Quaternion.LookRotation(dir, Vector3.up), 6f * Time.deltaTime);

            move += dir * patrolSpeed;
            walking = true;
            _walkSpeed = patrolSpeed;

            _patrolStuckTimer += Time.deltaTime;
            if (_patrolStuckTimer > 2.2f)
            {
                if ((transform.position - _patrolLastPos).sqrMagnitude < 0.05f)
                {
                    _patrolIndex = (_patrolIndex + 1) % patrolPoints.Length;
                    _patrolWaitTimer = 0.3f;
                }
                _patrolStuckTimer = 0f;
                _patrolLastPos = transform.position;
            }
        }
    }
}
