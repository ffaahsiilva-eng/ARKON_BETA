using System.Collections.Generic;
using UnityEngine;

namespace Arkon
{
    /// <summary>
    /// Inventário em papel-doll: slots de equipamento à esquerda, grade de itens à direita.
    /// Toda a arte é gerada em tempo de execução (ícones, moldura e emblema), sem assets externos.
    /// Slots reservados: Asa, Arma, Escudo, Anel 1 e Anel 2 (implementação futura).
    /// </summary>
    public class InventoryUI : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.I;

        private const float BaseWidth = 1080f;
        private const float BaseHeight = 664f;

        private static readonly string[] Slots = { "ASA", "ARMA", "ESCUDO", "ANEL 1", "ANEL 2" };
        private static readonly string[] Tabs = { "Itens", "Consumíveis", "Outros" };

        private static readonly Color Gold = new Color(1f, 0.79f, 0.32f);
        private static readonly Color GoldBright = new Color(1f, 0.92f, 0.62f);
        private static readonly Color GoldDim = new Color(0.52f, 0.36f, 0.13f);
        private static readonly Color PanelDark = new Color(0.045f, 0.040f, 0.038f, 0.985f);
        private static readonly Color CellDark = new Color(0.058f, 0.052f, 0.048f, 0.92f);
        private static readonly Color InkDim = new Color(0.58f, 0.55f, 0.49f);

        private bool _isOpen;
        private int _tab;
        private int _hoverSlot = -1;

        private Texture2D _white;
        private Texture2D _glow;
        private Texture2D _diamond;
        private Texture2D _ring;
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

