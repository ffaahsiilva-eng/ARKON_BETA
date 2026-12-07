using UnityEngine;

namespace Arkon
{
    /// Alimenta o Animator do personagem com a velocidade real de deslocamento,
    /// para o controlador alternar entre parado e andando, e acelera a passada
    /// conforme o jogador corre.
    public class PlayerAnimationDriver : MonoBehaviour
    {
        public Transform visualRoot;
        public string speedParameter = "Speed";
        /// Velocidade em que a passada roda em ritmo natural (1x).
        public float referenceSpeed = 2.2f;
        public float maxPlayback = 1.9f;

        private Animator _animator;
        private ArkonPlayer _player;
        private float _speed;

        private void Start()
        {
            _animator = GetComponentInChildren<Animator>(true);
            _player = GetComponent<ArkonPlayer>();
        }

        private void Update()
        {
            if (_animator == null) return;

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            float target = _player != null ? _player.PlanarSpeed : 0f;
            if (_player != null && _player.IsDead) target = 0f;

            _speed = Mathf.Lerp(_speed, target, 14f * dt);
            if (_speed < 0.1f) _speed = 0f;

            _animator.SetFloat(speedParameter, _speed);

            // O uppercut toca no ritmo próprio, sem herdar a aceleração da passada.
            if (_animator.GetCurrentAnimatorStateInfo(0).IsTag("Attack"))
            {
                _animator.speed = 1f;
                return;
            }

            float playback = referenceSpeed > 0.01f ? _speed / referenceSpeed : 1f;
            _animator.speed = Mathf.Clamp(playback, 1f, maxPlayback);
        }
    }
}
