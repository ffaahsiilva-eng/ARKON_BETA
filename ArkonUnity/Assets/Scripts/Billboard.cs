using UnityEngine;

namespace Arkon
{
    /// <summary>Keeps a quad facing the camera, used for light halos and glow sprites.</summary>
    public class Billboard : MonoBehaviour
    {
        private Camera _cam;

        private void LateUpdate()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;
            transform.rotation = _cam.transform.rotation;
        }
    }
}
