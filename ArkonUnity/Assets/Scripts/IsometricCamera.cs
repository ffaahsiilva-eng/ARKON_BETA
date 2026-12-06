using UnityEngine;

namespace Arkon
{
    public class IsometricCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(-11f, 5.5f, -11f);
        public Vector3 focusOffset = Vector3.zero;
        public float smoothSpeed = 8f;

        [Header("Zoom (Scroll do Mouse)")]
        public float zoomSpeed = 0.8f;
        public float zoomSmooth = 10f;
        public float minOrthoSize = 3.8f;
        public float maxOrthoSize = 8.5f;

        [Header("Limites do cenário")]
        public bool clampToBounds;
        public Vector2 minBounds = new Vector2(-3f, -3f);
        public Vector2 maxBounds = new Vector2(3f, 3f);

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

            Vector3 focus = target.position + focusOffset;
            if (clampToBounds)
            {
                focus.x = Mathf.Clamp(focus.x, minBounds.x, maxBounds.x);
                focus.z = Mathf.Clamp(focus.z, minBounds.y, maxBounds.y);
            }

            Vector3 desired = focus + offset;
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime));
        }
    }
}
