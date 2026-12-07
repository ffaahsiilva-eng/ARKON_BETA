using System.Collections.Generic;
using UnityEngine;

namespace Arkon
{
    /// <summary>
    /// Inventário ornamentado em papel-doll: slots de equipamento à esquerda,
    /// abas e grade de itens à direita. Toda a arte é gerada em tempo de execução.
    /// Clique em um item equipável para equipar; clique no slot para desequipar.
    /// </summary>
    public class InventoryUI : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.I;

        /// <summary>Enquanto o inventário está aberto, o combate e o movimento ficam travados.</summary>
        public static bool BlockingInput { get; private set; }

        private const float BaseWidth = 1200f;
        private const float BaseHeight = 800f;
        private const float CornerRad = 14f;
        private const int MaxItems = 30;

        private static readonly string[] SlotNames = { "ASA", "ARMA", "ESCUDO", "ANEL 1", "ANEL 2" };
        private static readonly string[] TabNames = { "Itens", "Consumíveis", "Outros" };

        private static readonly Color Gold = new Color(0.91f, 0.70f, 0.28f);
        private static readonly Color GoldBright = new Color(1f, 0.90f, 0.58f);
        private static readonly Color GoldDim = new Color(0.55f, 0.40f, 0.16f);
        private static readonly Color GoldDeep = new Color(0.24f, 0.16f, 0.06f);
        private static readonly Color PanelDark = new Color(0.035f, 0.030f, 0.028f, 0.99f);
        private static readonly Color PaneDark = new Color(0.055f, 0.048f, 0.042f, 1f);
        private static readonly Color CellDark = new Color(0.065f, 0.058f, 0.052f, 1f);
        private static readonly Color CellEdge = new Color(0.20f, 0.17f, 0.12f, 1f);
        private static readonly Color InkDim = new Color(0.62f, 0.58f, 0.50f);
        private static readonly Color RedDeep = new Color(0.30f, 0.045f, 0.03f, 1f);
        private static readonly Color RedBright = new Color(0.58f, 0.10f, 0.06f, 1f);

        private sealed class ItemDef
        {
            public string name;
            public string desc;
            public int tab;
            public int slot;      // -1 quando não é equipável
            public string icon;
            public Color tint;
            public int count;
            public float heal;
            public float energy;
        }

        private bool _isOpen;
        private int _tab;
        private int _hoverSlot = -1;
        private ItemDef _hoverItem;
        private string _hoverEmptySlot;

        private Texture2D _white;
        private Texture2D _glow;
        private Texture2D _diamond;
        private Texture2D _ring;
        private Texture2D _gradV;
        private Texture2D _cornerTL, _cornerTR, _cornerBL, _cornerBR;
        private readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>();

        private GUIStyle _titleStyle;
        private GUIStyle _capStyle;
        private GUIStyle _slotStyle;
        private GUIStyle _tabStyle;
        private GUIStyle _tabActiveStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _tipNameStyle;
        private GUIStyle _tipSubStyle;
        private GUIStyle _tipBodyStyle;
        private GUIStyle _countStyle;
        private GUIStyle _closeStyle;

        private readonly List<ItemDef> _bag = new List<ItemDef>();
        private readonly ItemDef[] _equipped = new ItemDef[5];
        private ArkonPlayer _player;
        private bool _itemsReady;