        private void OnDestroy()
        {
            DestroyTex(ref _white);
            DestroyTex(ref _glow);
            DestroyTex(ref _diamond);
            DestroyTex(ref _ring);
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

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey) || Input.GetKeyDown(KeyCode.Tab))
                _isOpen = !_isOpen;
            else if (_isOpen && Input.GetKeyDown(KeyCode.Escape))
                _isOpen = false;
        }

        private void OnGUI()
        {
            EnsureArt();

            if (!_isOpen)
            {
                DrawOpenButton();
                return;
            }

            float s = Mathf.Clamp(Screen.height / 900f, 0.5f, 1.55f);
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.01f, 0.01f, 0.01f, 0.64f));

            var prev = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(
                new Vector3((Screen.width - BaseWidth * s) * 0.5f, (Screen.height - BaseHeight * s) * 0.5f, 0f),
                Quaternion.identity,
                new Vector3(s, s, 1f));
            DrawWindow();
            GUI.matrix = prev;
        }

        // ------------------------------------------------------------------ arte gerada

        private void EnsureArt()
        {
            if (_white != null) return;

            _white = SolidTex(Color.white);
            _glow = RadialTex(128);
            _diamond = DiamondTex(64);
            _ring = RingTex(256);
            _icons["wing"] = IconTex(IconWing);
            _icons["sword"] = IconTex(IconSword);
            _icons["shield"] = IconTex(IconShield);
            _icons["ring"] = IconTex(IconRing);

            _titleStyle = MakeStyle(30, FontStyle.Bold, TextAnchor.MiddleCenter, GoldBright);
            _capStyle = MakeStyle(11, FontStyle.Bold, TextAnchor.MiddleLeft, GoldDim);
            _slotStyle = MakeStyle(12, FontStyle.Bold, TextAnchor.MiddleCenter, InkDim);
            _tabStyle = MakeStyle(15, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.70f, 0.66f, 0.58f));
            _tabActiveStyle = MakeStyle(15, FontStyle.Bold, TextAnchor.MiddleCenter, GoldBright);
            _btnStyle = MakeStyle(13, FontStyle.Bold, TextAnchor.MiddleCenter, Gold);
            _hintStyle = MakeStyle(11, FontStyle.Normal, TextAnchor.MiddleCenter, InkDim);
            _tipNameStyle = MakeStyle(13, FontStyle.Bold, TextAnchor.MiddleLeft, GoldBright);
            _tipSubStyle = MakeStyle(11, FontStyle.Normal, TextAnchor.MiddleLeft, InkDim);
        }

        private static GUIStyle MakeStyle(int size, FontStyle font, TextAnchor anchor, Color color)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                fontStyle = font,
                alignment = anchor,
                wordWrap = false,
                clipping = TextClipping.Clip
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
            // penas da asa esquerda
            FillPoly(px, w, h, P(w, h, 0.46f, 0.54f, 0.34f, 0.66f, 0.22f, 0.62f, 0.42f, 0.50f), c);
            FillPoly(px, w, h, P(w, h, 0.46f, 0.48f, 0.30f, 0.54f, 0.14f, 0.44f, 0.42f, 0.44f), c);
            FillPoly(px, w, h, P(w, h, 0.46f, 0.42f, 0.32f, 0.40f, 0.18f, 0.28f, 0.44f, 0.36f), c);
            FillPoly(px, w, h, P(w, h, 0.46f, 0.36f, 0.36f, 0.30f, 0.26f, 0.20f, 0.46f, 0.28f), c);
            // penas da asa direita (espelhadas)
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
                    float dy = (y + 0.5f) / h - 0.44f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy * 0.92f);
                    if (d > 0.18f && d < 0.30f) px[y * w + x] = c;
                }
            }
            FillPoly(px, w, h, P(w, h, 0.50f, 0.84f, 0.60f, 0.74f, 0.50f, 0.62f, 0.40f, 0.74f), c);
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
            GUI.color = tint;
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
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
            var rect = new Rect(Screen.width - 186f, 14f, 172f, 36f);
            bool hover = rect.Contains(Event.current.mousePosition);
            DrawRect(rect, hover ? new Color(0.16f, 0.12f, 0.06f, 0.97f) : new Color(0.07f, 0.06f, 0.05f, 0.95f));
            Frame(rect, hover ? GoldBright : GoldDim, 2f);
            DrawTex(new Rect(rect.x + 8f, rect.y + 16f, 8f, 8f), _diamond, Gold);
            _btnStyle.normal.textColor = hover ? GoldBright : Gold;
            GUI.Label(rect, "INVENTÁRIO  [I]", _btnStyle);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) _isOpen = true;
        }

        private void DrawWindow()
        {
            var panel = new Rect(0f, 0f, BaseWidth, BaseHeight);

            DrawTex(new Rect(-26f, -26f, BaseWidth + 52f, BaseHeight + 52f), _glow, new Color(0.55f, 0.38f, 0.10f, 0.55f));
            DrawRect(new Rect(-4f, -4f, BaseWidth + 8f, BaseHeight + 8f), new Color(0.30f, 0.20f, 0.06f, 1f));
            DrawRect(new Rect(-2f, -2f, BaseWidth + 4f, BaseHeight + 4f), Gold);
            DrawRect(panel, PanelDark);
            Frame(new Rect(8f, 8f, BaseWidth - 16f, BaseHeight - 16f), new Color(0.26f, 0.18f, 0.07f, 1f), 2f);

            DrawDiamond(new Vector2(0f, 0f), 46f, Gold);
            DrawDiamond(new Vector2(BaseWidth, 0f), 46f, Gold);
            DrawDiamond(new Vector2(0f, BaseHeight), 46f, Gold);
            DrawDiamond(new Vector2(BaseWidth, BaseHeight), 46f, Gold);

            // cabeçalho
            DrawRect(new Rect(8f, 70f, BaseWidth - 16f, 2f), new Color(0.20f, 0.14f, 0.05f, 1f));
            DrawRect(new Rect(8f, 70f, BaseWidth - 16f, 1f), GoldDim);
            DrawDiamond(new Vector2(BaseWidth * 0.5f, 71f), 30f, Gold);
            DrawDiamond(new Vector2(BaseWidth * 0.5f, 71f), 14f, GoldBright);

            DrawRect(new Rect(BaseWidth * 0.5f - 330f, 36f, 176f, 1f), GoldDim);
            DrawRect(new Rect(BaseWidth * 0.5f + 154f, 36f, 176f, 1f), GoldDim);
            DrawDiamond(new Vector2(BaseWidth * 0.5f - 334f, 36f), 12f, Gold);
            DrawDiamond(new Vector2(BaseWidth * 0.5f + 334f, 36f), 12f, Gold);
            DrawDiamond(new Vector2(BaseWidth * 0.5f - 154f, 36f), 9f, Gold);
            DrawDiamond(new Vector2(BaseWidth * 0.5f + 154f, 36f), 9f, Gold);

            _titleStyle.normal.textColor = GoldBright;
            LabelShadow(new Rect(0f, 6f, BaseWidth, 58f), "INVENTÁRIO", _titleStyle, new Vector2(2f, 2f));

            DrawCloseButton();

            // coluna de equipamento
            DrawRect(new Rect(10f, 80f, 462f, BaseHeight - 90f), new Color(0.062f, 0.054f, 0.046f, 1f));
            Frame(new Rect(10f, 80f, 462f, BaseHeight - 90f), new Color(0.20f, 0.145f, 0.06f, 1f), 1f);
            DrawRect(new Rect(474f, 80f, 3f, BaseHeight - 90f), new Color(0.22f, 0.16f, 0.06f, 1f));
            DrawRect(new Rect(477f, 80f, 1f, BaseHeight - 90f), new Color(0.09f, 0.075f, 0.05f, 1f));

            _capStyle.normal.textColor = GoldDim;
            GUI.Label(new Rect(28f, 86f, 260f, 18f), "EQUIPAMENTO", _capStyle);

            DrawEmblem();

            _hoverSlot = -1;
            DrawSlot(new Rect(190f, 112f, 132f, 132f), 0, "wing");
            DrawSlot(new Rect(38f, 262f, 132f, 132f), 1, "sword");
            DrawSlot(new Rect(342f, 262f, 132f, 132f), 2, "shield");
            DrawSlot(new Rect(96f, 412f, 112f, 112f), 3, "ring");
            DrawSlot(new Rect(254f, 412f, 112f, 112f), 4, "ring");

            DrawTabs();
            DrawGrid();
            DrawTooltip();
        }

        private void DrawCloseButton()
        {
            var rect = new Rect(BaseWidth - 58f, 14f, 42f, 42f);
            bool hover = rect.Contains(Event.current.mousePosition);
            DrawRect(rect, new Color(0.24f, 0.045f, 0.03f, 1f));
            Frame(rect, hover ? GoldBright : new Color(0.62f, 0.36f, 0.12f), 2f);
            var style = GUI.skin.label;
            var prevAlign = style.alignment;
            style.alignment = TextAnchor.MiddleCenter;
            style.fontStyle = FontStyle.Bold;
            style.fontSize = 20;
            style.normal.textColor = hover ? GoldBright : new Color(0.86f, 0.62f, 0.30f);
            GUI.Label(rect, "X", style);
            style.alignment = prevAlign;
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) _isOpen = false;
        }

        private void DrawEmblem()
        {
            var center = new Vector2(244f, 322f);
            DrawTex(new Rect(center.x - 190f, center.y - 200f, 380f, 380f), _glow, new Color(0.70f, 0.46f, 0.14f, 0.60f));
            DrawTex(new Rect(center.x - 152f, center.y - 152f, 304f, 304f), _ring, new Color(0.92f, 0.70f, 0.30f, 0.55f));
            DrawDiamond(center, 34f, new Color(1f, 0.84f, 0.42f, 0.95f));
            DrawDiamond(center, 18f, new Color(1f, 0.96f, 0.72f, 1f));
        }

        private void DrawSlot(Rect rect, int index, string icon)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            DrawRect(rect, new Color(0.075f, 0.066f, 0.060f, 1f));
            Frame(rect, new Color(0.34f, 0.26f, 0.14f), 2f);
            if (hover)
                Frame(new Rect(rect.x - 3f, rect.y - 3f, rect.width + 6f, rect.height + 6f),
                    new Color(0.58f, 0.46f, 0.24f), 1f);

            float iconSize = rect.height * 0.62f;
            var iconRect = new Rect(rect.x + (rect.width - iconSize) * 0.5f, rect.y + rect.height * 0.06f, iconSize, iconSize);
            DrawTex(iconRect, _icons[icon], new Color(0.42f, 0.41f, 0.38f, 0.85f));

            _slotStyle.normal.textColor = InkDim;
            GUI.Label(new Rect(rect.x, rect.yMax - 28f, rect.width, 22f), Slots[index], _slotStyle);

            if (hover) _hoverSlot = index;
        }

        private void DrawTabs()
        {
            const float x0 = 500f;
            const float width = 178f;
            const float gap = 12f;
            for (int i = 0; i < Tabs.Length; i++)
            {
                var rect = new Rect(x0 + i * (width + gap), 88f, width, 44f);
                bool active = _tab == i;
                bool hover = rect.Contains(Event.current.mousePosition);

                if (active)
                    DrawTex(new Rect(rect.x - 14f, rect.y - 14f, rect.width + 28f, rect.height + 28f), _glow,
                        new Color(0.62f, 0.44f, 0.14f, 0.55f));

                DrawRect(rect, active ? new Color(0.20f, 0.14f, 0.05f, 1f) : new Color(0.07f, 0.065f, 0.06f, 1f));
                Frame(rect, active ? Gold : (hover ? new Color(0.48f, 0.38f, 0.20f) : new Color(0.24f, 0.20f, 0.14f)), 2f);

                GUI.Label(rect, Tabs[i], active ? _tabActiveStyle : _tabStyle);
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) _tab = i;
            }
        }

        private void DrawGrid()
        {
            const float cell = 84f;
            const float gap = 8f;
            const float x0 = 514f;
            const float y0 = 148f;

            for (int i = 0; i < 30; i++)
            {
                int col = i % 6;
                int row = i / 6;
                var rect = new Rect(x0 + col * (cell + gap), y0 + row * (cell + gap), cell, cell);
                DrawRect(rect, CellDark);
                Frame(rect, new Color(0.16f, 0.145f, 0.13f), 1f);
            }

            _hintStyle.normal.textColor = new Color(0.36f, 0.33f, 0.28f);
            GUI.Label(new Rect(500f, 604f, 570f, 24f), "Inventário vazio", _hintStyle);
        }

        private void DrawTooltip()
        {
            if (_hoverSlot < 0) return;

            var mouse = Event.current.mousePosition;
            const float w = 230f, h = 54f;
            var rect = new Rect(mouse.x + 18f, mouse.y + 18f, w, h);
            if (rect.xMax > BaseWidth - 10f) rect.x = mouse.x - w - 18f;
            if (rect.yMax > BaseHeight - 10f) rect.y = mouse.y - h - 18f;

            DrawRect(rect, new Color(0.05f, 0.045f, 0.04f, 0.98f));
            Frame(rect, Gold, 1f);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 8f, w - 24f, 22f), Slots[_hoverSlot], _tipNameStyle);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 30f, w - 24f, 20f), "Vazio · aguardando implementação", _tipSubStyle);
        }
    }
}
