using UnityEngine;

namespace Arkon
{
    public class AcidPuddle : MonoBehaviour
    {
        public float damagePerTick = 5f;
        public float tickInterval = 0.7f;
        private float _timer;

        private void OnTriggerStay(Collider other)
        {
            var player = other.GetComponent<ArkonPlayer>();
            if (player == null) return;

            _timer += Time.deltaTime;
            if (_timer >= tickInterval)
            {
                _timer = 0f;
                player.TakeDamage(damagePerTick);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponent<ArkonPlayer>() != null)
                _timer = 0f;
        }
    }
}