        private void Awake()
        {
            BuildStartingItems();
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey) || Input.GetKeyDown(KeyCode.Tab))
                Toggle();
            else if (_isOpen && Input.GetKeyDown(KeyCode.Escape))
                Close();

            BlockingInput = _isOpen;
        }

        public void Open()
        {
            _isOpen = true;
            BlockingInput = true;
        }

        public void Close()
        {
            _isOpen = false;
            BlockingInput = false;
        }

        public void Toggle()
        {
            if (_isOpen) Close();
            else Open();
        }

        private void OnDisable()
        {
            BlockingInput = false;
        }

        private void OnDestroy()
        {
            BlockingInput = false;
            DestroyTex(ref _white);
            DestroyTex(ref _glow);
            DestroyTex(ref _diamond);
            DestroyTex(ref _ring);
            DestroyTex(ref _gradV);
            DestroyTex(ref _cornerTL);
            DestroyTex(ref _cornerTR);
            DestroyTex(ref _cornerBL);
            DestroyTex(ref _cornerBR);
            foreach (var key in new List<string>(_icons.Keys))
            {
                var tex = _icons[key];
                DestroyTex(ref tex);
            }
            _icons.Clear();
        }

        private static void DestroyTex(ref Texture2D tex)
        {
            if (tex == null) return;
            if (Application.isPlaying) Destroy(tex);
            else DestroyImmediate(tex);
            tex = null;
        }

        private void OnGUI()
        {
            EnsureArt();

            if (!_isOpen)
            {
                DrawOpenButton();
                return;
            }

            float s = Mathf.Min(Screen.width / BaseWidth, Screen.height / BaseHeight);
            s = Mathf.Clamp(s, 0.40f, 1.45f);
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.01f, 0.008f, 0.006f, 0.68f));

            var prev = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(
                new Vector3((Screen.width - BaseWidth * s) * 0.5f, (Screen.height - BaseHeight * s) * 0.5f, 0f),
                Quaternion.identity,
                new Vector3(s, s, 1f));
            DrawWindow();
            GUI.matrix = prev;
        }

        // ------------------------------------------------------------------ itens

        private void BuildStartingItems()
        {
            if (_itemsReady) return;
            _itemsReady = true;

            _bag.Add(Item("Lâmina do Crepúsculo", "Aço frio forjado sob a lua.", 0, 1, "sword", new Color(0.64f, 0.76f, 0.94f), 1));
            _bag.Add(Item("Asa de Corvo", "Penas que guardam o salto do caçador.", 0, 0, "wing", new Color(0.74f, 0.62f, 0.92f), 1));
            _bag.Add(Item("Escudo de Carvalho", "Raízes antigas que seguram o golpe.", 0, 2, "shield", new Color(0.60f, 0.76f, 0.50f), 1));
            _bag.Add(Item("Anel de Brasa", "Mantém o punho quente na batalha.", 0, 3, "ring", new Color(1f, 0.62f, 0.32f), 1));
            _bag.Add(Item("Anel de Geada", "Esfria a lâmina antes do corte.", 0, 4, "ring", new Color(0.52f, 0.86f, 1f), 1));

            var potion = Item("Poção de Cura", "Recupera 30 de vida.", 1, -1, "potion", new Color(0.95f, 0.36f, 0.34f), 3);
            potion.heal = 30f;
            _bag.Add(potion);
            var elixir = Item("Elixir de Fôlego", "Devolve 40 de energia.", 1, -1, "potion", new Color(0.46f, 0.86f, 0.94f), 2);
            elixir.energy = 40f;
            _bag.Add(elixir);

            _bag.Add(Item("Fragmento de Cristal", "Pedaço do cristal verde do pátio.", 2, -1, "crystal", new Color(0.55f, 0.95f, 0.72f), 5));
            _bag.Add(Item("Moeda Antiga", "Cunhada antes do cerco.", 2, -1, "coin", new Color(0.98f, 0.82f, 0.42f), 12));
        }

        private static ItemDef Item(string name, string desc, int tab, int slot, string icon, Color tint, int count)
        {
            return new ItemDef
            {
                name = name,
                desc = desc,
                tab = tab,
                slot = slot,
                icon = icon,
                tint = tint,
                count = count
            };
        }

        private ArkonPlayer Player
        {
            get
            {
                if (_player == null) _player = Object.FindAnyObjectByType<ArkonPlayer>();
                return _player;
            }
        }

        /// <summary>Slot 1 é o de ARMA; vazio = ataque desarmado.</summary>
        public bool IsWeaponEquipped => _equipped[1] != null;

        private void Equip(ItemDef item)
        {
            if (item == null || item.slot < 0 || item.slot >= _equipped.Length) return;
            var previous = _equipped[item.slot];
            _bag.Remove(item);
            _equipped[item.slot] = item;
            if (previous != null) _bag.Add(previous);
        }

        private void Unequip(int slot)
        {
            if (slot < 0 || slot >= _equipped.Length) return;
            var item = _equipped[slot];
            if (item == null) return;
            _equipped[slot] = null;
            _bag.Add(item);
        }

        private void Use(ItemDef item)
        {
            if (item == null) return;
            var player = Player;
            if (player == null || player.IsDead) return;

            bool used = false;
            if (item.heal > 0f && player.hp < player.maxHp)
            {
                player.Heal(item.heal);
                FloatingText.Spawn(player.transform.position + Vector3.up * 2.1f, "+" + Mathf.RoundToInt(item.heal) + " VIDA",
                    new Color(0.5f, 1f, 0.6f), 38);
                used = true;
            }
            else if (item.energy > 0f && player.energy < player.maxEnergy)
            {
                player.RestoreEnergy(item.energy);
                FloatingText.Spawn(player.transform.position + Vector3.up * 2.1f, "+" + Mathf.RoundToInt(item.energy) + " ENERGIA",
                    new Color(0.5f, 0.9f, 1f), 38);
                used = true;
            }

            if (!used) return;

            item.count--;
            if (item.count <= 0) _bag.Remove(item);
        }

        // ------------------------------------------------------------------ arte gerada

        private void EnsureArt()
        {
            if (_white != null) return;

            _white = SolidTex(Color.white);
            _glow = RadialTex(128);
            _diamond = DiamondTex(64);
            _ring = RingTex(256);
            _gradV = VerticalGradient(64);
            _cornerTL = CornerTex(0);
            _cornerTR = CornerTex(1);
            _cornerBL = CornerTex(2);
            _cornerBR = CornerTex(3);

            _icons["wing"] = IconTex(IconWing);
            _icons["sword"] = IconTex(IconSword);
            _icons["shield"] = IconTex(IconShield);
            _icons["ring"] = IconTex(IconRing);
            _icons["chest"] = IconTex(IconChest);
            _icons["potion"] = IconTex(IconPotion);
            _icons["cube"] = IconTex(IconCube);
            _icons["crystal"] = IconTex(IconCrystal);
            _icons["coin"] = IconTex(IconCoin);

            _titleStyle = MakeStyle(40, FontStyle.Bold, TextAnchor.MiddleCenter, GoldBright);
            _capStyle = MakeStyle(12, FontStyle.Bold, TextAnchor.MiddleLeft, GoldDim);
            _slotStyle = MakeStyle(12, FontStyle.Bold, TextAnchor.MiddleCenter, InkDim);
            _tabStyle = MakeStyle(15, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.74f, 0.70f, 0.62f));
            _tabActiveStyle = MakeStyle(15, FontStyle.Bold, TextAnchor.MiddleLeft, GoldBright);
            _btnStyle = MakeStyle(13, FontStyle.Bold, TextAnchor.MiddleCenter, Gold);
            _hintStyle = MakeStyle(12, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.40f, 0.37f, 0.31f));
            _tipNameStyle = MakeStyle(15, FontStyle.Bold, TextAnchor.MiddleLeft, GoldBright);
            _tipSubStyle = MakeStyle(11, FontStyle.Bold, TextAnchor.MiddleLeft, GoldDim);
            _tipBodyStyle = MakeStyle(12, FontStyle.Normal, TextAnchor.UpperLeft, InkDim);
            _countStyle = MakeStyle(11, FontStyle.Bold, TextAnchor.LowerRight, GoldBright);
            _closeStyle = MakeStyle(26, FontStyle.Bold, TextAnchor.MiddleCenter, GoldBright);
        }

        private static GUIStyle MakeStyle(int size, FontStyle font, TextAnchor anchor, Color color)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                fontStyle = font,
                alignment = anchor,
                wordWrap = false,
                clipping = TextClipping.Clip,
                richText = false
            };
            style.normal.textColor = color;
            return style;
        }

        private static Texture2D SolidTex(Color c)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }

        private static Texture2D VerticalGradient(int height)
        {
            var tex = new Texture2D(1, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);
                float a = Mathf.Lerp(0.10f, 0.42f, Mathf.SmoothStep(0f, 1f, t));
                tex.SetPixel(0, y, new Color(1f, 0.84f, 0.52f, a));
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D RadialTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var px = new Color[size * size];
            var half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a *= a;
                    px[y * size + x] = new Color(1f, 1f, 1f, a * 0.9f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D DiamondTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var px = new Color[size * size];
            var half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - half) / half;
                    float dy = Mathf.Abs(y + 0.5f - half) / half;
                    float a = Mathf.Clamp01((1f - (dx + dy)) * 3.2f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D RingTex(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var px = new Color[size * size];
            var half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float outer = Mathf.Clamp01((0.92f - d) * 18f) * Mathf.Clamp01((d - 0.80f) * 18f);
                    float inner = Mathf.Clamp01((0.685f - d) * 40f) * Mathf.Clamp01((d - 0.66f) * 40f) * 0.8f;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(outer + inner));
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>0 = canto superior esquerdo, 1 = superior direito, 2 = inferior esquerdo, 3 = inferior direito.</summary>
        private static Texture2D CornerTex(int corner)
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var px = new Color[size * size];
            float cx = corner == 0 || corner == 2 ? 1f : 0f;
            float cy = corner == 0 || corner == 1 ? 1f : 0f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size;
                    float dy = (y + 0.5f) / size;
                    float d = Mathf.Sqrt((dx - cx) * (dx - cx) + (dy - cy) * (dy - cy));
                    float a = Mathf.Clamp01((1f - d) * (size * 0.5f));
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // desenho vetorial simples em buffer de pixels (coordenadas em pixels, y para cima)
        private static void FillPoly(Color[] px, int w, int h, Vector2[] poly, Color col)
        {
            if (poly == null || poly.Length < 3) return;
            float minYf = float.MaxValue, maxYf = float.MinValue;
            foreach (var p in poly)
            {
                if (p.y < minYf) minYf = p.y;
                if (p.y > maxYf) maxYf = p.y;
            }
            int y0 = Mathf.Max(0, Mathf.FloorToInt(minYf));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(maxYf));
            var xs = new List<float>(poly.Length * 2);

            for (int y = y0; y <= y1; y++)
            {
                float sy = y + 0.5f;
                xs.Clear();
                for (int i = 0; i < poly.Length; i++)
                {
                    var a = poly[i];
                    var b = poly[(i + 1) % poly.Length];
                    if ((a.y <= sy && b.y > sy) || (b.y <= sy && a.y > sy))
                    {
                        float t = (sy - a.y) / (b.y - a.y);
                        xs.Add(a.x + t * (b.x - a.x));
                    }
                }
                if (xs.Count < 2) continue;
                xs.Sort();
                for (int i = 0; i + 1 < xs.Count; i += 2)
                {
                    int xa = Mathf.Max(0, Mathf.CeilToInt(xs[i] - 0.5f));
                    int xb = Mathf.Min(w - 1, Mathf.FloorToInt(xs[i + 1] - 0.5f));
                    for (int x = xa; x <= xb; x++)
                    {
                        int idx = y * w + x;
                        if (col.a <= 0f) px[idx] = Color.clear;
                        else px[idx] = Color.Lerp(px[idx], col, col.a);
                    }
                }
            }
        }

        private static void FillEllipse(Color[] px, int w, int h, Vector2 c, Vector2 r, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - r.x));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(c.x + r.x));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - r.y));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(c.y + r.y));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f - c.x) / Mathf.Max(0.0001f, r.x);
                    float dy = (y + 0.5f - c.y) / Mathf.Max(0.0001f, r.y);
                    if (dx * dx + dy * dy > 1f) continue;
                    int idx = y * w + x;
                    if (col.a <= 0f) px[idx] = Color.clear;
                    else px[idx] = Color.Lerp(px[idx], col, col.a);
                }
            }
        }

        private static void FillCircle(Color[] px, int w, int h, float cx, float cy, float r, Color col)
        {
            FillEllipse(px, w, h, new Vector2(cx * w, cy * h), new Vector2(r * w, r * h), col);
        }

        private static Vector2[] P(int w, int h, params float[] xy)
        {
            var pts = new Vector2[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new Vector2(xy[i * 2] * w, xy[i * 2 + 1] * h);
            return pts;
        }

        private static Texture2D IconTex(System.Action<Color[], int, int> draw)
        {
            const int size = 256;
            var px = new Color[size * size];
            draw(px, size, size);
            return Downsample(px, size, 128);
        }

        private static void IconWing(Color[] px, int w, int h)
        {
            var c = Color.white;
            FillPoly(px, w, h, P(w, h, 0.46f, 0.54f, 0.34f, 0.66f, 0.22f, 0.62f, 0.42f, 0.50f), c);
            FillPoly(px, w, h, P(w, h, 0.46f, 0.48f, 0.30f, 0.54f, 0.14f, 0.44f, 0.42f, 0.44f), c);
            FillPoly(px, w, h, P(w, h, 0.46f, 0.42f, 0.32f, 0.40f, 0.18f, 0.28f, 0.44f, 0.36f), c);
            FillPoly(px, w, h, P(w, h, 0.46f, 0.36f, 0.36f, 0.30f, 0.26f, 0.20f, 0.46f, 0.28f), c);
            FillPoly(px, w, h, P(w, h, 0.54f, 0.54f, 0.66f, 0.66f, 0.78f, 0.62f, 0.58f, 0.50f), c);
            FillPoly(px, w, h, P(w, h, 0.54f, 0.48f, 0.70f, 0.54f, 0.86f, 0.44f, 0.58f, 0.44f), c);
            FillPoly(px, w, h, P(w, h, 0.54f, 0.42f, 0.68f, 0.40f, 0.82f, 0.28f, 0.56f, 0.36f), c);
            FillPoly(px, w, h, P(w, h, 0.54f, 0.36f, 0.64f, 0.30f, 0.74f, 0.20f, 0.54f, 0.28f), c);
        }

        private static void IconSword(Color[] px, int w, int h)
        {
            var c = Color.white;
            FillPoly(px, w, h, P(w, h, 0.47f, 0.20f, 0.53f, 0.20f, 0.56f, 0.76f, 0.50f, 0.90f, 0.44f, 0.76f), c);
            FillPoly(px, w, h, P(w, h, 0.30f, 0.30f, 0.70f, 0.30f, 0.70f, 0.36f, 0.30f, 0.36f), c);
            FillPoly(px, w, h, P(w, h, 0.46f, 0.10f, 0.54f, 0.10f, 0.54f, 0.26f, 0.46f, 0.26f), c);
            FillCircle(px, w, h, 0.50f, 0.09f, 0.05f, c);
        }

        private static void IconShield(Color[] px, int w, int h)
        {
            var c = Color.white;
            FillPoly(px, w, h, P(w, h,
                0.50f, 0.90f, 0.80f, 0.80f, 0.78f, 0.52f, 0.68f, 0.24f, 0.50f, 0.10f,
                0.32f, 0.24f, 0.22f, 0.52f, 0.20f, 0.80f), c);
            FillPoly(px, w, h, P(w, h,
                0.50f, 0.80f, 0.72f, 0.72f, 0.70f, 0.52f, 0.62f, 0.30f, 0.50f, 0.20f,
                0.38f, 0.30f, 0.30f, 0.52f, 0.28f, 0.72f), Color.clear);
            FillCircle(px, w, h, 0.50f, 0.52f, 0.09f, c);
        }

        private static void IconRing(Color[] px, int w, int h)
        {
            var c = Color.white;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w - 0.5f;
                    float dy = (y + 0.5f) / h - 0.36f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy * 1.25f);
                    if (d > 0.17f && d < 0.29f) px[y * w + x] = c;
                }
            }
            FillPoly(px, w, h, P(w, h, 0.50f, 0.94f, 0.60f, 0.80f, 0.50f, 0.66f, 0.40f, 0.80f), c);
        }

        private static void IconChest(Color[] px, int w, int h)
        {
            var c = Color.white;
            FillPoly(px, w, h, P(w, h, 0.18f, 0.22f, 0.82f, 0.22f, 0.82f, 0.62f, 0.18f, 0.62f), c);
            FillPoly(px, w, h, P(w, h, 0.18f, 0.62f, 0.24f, 0.80f, 0.76f, 0.80f, 0.82f, 0.62f), c);
            FillPoly(px, w, h, P(w, h, 0.18f, 0.40f, 0.82f, 0.40f, 0.82f, 0.45f, 0.18f, 0.45f), Color.clear);
            FillPoly(px, w, h, P(w, h, 0.46f, 0.30f, 0.54f, 0.30f, 0.54f, 0.54f, 0.46f, 0.54f), c);
            FillCircle(px, w, h, 0.50f, 0.46f, 0.045f, Color.clear);
        }

        private static void IconPotion(Color[] px, int w, int h)
        {
            var c = Color.white;
            FillPoly(px, w, h, P(w, h, 0.44f, 0.86f, 0.56f, 0.86f, 0.56f, 0.64f, 0.44f, 0.64f), c);
            FillCircle(px, w, h, 0.50f, 0.38f, 0.26f, c);
            FillPoly(px, w, h, P(w, h, 0.30f, 0.34f, 0.70f, 0.34f, 0.66f, 0.18f, 0.34f, 0.18f), c);
            FillEllipse(px, w, h, new Vector2(0.50f * w, 0.30f * h), new Vector2(0.17f * w, 0.12f * h), Color.clear);
            FillPoly(px, w, h, P(w, h, 0.44f, 0.96f, 0.56f, 0.96f, 0.56f, 0.90f, 0.44f, 0.90f), c);
        }

        private static void IconCube(Color[] px, int w, int h)
        {
            var c = Color.white;
            FillPoly(px, w, h, P(w, h, 0.50f, 0.88f, 0.82f, 0.68f, 0.50f, 0.52f, 0.18f, 0.68f), c);
            FillPoly(px, w, h, P(w, h, 0.18f, 0.66f, 0.50f, 0.50f, 0.50f, 0.14f, 0.18f, 0.32f), c);
            FillPoly(px, w, h, P(w, h, 0.82f, 0.66f, 0.50f, 0.50f, 0.50f, 0.14f, 0.82f, 0.32f), c);
            FillPoly(px, w, h, P(w, h, 0.50f, 0.82f, 0.74f, 0.68f, 0.50f, 0.54f, 0.26f, 0.68f), Color.clear);
        }

        private static void IconCrystal(Color[] px, int w, int h)
        {
            var c = Color.white;
            FillPoly(px, w, h, P(w, h, 0.50f, 0.94f, 0.70f, 0.62f, 0.58f, 0.16f, 0.42f, 0.16f, 0.30f, 0.62f), c);
            FillPoly(px, w, h, P(w, h, 0.50f, 0.94f, 0.50f, 0.30f, 0.30f, 0.62f), Color.clear);
            FillPoly(px, w, h, P(w, h, 0.50f, 0.94f, 0.70f, 0.62f, 0.50f, 0.44f), new Color(1f, 1f, 1f, 0.35f));
        }

        private static void IconCoin(Color[] px, int w, int h)
        {
            var c = Color.white;
            FillCircle(px, w, h, 0.5f, 0.5f, 0.36f, c);
            FillCircle(px, w, h, 0.5f, 0.5f, 0.30f, Color.clear);
            FillCircle(px, w, h, 0.5f, 0.5f, 0.21f, c);
            FillPoly(px, w, h, P(w, h, 0.47f, 0.62f, 0.53f, 0.62f, 0.53f, 0.38f, 0.47f, 0.38f), Color.clear);
        }

        private static Texture2D Downsample(Color[] src, int srcSize, int dstSize)
        {
            int factor = srcSize / dstSize;
            var tex = new Texture2D(dstSize, dstSize, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var dst = new Color[dstSize * dstSize];
            for (int y = 0; y < dstSize; y++)
            {
                for (int x = 0; x < dstSize; x++)
                {
                    float a = 0f;
                    Color c = Color.clear;
                    for (int sy = 0; sy < factor; sy++)
                    {
                        for (int sx = 0; sx < factor; sx++)
                        {
                            var s = src[(y * factor + sy) * srcSize + x * factor + sx];
                            c += new Color(s.r * s.a, s.g * s.a, s.b * s.a, s.a);
                            a += s.a;
                        }
                    }
                    int n = factor * factor;
                    if (a > 0.0001f)
                    {
                        c /= a;
                        c.a = a / n;
                    }
                    else c = Color.clear;
                    dst[y * dstSize + x] = c;
                }
            }
            tex.SetPixels(dst);
            tex.Apply();
            return tex;
        }

        // ------------------------------------------------------------------ desenho

        private void DrawRect(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = Color.white;
        }

        private void DrawTex(Rect r, Texture2D tex, Color tint)
        {
            if (tex == null) return;
            GUI.color = tint;
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }

        private void DrawRound(Rect r, Color c, float radius = CornerRad)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            float rad = Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f);
            if (rad <= 0.5f)
            {
                DrawRect(r, c);
                return;
            }

            DrawRect(new Rect(r.x + rad, r.y, r.width - rad * 2f, r.height), c);
            DrawRect(new Rect(r.x, r.y + rad, rad, r.height - rad * 2f), c);
            DrawRect(new Rect(r.xMax - rad, r.y + rad, rad, r.height - rad * 2f), c);
            DrawTex(new Rect(r.x, r.y, rad, rad), _cornerTL, c);
            DrawTex(new Rect(r.xMax - rad, r.y, rad, rad), _cornerTR, c);
            DrawTex(new Rect(r.x, r.yMax - rad, rad, rad), _cornerBL, c);
            DrawTex(new Rect(r.xMax - rad, r.yMax - rad, rad, rad), _cornerBR, c);
        }

        private void RoundFrame(Rect r, Color border, float thickness, Color fill, float radius = CornerRad)
        {
            DrawRound(r, border, radius);
            DrawRound(new Rect(r.x + thickness, r.y + thickness, r.width - thickness * 2f, r.height - thickness * 2f),
                fill, Mathf.Max(2f, radius - thickness));
        }

        private void Frame(Rect r, Color edge, float t)
        {
            DrawRect(new Rect(r.x, r.y, r.width, t), edge);
            DrawRect(new Rect(r.x, r.yMax - t, r.width, t), edge);
            DrawRect(new Rect(r.x, r.y, t, r.height), edge);
            DrawRect(new Rect(r.xMax - t, r.y, t, r.height), edge);
        }

        private void LabelShadow(Rect r, string text, GUIStyle style, Vector2 offset)
        {
            var prev = style.normal.textColor;
            style.normal.textColor = new Color(0.03f, 0.02f, 0.01f, 0.9f);
            GUI.Label(new Rect(r.x + offset.x, r.y + offset.y, r.width, r.height), text, style);
            style.normal.textColor = prev;
            GUI.Label(r, text, style);
        }

        private void DrawDiamond(Vector2 center, float size, Color tint)
        {
            DrawTex(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), _diamond, tint);
        }

        private void DrawOpenButton()
        {
            var rect = new Rect(Screen.width - 196f, 14f, 182f, 38f);
            bool hover = rect.Contains(Event.current.mousePosition);
            DrawRound(rect, hover ? Gold : GoldDim, 6f);
            DrawRound(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), new Color(0.06f, 0.05f, 0.04f, 0.98f), 5f);
            DrawDiamond(new Vector2(rect.x + 18f, rect.center.y), 12f, Gold);
            _btnStyle.normal.textColor = hover ? GoldBright : Gold;
            GUI.Label(rect, "INVENTÁRIO  [I]", _btnStyle);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) _isOpen = true;
        }

        private void DrawWindow()
        {
            var panel = new Rect(24f, 22f, BaseWidth - 48f, BaseHeight - 44f);

            _hoverSlot = -1;
            _hoverItem = null;
            _hoverEmptySlot = null;

            // Brilho e moldura dourada dupla
            DrawTex(new Rect(panel.x - 40f, panel.y - 40f, panel.width + 80f, panel.height + 80f), _glow,
                new Color(0.68f, 0.46f, 0.14f, 0.45f));
            DrawRound(new Rect(panel.x - 4f, panel.y - 4f, panel.width + 8f, panel.height + 8f), new Color(0.16f, 0.11f, 0.04f, 1f), 20f);
            DrawRound(new Rect(panel.x - 1f, panel.y - 1f, panel.width + 2f, panel.height + 2f), Gold, 18f);
            DrawRound(panel, PanelDark, 17f);
            DrawRound(new Rect(panel.x + 7f, panel.y + 7f, panel.width - 14f, panel.height - 14f), new Color(0.12f, 0.085f, 0.035f, 0.85f), 13f);
            DrawRound(new Rect(panel.x + 9f, panel.y + 9f, panel.width - 18f, panel.height - 18f), PanelDark, 12f);

            // Cantos ornamentados
            DrawDiamond(new Vector2(panel.x, panel.y), 42f, Gold);
            DrawDiamond(new Vector2(panel.xMax, panel.y), 42f, Gold);
            DrawDiamond(new Vector2(panel.x, panel.yMax), 42f, Gold);
            DrawDiamond(new Vector2(panel.xMax, panel.yMax), 42f, Gold);
            DrawDiamond(new Vector2(panel.x, panel.center.y), 24f, GoldDim);
            DrawDiamond(new Vector2(panel.xMax, panel.center.y), 24f, GoldDim);

            DrawToolsLineSeparator(panel);

            DrawHeader(panel);
            DrawCloseButton();

            DrawEquipmentPane();
            DrawItemPane();

            DrawTooltip();
        }

        // Separador vertical entre equipamento e grade.
        private void DrawToolsLineSeparator(Rect panel)
        {
            float x = 678f;
            DrawRect(new Rect(x - 1f, panel.y + 92f, 2f, panel.height - 112f), new Color(0.10f, 0.07f, 0.03f, 1f));
            DrawRect(new Rect(x, panel.y + 92f, 1f, panel.height - 112f), GoldDim);
            DrawDiamond(new Vector2(x, panel.y + 92f), 16f, GoldDim);
            DrawDiamond(new Vector2(x, panel.yMax - 20f), 16f, GoldDim);
        }

        private void DrawHeader(Rect panel)
        {
            var banner = new Rect(panel.center.x - 214f, panel.y - 8f, 428f, 96f);
            DrawTex(new Rect(banner.x - 40f, banner.y - 40f, banner.width + 80f, banner.height + 80f), _glow,
                new Color(0.72f, 0.48f, 0.14f, 0.55f));
            DrawRound(banner, Gold, 18f);
            DrawRound(new Rect(banner.x + 3f, banner.y + 3f, banner.width - 6f, banner.height - 6f), new Color(0.22f, 0.03f, 0.02f, 1f), 16f);
            DrawRound(new Rect(banner.x + 7f, banner.y + 7f, banner.width - 14f, banner.height - 14f), RedBright, 13f);
            DrawRound(new Rect(banner.x + 11f, banner.y + 11f, banner.width - 22f, (banner.height - 22f) * 0.52f), new Color(0.72f, 0.16f, 0.09f, 1f), 10f);

            _titleStyle.normal.textColor = GoldBright;
            LabelShadow(new Rect(banner.x, banner.y + 16f, banner.width, 54f), "INVENTÁRIO", _titleStyle, new Vector2(2f, 3f));

            // Asas douradas ladeando o estandarte
            DrawTex(new Rect(banner.x - 158f, banner.y + 4f, 150f, 82f), _icons["wing"], new Color(1f, 0.84f, 0.44f, 0.95f));
            DrawTex(new Rect(banner.xMax + 8f, banner.y + 4f, 150f, 82f), _icons["wing"], new Color(1f, 0.84f, 0.44f, 0.95f));

            DrawDiamond(new Vector2(banner.center.x, banner.yMax + 2f), 26f, Gold);
            DrawDiamond(new Vector2(banner.center.x, banner.yMax + 2f), 12f, GoldBright);

            // Linha sob o cabeçalho
            DrawRect(new Rect(panel.x + 30f, panel.y + 96f, panel.width - 60f, 1f), new Color(0.32f, 0.23f, 0.09f, 1f));
            DrawRect(new Rect(panel.x + 30f, panel.y + 97f, panel.width - 60f, 1f), new Color(0.10f, 0.07f, 0.03f, 1f));
        }

        private void DrawCloseButton()
        {
            var rect = new Rect(BaseWidth - 84f, 30f, 46f, 46f);
            bool hover = rect.Contains(Event.current.mousePosition);
            DrawRound(rect, hover ? GoldBright : Gold, 8f);
            DrawRound(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), hover ? new Color(0.46f, 0.08f, 0.05f, 1f) : RedDeep, 7f);
            _closeStyle.normal.textColor = hover ? GoldBright : new Color(0.94f, 0.74f, 0.38f);
            GUI.Label(rect, "X", _closeStyle);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) _isOpen = false;
        }

        private void DrawEquipmentPane()
        {
            var pane = new Rect(40f, 128f, 620f, BaseHeight - 128f - 30f);
            RoundFrame(pane, new Color(0.26f, 0.19f, 0.08f, 1f), 2f, new Color(0.045f, 0.039f, 0.034f, 1f), 16f);

            _capStyle.normal.textColor = GoldDim;
            GUI.Label(new Rect(pane.x + 22f, pane.y + 10f, 240f, 18f), "EQUIPAMENTO", _capStyle);

            // Emblema circular atrás dos slots
            var center = new Vector2(pane.center.x, pane.y + 322f);
            DrawTex(new Rect(center.x - 250f, center.y - 250f, 500f, 500f), _glow, new Color(0.55f, 0.38f, 0.14f, 0.28f));
            DrawTex(new Rect(center.x - 242f, center.y - 242f, 484f, 484f), _ring, new Color(0.92f, 0.70f, 0.30f, 0.40f));
            DrawTex(new Rect(center.x - 166f, center.y - 166f, 332f, 332f), _ring, new Color(0.92f, 0.70f, 0.30f, 0.16f));

            DrawDiamond(new Vector2(center.x, pane.y + 132f), 30f, new Color(1f, 0.86f, 0.46f, 0.95f));
            DrawDiamond(new Vector2(center.x, pane.y + 330f), 34f, new Color(1f, 0.86f, 0.46f, 0.95f));
            DrawDiamond(new Vector2(center.x, pane.y + 600f), 30f, new Color(1f, 0.86f, 0.46f, 0.95f));

            DrawSlot(new Rect(262f, 152f, 176f, 176f), 0);
            DrawSlot(new Rect(137f, 362f, 156f, 156f), 1);
            DrawSlot(new Rect(407f, 362f, 156f, 156f), 2);
            DrawSlot(new Rect(205f, 548f, 140f, 140f), 3);
            DrawSlot(new Rect(355f, 548f, 140f, 140f), 4);
        }

        private void DrawSlot(Rect rect, int index)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            var item = _equipped[index];
            var accent = item != null ? new Color(item.tint.r, item.tint.g, item.tint.b, 0.9f) : GoldDim;

            if (hover || item != null)
                DrawTex(new Rect(rect.x - 26f, rect.y - 26f, rect.width + 52f, rect.height + 52f), _glow,
                    new Color(0.72f, 0.50f, 0.16f, hover ? 0.47f : 0.26f));

            DrawRound(rect, hover ? GoldBright : accent, 12f);
            DrawRound(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f), new Color(0.075f, 0.065f, 0.055f, 1f), 10f);
            DrawRound(new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f), new Color(0.045f, 0.039f, 0.034f, 0.9f), 9f);

            float iconSize = rect.height * (item != null ? 0.58f : 0.56f);
            var iconRect = new Rect(rect.x + (rect.width - iconSize) * 0.5f, rect.y + rect.height * 0.06f, iconSize, iconSize);
            var tint = item != null ? item.tint : new Color(0.38f, 0.35f, 0.30f, 0.85f);
            if (item != null)
                DrawTex(new Rect(iconRect.x - 16f, iconRect.y - 16f, iconRect.width + 32f, iconRect.height + 32f), _glow,
                    new Color(item.tint.r, item.tint.g, item.tint.b, 0.30f));
            DrawTex(iconRect, _icons[item != null ? item.icon : DefaultIcon(index)], tint);

            _slotStyle.normal.textColor = item != null ? Gold : InkDim;
            var labelRect = new Rect(rect.x, rect.yMax - 30f, rect.width, 22f);
            GUI.Label(labelRect, SlotNames[index], _slotStyle);

            if (hover)
            {
                _hoverSlot = index;
                if (item != null) _hoverItem = item;
                else _hoverEmptySlot = SlotNames[index];
            }

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                Unequip(index);
        }

        private static string DefaultIcon(int slot)
        {
            if (slot == 0) return "wing";
            if (slot == 1) return "sword";
            if (slot == 2) return "shield";
            return "ring";
        }

        private void DrawItemPane()
        {
            var pane = new Rect(692f, 128f, BaseWidth - 692f - 40f, BaseHeight - 128f - 30f);
            RoundFrame(pane, new Color(0.26f, 0.19f, 0.08f, 1f), 2f, new Color(0.045f, 0.039f, 0.034f, 1f), 16f);

            const float tabW = 146f;
            const float tabGap = 8f;
            for (int i = 0; i < TabNames.Length; i++)
            {
                var rect = new Rect(pane.x + 10f + i * (tabW + tabGap), pane.y + 10f, tabW, 46f);
                bool active = _tab == i;
                bool hover = rect.Contains(Event.current.mousePosition);

                if (active)
                    DrawTex(new Rect(rect.x - 20f, rect.y - 20f, rect.width + 40f, rect.height + 40f), _glow,
                        new Color(0.72f, 0.50f, 0.16f, 0.55f));

                DrawRound(rect, active ? Gold : (hover ? new Color(0.44f, 0.34f, 0.16f) : new Color(0.22f, 0.19f, 0.14f)), 8f);
                DrawRound(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f),
                    active ? new Color(0.28f, 0.19f, 0.06f, 1f) : new Color(0.09f, 0.082f, 0.07f, 1f), 7f);
                if (active)
                    DrawTex(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), _gradV, Color.white);

                string icon = i == 0 ? "chest" : (i == 1 ? "potion" : "cube");
                Color iconTint = active ? GoldBright : (i == 1 ? new Color(0.86f, 0.36f, 0.32f) : new Color(0.62f, 0.68f, 0.78f));
                DrawTex(new Rect(rect.x + 11f, rect.y + 10f, 26f, 26f), _icons[icon], iconTint);

                GUI.Label(new Rect(rect.x + 42f, rect.y, rect.width - 50f, rect.height),
                    TabNames[i], active ? _tabActiveStyle : _tabStyle);
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) _tab = i;
            }

            var grid = new Rect(pane.x + 10f, pane.y + 70f, pane.width - 20f, pane.height - 120f);
            const float cellW = 68f;
            const float cellH = 82f;
            const float gap = 8f;

            int shown = 0;
            for (int i = 0; i < _bag.Count && shown < MaxItems; i++)
            {
                var item = _bag[i];
                if (item.tab != _tab) continue;

                int col = shown % 6;
                int row = shown / 6;
                var cell = new Rect(grid.x + col * (cellW + gap), grid.y + row * (cellH + gap), cellW, cellH);
                if (cell.yMax > grid.yMax + 10f) break;
                DrawCell(cell, item);
                shown++;
            }

            // Células vazias completam a grade
            int total = Mathf.Min(MaxItems, 30);
            for (int i = shown; i < total; i++)
            {
                int col = i % 6;
                int row = i / 6;
                var cell = new Rect(grid.x + col * (cellW + gap), grid.y + row * (cellH + gap), cellW, cellH);
                if (cell.yMax > grid.yMax + 10f) break;
                DrawEmptyCell(cell);
            }

            if (shown == 0)
            {
                _hintStyle.normal.textColor = new Color(0.40f, 0.37f, 0.31f);
                GUI.Label(new Rect(grid.x, grid.yMax - 2f, grid.width, 24f), "Nada aqui", _hintStyle);
            }
        }

        private void DrawCell(Rect rect, ItemDef item)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            if (hover)
                DrawTex(new Rect(rect.x - 18f, rect.y - 18f, rect.width + 36f, rect.height + 36f), _glow,
                    new Color(0.72f, 0.50f, 0.16f, 0.50f));

            DrawRound(rect, hover ? GoldBright : new Color(0.24f, 0.20f, 0.14f), 9f);
            DrawRound(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width - 3f, rect.height - 3f), CellDark, 8f);

            // reflexo superior sutil
            DrawTex(new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height * 0.45f), _gradV,
                new Color(1f, 0.92f, 0.70f, hover ? 0.30f : 0.18f));

            float iconSize = 42f;
            var iconRect = new Rect(rect.center.x - iconSize * 0.5f, rect.y + (rect.height - iconSize) * 0.5f - 4f, iconSize, iconSize);
            DrawTex(new Rect(iconRect.x - 10f, iconRect.y - 10f, iconRect.width + 20f, iconRect.height + 20f), _glow,
                new Color(item.tint.r, item.tint.g, item.tint.b, 0.35f));
            DrawTex(iconRect, _icons[item.icon], item.tint);

            if (item.count > 1)
            {
                _countStyle.normal.textColor = GoldBright;
                GUI.Label(new Rect(rect.x + 2f, rect.yMax - 22f, rect.width - 8f, 18f), "x" + item.count, _countStyle);
            }

            if (hover)
            {
                _hoverItem = item;
                _hoverSlot = -1;
            }

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
            {
                if (item.slot >= 0) Equip(item);
                else Use(item);
            }
        }

        private void DrawEmptyCell(Rect rect)
        {
            DrawRound(rect, CellEdge, 9f);
            DrawRound(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width - 3f, rect.height - 3f), new Color(0.052f, 0.047f, 0.042f, 1f), 8f);
            DrawTex(new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height * 0.45f), _gradV, new Color(1f, 0.92f, 0.70f, 0.10f));
        }

        private void DrawTooltip()
        {
            if (_hoverItem == null && _hoverSlot < 0) return;

            var mouse = Event.current.mousePosition;
            const float w = 280f;
            const float h = 96f;
            var rect = new Rect(mouse.x + 22f, mouse.y + 20f, w, h);
            if (rect.xMax > BaseWidth - 30f) rect.x = mouse.x - w - 22f;
            if (rect.yMax > BaseHeight - 26f) rect.y = mouse.y - h - 20f;

            DrawRound(new Rect(rect.x - 3f, rect.y - 3f, rect.width + 6f, rect.height + 6f), Gold, 10f);
            DrawRound(rect, new Color(0.045f, 0.039f, 0.034f, 0.99f), 8f);

            if (_hoverItem != null)
            {
                var item = _hoverItem;
                GUI.Label(new Rect(rect.x + 14f, rect.y + 10f, w - 28f, 22f), item.name, _tipNameStyle);
                string sub = item.slot >= 0 ? SlotNames[item.slot] : (item.tab == 1 ? "CONSUMÍVEL" : "OUTROS");
                _tipSubStyle.normal.textColor = GoldDim;
                GUI.Label(new Rect(rect.x + 14f, rect.y + 34f, w - 28f, 16f), sub, _tipSubStyle);

                _tipBodyStyle.normal.textColor = InkDim;
                _tipBodyStyle.wordWrap = true;
                GUI.Label(new Rect(rect.x + 14f, rect.y + 52f, w - 28f, 22f), item.desc, _tipBodyStyle);
                _tipBodyStyle.wordWrap = false;

                string hint = item.slot >= 0 ? "Clique para equipar" : (item.tab == 1 ? "Clique para usar" : "Sem uso no momento");
                var prevColor = _tipSubStyle.normal.textColor;
                _tipSubStyle.normal.textColor = new Color(0.50f, 0.46f, 0.38f);
                GUI.Label(new Rect(rect.x + 14f, rect.y + h - 24f, w - 28f, 18f), hint, _tipSubStyle);
                _tipSubStyle.normal.textColor = prevColor;
            }
            else
            {
                GUI.Label(new Rect(rect.x + 14f, rect.y + 12f, w - 28f, 22f), _hoverEmptySlot, _tipNameStyle);
                _tipSubStyle.normal.textColor = GoldDim;
                GUI.Label(new Rect(rect.x + 14f, rect.y + 38f, w - 28f, 18f), "Slot vazio", _tipSubStyle);
                _tipSubStyle.normal.textColor = new Color(0.50f, 0.46f, 0.38f);
                GUI.Label(new Rect(rect.x + 14f, rect.y + 60f, w - 28f, 18f), "Equipe um item pela grade", _tipSubStyle);
            }
        }
    }
}
