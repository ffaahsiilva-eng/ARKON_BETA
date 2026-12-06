using UnityEngine;

namespace Arkon
{
    public class InventoryUI : MonoBehaviour
    {
        public ArmorEquipment equipment;
        public KeyCode toggleKey = KeyCode.I;

        private bool _isOpen;
        private Texture2D _whiteTex;
        private GUIStyle _titleStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _slotLabelStyle;
        private GUIStyle _statusStyle;

        private static readonly (ArmorSlot slot, string label)[] Slots =
        {
            (ArmorSlot.Capacete, "Capacete"),
            (ArmorSlot.Peitoral, "Peitoral"),
            (ArmorSlot.Coxas,    "Coxas"),
            (ArmorSlot.Botas,    "Botas"),
            (ArmorSlot.Luvas,    "Luvas"),
        };

        private void Start()
        {
            if (equipment == null)
                equipment = GetComponent<ArmorEquipment>();
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey) || Input.GetKeyDown(KeyCode.Tab))
                _isOpen = !_isOpen;
        }

        private void EnsureStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 15,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                _titleStyle.normal.textColor = new Color(0.92f, 0.94f, 0.98f);
            }
            if (_btnStyle == null)
            {
                _btnStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold
                };
            }
            if (_slotLabelStyle == null)
            {
                _slotLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                _slotLabelStyle.normal.textColor = Color.white;
            }
            if (_statusStyle == null)
            {
                _statusStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleRight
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
            if (equipment == null) return;
            EnsureStyles();

            // Botão discreto no topo direito para abrir/fechar Inventário
            Rect toggleBtn = new Rect(Screen.width - 176f, 16f, 160f, 34f);
            DrawRect(new Rect(toggleBtn.x - 2, toggleBtn.y - 2, toggleBtn.width + 4, toggleBtn.height + 4), new Color(0.27f, 0.78f, 1f, 0.9f));
            if (GUI.Button(toggleBtn, _isOpen ? "FECHAR [I]" : "INVENTÁRIO [I]", _btnStyle))
                _isOpen = !_isOpen;

            if (!_isOpen) return;

            float w = 310f;
            float h = 340f;
            float x = Screen.width - w - 16f;
            float y = 62f;

            // Fundo do painel
            DrawRect(new Rect(x - 2, y - 2, w + 4, h + 4), new Color(0.27f, 0.78f, 1f, 0.9f));
            DrawRect(new Rect(x, y, w, h), new Color(0.08f, 0.09f, 0.12f, 0.96f));

            GUI.Label(new Rect(x + 14f, y + 10f, w - 28f, 28f), "EQUIPAMENTOS", _titleStyle);
            DrawRect(new Rect(x + 12f, y + 42f, w - 24f, 1f), new Color(0.25f, 0.28f, 0.35f));

            float rowY = y + 54f;
            for (int i = 0; i < Slots.Length; i++)
            {
                var (slot, label) = Slots[i];
                bool equipped = equipment.IsEquipped(slot);

                Rect rowRect = new Rect(x + 12f, rowY, w - 24f, 40f);
                DrawRect(rowRect, equipped ? new Color(0.14f, 0.27f, 0.34f, 0.95f) : new Color(0.14f, 0.15f, 0.19f, 0.95f));

                if (GUI.Button(rowRect, GUIContent.none, GUIStyle.none))
                    equipment.ToggleSlot(slot);

                GUI.Label(new Rect(rowRect.x + 12f, rowRect.y, 130f, rowRect.height), label, _slotLabelStyle);
                _statusStyle.normal.textColor = equipped ? new Color(0.36f, 0.88f, 1f) : new Color(0.62f, 0.65f, 0.72f);
                GUI.Label(new Rect(rowRect.x + 140f, rowRect.y, rowRect.width - 152f, rowRect.height), equipped ? "EQUIPADO" : "Equipar", _statusStyle);

                rowY += 46f;
            }

            // Botões Equipar Tudo / Remover Tudo
            float btnY = y + h - 46f;
            if (GUI.Button(new Rect(x + 12f, btnY, (w - 32f) * 0.5f, 32f), "Equipar Tudo", _btnStyle))
                equipment.EquipAll();
            if (GUI.Button(new Rect(x + 20f + (w - 32f) * 0.5f, btnY, (w - 32f) * 0.5f, 32f), "Remover Tudo", _btnStyle))
                equipment.UnequipAll();
        }
    }
}
