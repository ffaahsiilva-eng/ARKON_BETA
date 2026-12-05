using UnityEngine;

namespace Arkon
{
    public class FloatingText : MonoBehaviour
    {
        private TextMesh _textMesh;
        private float _timer;
        private float _duration = 0.75f;
        private Color _baseColor;
        private Camera _cam;

        public static void Spawn(Vector3 worldPos, string text, Color color, int fontSize = 42)
        {
            var go = new GameObject("FloatingDamage");
            go.transform.position = worldPos;
            var ft = go.AddComponent<FloatingText>();
            ft.Init(text, color, fontSize);
        }

        private void Init(string text, Color color, int fontSize)
        {
            _cam = Camera.main;
            _baseColor = color;
            _timer = _duration;

            _textMesh = gameObject.AddComponent<TextMesh>();
            _textMesh.text = text;
            _textMesh.fontSize = fontSize;
            _textMesh.characterSize = 0.12f;
            _textMesh.anchor = TextAnchor.MiddleCenter;
            _textMesh.alignment = TextAlignment.Center;
            _textMesh.fontStyle = FontStyle.Bold;
            _textMesh.color = color;

            if (_cam != null)
                transform.rotation = _cam.transform.rotation;
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            transform.position += Vector3.up * (1.25f * Time.deltaTime);
            if (_cam != null)
                transform.rotation = _cam.transform.rotation;

            Color c = _baseColor;
            c.a = Mathf.Clamp01(_timer / _duration);
            _textMesh.color = c;
        }
    }
}
