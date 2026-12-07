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

        // Animador do modelo (Parado/Alerta/Andando/Ataque). Opcional: sem ele o
        // monstro continua se movendo e atacando, só sem animação.
        public Animator animator;
        // Duração das animações de alerta e ataque; o setup grava os valores reais.
        public float alertDuration = 2.2f;
        public float attackDuration = 1.7f;
        // Folga do golpe: o dano só entra se o jogador ainda estiver perto quando
        // o braço desce.
        public float attackReach = 1.2f;
        // Ponto do golpe dentro da animação (0..1): o dano conta quando o braço
        // ataca, pouco antes do fim do clipe.
        public float attackHitFraction = 0.78f;

        private ArkonPlayer _player;
        private CharacterController _cc;
        private Camera _cam;

        private bool _aggro;
        private float _attackCooldown = 0.8f;
        private float _alertTimer;
        private float _alertAnimTimer;
        private float _attackAnimTimer;
        private float _attackHitTimer;
        private bool _attackPending;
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

        private void Start()
        {
            _player = Object.FindAnyObjectByType<ArkonPlayer>();
            _cc = GetComponent<CharacterController>();
            _cam = Camera.main;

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
                BeginAlert();
            }
            else if (_aggro && dist > aggroRange * 2.1f)
            {
                // Perdeu o jogador: volta a rondar de onde parou.
                _aggro = false;
                _patrolWaitTimer = 0.4f;
                _alertAnimTimer = 0f;
                _attackAnimTimer = 0f;
                _attackPending = false;
            }

            Vector3 move = _knockbackVel;
            _knockbackVel = Vector3.Lerp(_knockbackVel, Vector3.zero, 1f - Mathf.Exp(-10f * Time.deltaTime));

            Vector3 dir = dist > 0.01f ? toPlayer / dist : Vector3.forward;

            if (_alertAnimTimer > 0f)
            {
                // Detecção: para, encara o jogador e toca a animação de alerta
                // antes de partir para cima.
                _alertAnimTimer = Mathf.Max(0f, _alertAnimTimer - Time.deltaTime);
                FaceTo(dir, 0f);
            }
            else if (_attackAnimTimer > 0f)
            {
                // Golpe: o dano entra no instante em que o braço desce, não no fim
                // do clipe, e só se o jogador ainda estiver no alcance.
                _attackAnimTimer = Mathf.Max(0f, _attackAnimTimer - Time.deltaTime);
                FaceTo(dir, 0f);
                if (_attackPending)
                {
                    _attackHitTimer -= Time.deltaTime;
                    if (_attackHitTimer <= 0f)
                    {
                        _attackPending = false;
                        if (dist <= attackRange * attackReach)
                            _player.TakeDamage(damage);
                    }
                }
            }
            else if (_aggro)
            {
                if (dist > attackRange)
                {
                    move += dir * moveSpeed;
                    FaceTo(dir, 0f);
                }
                else
                {
                    FaceTo(dir, 0f);
                    if (_attackCooldown <= 0f) BeginAttack();
                }
            }
            else
            {
                PatrolStep(ref move);
            }

            move.y = -4f;
            if (_cc != null) _cc.Move(move * Time.deltaTime);

            if (animator != null)
            {
                float planar = new Vector3(move.x, 0f, move.z).magnitude;
                animator.SetFloat("Speed", planar > 0.1f ? 1f : 0f);
            }
        }

        private void FaceTo(Vector3 dir, float sharpness)
        {
            if (visualRoot == null || dir.sqrMagnitude < 0.0001f) return;
            visualRoot.rotation = sharpness <= 0f
                ? Quaternion.LookRotation(dir, Vector3.up)
                : Quaternion.Slerp(visualRoot.rotation, Quaternion.LookRotation(dir, Vector3.up), sharpness * Time.deltaTime);
        }

        private void BeginAlert()
        {
            _alertAnimTimer = Mathf.Max(0f, alertDuration);
            _attackAnimTimer = 0f;
            _attackPending = false;
            if (animator != null) animator.SetTrigger("Alert");
        }

        private void BeginAttack()
        {
            _attackAnimTimer = Mathf.Max(0.1f, attackDuration);
            _attackHitTimer = _attackAnimTimer * Mathf.Clamp(attackHitFraction, 0.1f, 0.98f);
            _attackPending = true;
            _attackCooldown = attackDuration + 0.35f;
            if (animator != null) animator.SetTrigger("Attack");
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

        // Ronda normal: caminha até o próximo ponto, para um instante e segue.
        // Se ficar preso em um canto, pula o ponto para não travar a rota.
        private void PatrolStep(ref Vector3 move)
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
