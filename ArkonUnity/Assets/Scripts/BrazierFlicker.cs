using UnityEngine;

namespace Arkon
{
    public class BrazierFlicker : MonoBehaviour
    {
        public Light targetLight;
        public float baseIntensity = 2.6f;
        public float flickerAmount = 0.35f;
        public float speed = 9f;
        private float _seed;

        private void Start()
        {
            _seed = Random.Range(0f, 100f);
            if (targetLight == null) targetLight = GetComponent<Light>();
        }

        private void Update()
        {
            if (targetLight == null) return;
            float n = Mathf.PerlinNoise(_seed, Time.time * speed);
            targetLight.intensity = baseIntensity + (n - 0.5f) * 2f * flickerAmount;
        }
    }
}
