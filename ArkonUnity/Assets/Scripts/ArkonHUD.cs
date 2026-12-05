using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arkon
{
    public class ArkonHUD : MonoBehaviour
    {
        private float _energy = 100f;
        private float _maxEnergy = 100f;
        private float _hp = 90f;
        private float _maxHp = 90f;

        private bool _despertarActive;
        private float _despertarActiveTimer;
        private float _despertarCooldownTimer;
        private bool _gameOver;

        private Texture2D _whiteTex;
        private GUIStyle _boldCenterStyle;
        private GUIStyle _despertarTitleStyle;
        private GUIStyle _despertarStatusStyle;

        public void UpdateBars(float energy, float maxEnergy, float hp, float maxHp)
        {
            _energy = energy;
            _maxEnergy = maxEnergy;
            _hp = hp;
            _maxHp = maxHp;
        }

        public void UpdateDespertar(bool active, float activeTimer, float cooldownTimer)
        {
            _despertarActive = active;
            _despertarActiveTimer = activeTimer;
            _despertarCooldownTimer = cooldownTimer;
        }

        public void ShowGameOver()
        {
            _gameOver = true;
        }

        public void RestartScene()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void EnsureResources()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_boldCenterStyle == null)
            {
                _boldCenterStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                    fontSize = 13
                };
            }
            if (_despertarTitleStyle == null)
            {
                _despertarTitleStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleLeft,
                    fontStyle = FontStyle.Bold,
                    fontSize = 13
                };
            }
            if (_despertarStatusStyle == null)
            {
                _despertarStatusStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleRight,
                    fontStyle = FontStyle.Bold,
                    fontSize = 13
                };
            }
        }

        private void DrawRect(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = Color.white;
        }

        private void OnGUI()
        {
            EnsureResources();

            // 1. HUD Inferior Esquerdo (exatamente como no vídeo: 100% branca, 90/90 vermelha)
            float panelW = 246f;
            float panelH = 62f;
            float px = 16f;
            float py = Screen.height - panelH - 16f;

            DrawRect(new Rect(px - 2, py - 2, panelW + 4, panelH + 4), new Color(0.06f, 0.06f, 0.08f, 0.96f));
            DrawRect(new Rect(px, py, panelW, panelH), new Color(0.11f, 0.11f, 0.13f, 0.94f));

            // Barra de Energia Branca
            float barW = panelW - 12f;
            float barH = 22f;
            Rect eRect = new Rect(px + 6f, py + 6f, barW, barH);
            DrawRect(eRect, new Color(0.26f, 0.26f, 0.29f, 1f));
            float ePct = Mathf.Clamp01(_energy / Mathf.Max(1f, _maxEnergy));
            DrawRect(new Rect(eRect.x, eRect.y, barW * ePct, barH), new Color(0.93f, 0.93f, 0.95f, 1f));
            _boldCenterStyle.normal.textColor = new Color(0.08f, 0.08f, 0.10f, 1f);
            GUI.Label(eRect, $"{Mathf.RoundToInt(ePct * 100f)}%", _boldCenterStyle);

            // Barra de Vida Vermelha (90/90)
            Rect hRect = new Rect(px + 6f, py + 34f, barW, barH);
            DrawRect(hRect, new Color(0.26f, 0.26f, 0.29f, 1f));
            float hPct = Mathf.Clamp01(_hp / Mathf.Max(1f, _maxHp));
            DrawRect(new Rect(hRect.x, hRect.y, barW * hPct, barH), new Color(0.84f, 0.28f, 0.28f, 1f));
            _boldCenterStyle.normal.textColor = Color.white;
            GUI.Label(hRect, $"{Mathf.CeilToInt(_hp)}/{Mathf.RoundToInt(_maxHp)}", _boldCenterStyle);

            // 2. HUD Inferior Direito (DESPERTAR pronto)
            float boxW = 186f;
            float boxH = 42f;
            float bx = Screen.width - boxW - 16f;
            float by = Screen.height - boxH - 16f;

            Color borderCol = _despertarActive
                ? new Color(0.55f, 0.92f, 1f, 1f)
                : (_despertarCooldownTimer > 0f ? new Color(0.22f, 0.23f, 0.28f, 1f) : new Color(0.27f, 0.78f, 1f, 1f));

            DrawRect(new Rect(bx - 2, by - 2, boxW + 4, boxH + 4), borderCol);
            DrawRect(new Rect(bx, by, boxW, boxH), new Color(0.05f, 0.05f, 0.07f, 0.96f));

            _despertarTitleStyle.normal.textColor = new Color(0.90f, 0.92f, 0.96f, 1f);
            GUI.Label(new Rect(bx + 14f, by, 100f, boxH), "DESPERTAR", _despertarTitleStyle);

            string statusTxt = _despertarActive
                ? $"{_despertarActiveTimer:F1}s"
                : (_despertarCooldownTimer > 0f ? $"{Mathf.CeilToInt(_despertarCooldownTimer)}s" : "pronto");
            _despertarStatusStyle.normal.textColor = _despertarActive ? Color.white : borderCol;
            GUI.Label(new Rect(bx + 100f, by, boxW - 114f, boxH), statusTxt, _despertarStatusStyle);

            // 3. Game Over Overlay
            if (_gameOver)
            {
                DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.03f, 0.05f, 0.75f));
                _boldCenterStyle.fontSize = 24;
                _boldCenterStyle.normal.textColor = Color.white;
                GUI.Label(new Rect(0, Screen.height * 0.5f - 40f, Screen.width, 60f), "VOCÊ CAIU\nPressione R para reiniciar", _boldCenterStyle);
                _boldCenterStyle.fontSize = 13;
            }
        }
    }
}
