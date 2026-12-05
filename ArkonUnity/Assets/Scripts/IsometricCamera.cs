using UnityEngine;

namespace Arkon
{
    public class IsometricCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(-12f, 12.2f, -12f);
        public float smoothSpeed = 8f;

        private void LateUpdate()
        {
            if (target == null) return;
            Vector3 desired = target.position + offset;
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime));
        }
    }
}
