using UnityEngine;

namespace Arkon
{
    public class IsometricCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(-11f, 10.6f, -11f);
        public float smoothSpeed = 8f;

        [Header("Zoom (Scroll do Mouse)")]
        public float zoomSpeed = 0.8f;
        public float zoomSmooth = 10f;
        public float minOrthoSize = 3.8f;
        public float maxOrthoSize = 8.5f;

        private Camera _cam;
        private float _targetOrthoSize = 5.8f;

        private void Start()
        {
            _cam = GetComponent<Camera>();
            if (_cam != null)
                _targetOrthoSize = _cam.orthographicSize;
        }

        private void Update()
        {
            if (_cam == null) return;
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                _targetOrthoSize = Mathf.Clamp(_targetOrthoSize - scroll * zoomSpeed, minOrthoSize, maxOrthoSize);
            }
            _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, _targetOrthoSize, 1f - Mathf.Exp(-zoomSmooth * Time.deltaTime));
        }

        private void LateUpdate()
        {
            if (target == null) return;
            Vector3 desired = target.position + offset;
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime));
        }
    }
}
