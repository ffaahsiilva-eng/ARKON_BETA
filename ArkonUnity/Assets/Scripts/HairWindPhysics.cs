using UnityEngine;

namespace Arkon
{
    public class HairWindPhysics : MonoBehaviour
    {
        [Header("Referências")]
        public Transform playerRoot;

        [Header("Vento ao Andar")]
        public float walkTiltAngle = 14f;
        public float windFlutterAngle = 9f;
        public float windSpeed = 8.5f;
        public float idleBreezeAngle = 2.2f;
        public float idleBreezeSpeed = 2.0f;

        [Header("Mola (Spring-Damper)")]
        public float springStiffness = 55f;
        public float springDamping = 9f;

        private Quaternion _baseLocalRot;
        private Vector3 _prevPlayerPos;
        private Vector2 _currentTilt; // x = pitch (frente/trás), y = roll (esquerda/direita)
        private Vector2 _tiltVel;
        private float _noiseSeed;

        private void Start()
        {
            _baseLocalRot = transform.localRotation;
            if (playerRoot == null)
            {
                var p = GetComponentInParent<ArkonPlayer>();
                if (p != null) playerRoot = p.transform;
            }
            if (playerRoot != null)
                _prevPlayerPos = playerRoot.position;

            _noiseSeed = Random.Range(0f, 100f);
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0.0001f) return;

            Vector3 worldVel = Vector3.zero;
            if (playerRoot != null)
            {
                worldVel = (playerRoot.position - _prevPlayerPos) / dt;
                worldVel.y = 0f;
                _prevPlayerPos = playerRoot.position;
            }

            float speed = worldVel.magnitude;
            float moveFactor = Mathf.Clamp01(speed / 4.5f);

            // Converte velocidade do mundo para o espaço local da cabeça
            Vector3 localVel = transform.parent != null
                ? transform.parent.InverseTransformDirection(worldVel)
                : worldVel;

            // Inclinação para trás contra a direção do movimento (efeito vento ao correr)
            float targetPitch = -Mathf.Clamp(localVel.z / 4.5f, -1f, 1f) * walkTiltAngle;
            float targetRoll = Mathf.Clamp(localVel.x / 4.5f, -1f, 1f) * (walkTiltAngle * 0.65f);

            // Rajadas de vento orgânicas (mais fortes ao andar, brisa leve parado)
            float t = Time.time;
            float gust1 = (Mathf.PerlinNoise(_noiseSeed, t * windSpeed * 0.45f) - 0.5f) * 2f;
            float gust2 = Mathf.Sin(t * windSpeed + _noiseSeed);
            float gust3 = Mathf.Cos(t * (windSpeed * 1.43f) + _noiseSeed * 0.5f);

            float flutterAmp = Mathf.Lerp(idleBreezeAngle, windFlutterAngle, moveFactor);
            float flutterFreqScale = Mathf.Lerp(idleBreezeSpeed / windSpeed, 1f, moveFactor);

            float breezeX = (Mathf.Sin(t * windSpeed * flutterFreqScale) * 0.5f + gust1 * 0.5f) * flutterAmp;
            float breezeZ = (gust2 * 0.6f + gust3 * 0.4f) * flutterAmp * 0.85f;

            Vector2 target = new Vector2(targetPitch + breezeX, targetRoll + breezeZ);

            // Simulação mola-amortecedor para balanço natural ao parar/virar
            Vector2 force = (target - _currentTilt) * springStiffness - _tiltVel * springDamping;
            _tiltVel += force * dt;
            _currentTilt += _tiltVel * dt;

            Quaternion windRot = Quaternion.Euler(_currentTilt.x, 0f, _currentTilt.y);
            transform.localRotation = _baseLocalRot * windRot;
        }
    }
}
