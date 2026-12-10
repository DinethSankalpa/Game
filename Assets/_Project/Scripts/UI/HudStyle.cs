using System.Collections.Generic;
using UnityEngine;

namespace Subject22.UI
{
    /// <summary>
    /// One look for every on-screen element (TODO U1): the fonts, the colours, and small generated textures
    /// (icons, rings, vignettes, brush stripes) used by the HUD, prompts, subtitles, tutorial cards and banners.
    /// Inspired by Far Cry Primal: warm off-white text, a saturated gold for highlights, thin bars, soft shadows,
    /// and a condensed bold face for titles.
    ///
    /// Fonts: Barlow and Barlow Condensed (SIL Open Font License, Resources/Fonts, licence beside them).
    /// Everything scales with the screen height (1080p = 1). In text, *word* is drawn gold (see <see cref="Rich"/>).
    /// </summary>
    public static class HudStyle
    {
        public static readonly Color Gold = new Color(0.98f, 0.77f, 0.1f);
        public static readonly Color Cream = new Color(0.97f, 0.95f, 0.9f);
        public static readonly Color Dim = new Color(0.78f, 0.76f, 0.71f);
        public static readonly Color Danger = new Color(0.92f, 0.22f, 0.16f);
        public static readonly Color Shadow = new Color(0f, 0f, 0f, 0.75f);
        public const string GoldHex = "#F9C41A";

        /// <summary>
        /// Everything on screen a little bigger than first designed (play-test: the text and the logo were hard to
        /// read). Text sized straight from the screen height multiplies by it too.
        /// </summary>
        public const float Boost = 1.15f;

        /// <summary>Screen scale: 1.15 at 1080 lines (see <see cref="Boost"/>), never below 0.8.</summary>
        public static float S => Mathf.Max(0.8f, Screen.height / 1080f * Boost);

        static Font _body, _bodyBold, _title, _label;
        public static Font Body => _body ? _body : (_body = Load("Barlow-Medium"));
        public static Font BodyBold => _bodyBold ? _bodyBold : (_bodyBold = Load("Barlow-SemiBold"));
        public static Font Title => _title ? _title : (_title = Load("BarlowCondensed-Bold"));
        public static Font Label => _label ? _label : (_label = Load("BarlowCondensed-SemiBold"));

        static Font Load(string name)
        {
            var f = Resources.Load<Font>("Fonts/" + name);
            return f != null ? f : GUI.skin != null ? GUI.skin.font : null;
        }

        static readonly Dictionary<string, GUIStyle> _styles = new Dictionary<string, GUIStyle>();

        /// <summary>A cached label style. Size is in 1080p pixels and scaled to the screen.</summary>
        public static GUIStyle Style(Font font, float size, TextAnchor align, bool wrap = true)
        {
            int px = Mathf.RoundToInt(size * S);
            string key = (font != null ? font.name : "-") + px + align + wrap;
            if (_styles.TryGetValue(key, out var st) && st != null) return st;
            st = new GUIStyle(GUI.skin.label) { font = font, fontSize = px, alignment = align, wordWrap = wrap, richText = true, clipping = TextClipping.Overflow };
            st.padding = new RectOffset(0, 0, 0, 0);
            st.normal.textColor = Cream;
            _styles[key] = st;
            return st;
        }

        /// <summary>*word* becomes gold.</summary>
        public static string Rich(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('*') < 0) return text;
            var sb = new System.Text.StringBuilder();
            bool on = false;
            foreach (char ch in text)
            {
                if (ch == '*') { sb.Append(on ? "</color>" : $"<color={GoldHex}>"); on = !on; }
                else sb.Append(ch);
            }
            if (on) sb.Append("</color>");
            return sb.ToString();
        }

        /// <summary>Strips the rich-text tags (for the shadow pass, which must not be gold).</summary>
        static string Plain(string rich) => System.Text.RegularExpressions.Regex.Replace(rich, "<.*?>", "");

        /// <summary>Text with a soft shadow. *word* is gold.</summary>
        public static void Text(Rect r, string text, GUIStyle style, Color colour, float alpha = 1f)
        {
            if (string.IsNullOrEmpty(text)) return;
            string rich = Rich(text);
            var old = GUI.color;
            var oldC = style.normal.textColor;
            float o = Mathf.Max(1f, 1.6f * S);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.55f);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), Plain(rich), style);
            style.normal.textColor = colour;
            GUI.Label(r, rich, style);
            style.normal.textColor = oldC;
            GUI.color = old;
        }

        public static float Height(string text, GUIStyle style, float width) => style.CalcHeight(new GUIContent(Plain(Rich(text))), width);

        public static void Fill(Rect r, Color c) => Draw(r, Texture2D.whiteTexture, c);

        public static void Draw(Rect r, Texture t, Color c)
        {
            if (t == null) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = old;
        }

        // ------------------------------------------------------------------ generated textures

        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();

        static Texture2D Make(string key, int w, int h, System.Func<float, float, float> alpha)
        {
            if (_tex.TryGetValue(key, out var t) && t != null) return t;
            t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha((x + 0.5f) / w, (y + 0.5f) / h)));
            t.SetPixels(px);
            t.Apply();
            _tex[key] = t;
            return t;
        }

        static float Smooth(float d, float edge) => Mathf.Clamp01(0.5f - d / edge);   // d: signed distance (negative inside)

        /// <summary>A ring (outline circle); thickness as a fraction of the radius.</summary>
        public static Texture2D Ring(float thickness = 0.12f) => Make("ring" + thickness, 128, 128, (u, v) =>
        {
            float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            return Smooth(Mathf.Abs(d - (1f - thickness)) - thickness, 0.03f);
        });

        public static Texture2D Disc => Make("disc", 128, 128, (u, v) => Smooth(new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f - 0.97f, 0.03f));

        /// <summary>Dark (or tinted) edges, clear middle.</summary>
        public static Texture2D Vignette => Make("vignette", 256, 256, (u, v) =>
        {
            var p = new Vector2((u - 0.5f) * 2f, (v - 0.5f) * 2f);
            float d = Mathf.Pow(Mathf.Abs(p.x), 2.4f) + Mathf.Pow(Mathf.Abs(p.y), 2.4f);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1.6f, d));
        });

        /// <summary>A horizontal band that fades out at both ends (behind subtitles and hints).</summary>
        public static Texture2D Band => Make("band", 256, 32, (u, v) =>
            Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(u, 1f - u) * 4f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(v, 1f - v) * 3f)));

        /// <summary>A rough brush stroke (the gold streaks round an act title).</summary>
        public static Texture2D Brush => Make("brush", 512, 32, (u, v) =>
        {
            float ends = Mathf.Clamp01(Mathf.Min(u, 1f - u) * (6f + 4f * Mathf.PerlinNoise(v * 7f, 3f)));
            float rows = Mathf.PerlinNoise(u * 3f, v * 22f);
            float edge = Mathf.Clamp01(Mathf.Min(v, 1f - v) * 5f);
            return ends * edge * Mathf.SmoothStep(0.25f, 0.6f, rows + 0.2f);
        });

        /// <summary>A square rotated 45 degrees.</summary>
        public static Texture2D Diamond => Make("diamond", 64, 64, (u, v) => Smooth(Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f) - 0.47f, 0.03f));

        // Icons, drawn white on clear (tint them with Draw). Texture v runs bottom to top.
        public static Texture2D Heart => Make("heart", 96, 96, (u, v) =>
        {
            float x = (u - 0.5f) * 2.6f, y = (v - 0.45f) * 2.6f;
            float a = x * x + y * y - 1f;
            float f = a * a * a - x * x * y * y * y;
            return Mathf.Clamp01(-f * 18f);
        });

        public static Texture2D Bolt => Make("bolt", 96, 96, (u, v) =>
            Inside(new Vector2(u, v), new[] { new Vector2(0.58f, 0.97f), new Vector2(0.2f, 0.46f), new Vector2(0.47f, 0.46f),
                                              new Vector2(0.38f, 0.03f), new Vector2(0.8f, 0.56f), new Vector2(0.53f, 0.56f) }) ? 1f : 0f);

        public static Texture2D Drop => Make("drop", 96, 96, (u, v) =>
        {
            var p = new Vector2(u - 0.5f, v - 0.38f);
            if (p.magnitude < 0.3f) return 1f;
            return Inside(new Vector2(u, v), new[] { new Vector2(0.5f, 0.97f), new Vector2(0.22f, 0.45f), new Vector2(0.78f, 0.45f) }) ? 1f : 0f;
        });

        /// <summary>The "!" in a circle (tutorial hints).</summary>
        public static Texture2D Alert => Make("alert", 96, 96, (u, v) =>
        {
            var p = new Vector2(u - 0.5f, v - 0.5f);
            float d = p.magnitude * 2f;
            float ring = Smooth(Mathf.Abs(d - 0.88f) - 0.07f, 0.03f);
            bool bar = Mathf.Abs(p.x) < 0.055f && v > 0.4f && v < 0.78f;
            bool dot = new Vector2(u - 0.5f, v - 0.27f).magnitude < 0.065f;
            return Mathf.Max(ring, bar || dot ? 1f : 0f);
        });

        // ------------------------------------------------------------------ item icons (the Tab wheel)

        static readonly Dictionary<string, Texture2D> _lootIcons = new Dictionary<string, Texture2D>();

        /// <summary>Draw the same item artwork in the discovery feed and the inventory wheel.</summary>
        public static bool DrawItemIcon(Rect rect, Items.ItemDefinition item, bool selected = false, float alpha = 1f, bool available = true)
        {
            if (!_lootIcons.TryGetValue(item.name, out var supplied))
            {
                supplied = Resources.Load<Texture2D>("Icons/Loot/" + item.name);
                _lootIcons[item.name] = supplied;
            }
            var sprite = supplied == null ? item.Icon : null;
            var texture = supplied;
            if (texture == null && sprite == null) texture = ItemIcon(item.name);
            if (texture == null && sprite == null) return false;

            if (selected && available) Fill(rect, new Color(0.09f, 0.08f, 0.07f, 0.84f * alpha));
            var tint = available ? new Color(1f, 1f, 1f, alpha) : new Color(0.44f, 0.44f, 0.44f, alpha);
            if (sprite == null)
            {
                Draw(rect, texture, tint);
            }
            else
            {
                var tr = sprite.textureRect;
                var tex = sprite.texture;
                var old = GUI.color;
                GUI.color = tint;
                GUI.DrawTextureWithTexCoords(rect, tex, new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height));
                GUI.color = old;
            }
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLootIcons() => _lootIcons.Clear();

        /// <summary>
        /// An item's icon for the wheel: its own Sprite if it has one, else a picture in Resources/Icons named like the
        /// item asset (e.g. Assets/_Project/Resources/Icons/RustyKnife.png), else a generated silhouette for the weapons
        /// and the bandage. Null: no icon (the wheel shows the name).
        /// </summary>
        public static Texture2D ItemIcon(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return null;
            if (_icons.TryGetValue(itemName, out var cached))
            {
                if ((object)cached == null) return null;   // known: no icon
                if (cached != null) return cached;         // (a destroyed one, after leaving Play mode, is made again)
            }
            var tex = Resources.Load<Texture2D>("Icons/" + itemName) ?? GeneratedIcon(itemName);
            _icons[itemName] = tex;
            return tex;
        }
        static readonly System.Collections.Generic.Dictionary<string, Texture2D> _icons = new System.Collections.Generic.Dictionary<string, Texture2D>();

        static Texture2D GeneratedIcon(string n)
        {
            if (n == "CanOfFood") return Make("icon_food_can", 128, 128, (u, v) =>
            {
                float x = u - 0.5f;
                float body = Smooth(Mathf.Max(Mathf.Abs(x) - 0.24f, Mathf.Abs(v - 0.48f) - 0.24f), 0.015f);
                float rim = new Vector2(x / 0.24f, (v - 0.72f) / 0.10f).magnitude;
                float baseRim = new Vector2(x / 0.24f, (v - 0.24f) / 0.07f).magnitude;
                return Mathf.Max(body, Smooth(baseRim - 1f, 0.04f)) * (1f - 0.58f * Smooth(rim - 0.85f, 0.06f))
                    + 0.75f * Smooth(Mathf.Abs(rim - 0.95f) - 0.1f, 0.04f);
            });
            if (n == "Lantern") return Make("icon_lantern", 128, 128, (u, v) =>
            {
                var p = new Vector2(u, v);
                float x = Mathf.Abs(u - 0.5f);
                float cage = Smooth(Mathf.Max(Mathf.Abs(x - 0.18f) - 0.025f, Mathf.Abs(v - 0.44f) - 0.22f), 0.012f);
                float cap = Smooth(Mathf.Max(x - 0.24f, Mathf.Abs(Mathf.Abs(v - 0.44f) - 0.22f) - 0.038f), 0.012f);
                float handle = v > 0.68f ? Smooth(Mathf.Abs((p - new Vector2(0.5f, 0.68f)).magnitude - 0.13f) - 0.022f, 0.012f) : 0f;
                float flame = Smooth(new Vector2((u - 0.5f) * 1.5f, v - 0.42f).magnitude - 0.11f, 0.012f);
                return Mathf.Max(Mathf.Max(cage, cap), Mathf.Max(handle, flame));
            });
            if (n == "Binoculars") return Make("icon_binoculars", 128, 128, (u, v) =>
            {
                float x = Mathf.Abs(u - 0.5f);
                var p = new Vector2(x, v);
                float barrel = Smooth(Seg(p, new Vector2(0.14f, 0.67f), new Vector2(0.23f, 0.36f)) - 0.14f, 0.015f);
                float lens = Smooth((p - new Vector2(0.23f, 0.36f)).magnitude - 0.082f, 0.015f);
                float bridge = Smooth(Mathf.Max(x - 0.19f, Mathf.Abs(v - 0.56f) - 0.075f), 0.015f);
                return Mathf.Max(bridge, barrel * (1f - lens));
            });
            if (n.Contains("SwordBow")) return Make("icon_swordbow", 128, 128, (u, v) => Mathf.Max(BowShape(u, v), SwordShape(u, v, 0.8f)));
            if (n.Contains("Bow")) return Make("icon_bow", 128, 128, BowShape);
            if (n.Contains("Sword")) return Make("icon_sword", 128, 128, (u, v) => SwordShape(u, v, 1f));
            if (n.Contains("Machete")) return Make("icon_machete", 128, 128, (u, v) => Blade(u, v, 0.66f, 0.085f));
            if (n.Contains("Knife")) return Make("icon_knife", 128, 128, (u, v) => Blade(u, v, 0.5f, 0.06f));
            if (n.Contains("Bandage")) return Make("icon_bandage", 128, 128, (u, v) =>
            {
                // A rolled bandage: a round end with a strip trailing off, and a small cross on it.
                var p = new Vector2(u, v);
                float roll = Smooth((p - new Vector2(0.38f, 0.58f)).magnitude - 0.26f, 0.02f);
                float hole = Smooth((p - new Vector2(0.38f, 0.58f)).magnitude - 0.08f, 0.02f);
                float strip = Smooth(Seg(p, new Vector2(0.4f, 0.33f), new Vector2(0.86f, 0.2f)) - 0.075f, 0.02f);
                float cross = (Mathf.Abs(u - 0.38f) < 0.035f && Mathf.Abs(v - 0.58f) < 0.15f) || (Mathf.Abs(v - 0.58f) < 0.035f && Mathf.Abs(u - 0.38f) < 0.15f) ? 1f : 0f;
                return Mathf.Max(Mathf.Clamp01(roll - hole) * (1f - cross * 0.85f), strip);
            });
            return null;
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        /// <summary>A blade lying diagonally: handle bottom left, point top right; length and width as fractions.</summary>
        static float Blade(float u, float v, float length, float width)
        {
            var p = new Vector2(u, v);
            var a = new Vector2(0.3f, 0.3f);
            var dir = new Vector2(0.7071f, 0.7071f);
            var tip = a + dir * length;
            float along = Mathf.Clamp01(Vector2.Dot(p - a, dir) / length);
            float w = width * Mathf.Lerp(1f, 0.15f, Mathf.Pow(along, 3f));   // tapers to a point
            float blade = Smooth(Seg(p, a, tip) - w, 0.015f);
            float handle = Smooth(Seg(p, new Vector2(0.1f, 0.1f), a - dir * 0.02f) - 0.055f, 0.015f);
            float guard = Smooth(Seg(p, a + new Vector2(-0.09f, 0.09f), a + new Vector2(0.09f, -0.09f)) - 0.025f, 0.015f);
            return Mathf.Max(blade, Mathf.Max(handle, guard));
        }

        static float SwordShape(float u, float v, float scale)
        {
            var p = new Vector2(u, v);
            var a = new Vector2(0.24f, 0.24f);
            var tip = a + new Vector2(0.62f, 0.62f) * scale;
            float blade = Smooth(Seg(p, a, tip) - 0.04f, 0.015f);
            float guard = Smooth(Seg(p, a + new Vector2(-0.13f, 0.13f), a + new Vector2(0.13f, -0.13f)) - 0.03f, 0.015f);
            float handle = Smooth(Seg(p, new Vector2(0.08f, 0.08f), a) - 0.04f, 0.015f);
            return Mathf.Max(blade, Mathf.Max(guard, handle));
        }

        static float BowShape(float u, float v)
        {
            // The limbs: an arc bulging right; the string: a straight line between the tips.
            var c = new Vector2(-0.05f, 0.5f);
            float d = (new Vector2(u, v) - c).magnitude;
            float limb = u > 0.33f ? Smooth(Mathf.Abs(d - 0.6f) - 0.035f, 0.015f) : 0f;
            float str = Smooth(Seg(new Vector2(u, v), new Vector2(0.36f, 0.04f), new Vector2(0.36f, 0.96f)) - 0.008f, 0.01f);
            return Mathf.Max(limb, str * 0.8f);
        }

        static bool Inside(Vector2 p, Vector2[] poly)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if (((poly[i].y > p.y) != (poly[j].y > p.y)) && (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)) c = !c;
            return c;
        }

        // ------------------------------------------------------------------ composite pieces

        /// <summary>
        /// A key in a ring, like a controller button glyph ("E" in a circle). With hold progress 0..1, the ring
        /// fills clockwise in gold.
        /// </summary>
        public static void KeyCap(Vector2 centre, string key, float size, float progress = 0f, float alpha = 1f)
        {
            if (key != null && key.Length > 2) { KeyPill(centre, key, size, progress, alpha); return; }
            var r = new Rect(centre.x - size * 0.5f, centre.y - size * 0.5f, size, size);
            Draw(r, Disc, new Color(0f, 0f, 0f, 0.45f * alpha));
            Draw(r, Ring(0.1f), new Color(Cream.r, Cream.g, Cream.b, 0.9f * alpha));
            if (progress > 0f)
            {
                int dots = 48;
                int lit = Mathf.RoundToInt(dots * Mathf.Clamp01(progress));
                float rad = size * 0.5f - size * 0.05f, dot = Mathf.Max(2f, size * 0.11f);
                for (int i = 0; i < lit; i++)
                {
                    float a = i / (float)dots * Mathf.PI * 2f;
                    var p = centre + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * rad;
                    Draw(new Rect(p.x - dot * 0.5f, p.y - dot * 0.5f, dot, dot), Disc, new Color(Gold.r, Gold.g, Gold.b, alpha));
                }
            }
            var st = Style(Label, size * 0.56f / S, TextAnchor.MiddleCenter, false);
            Text(new Rect(r.x, r.y - size * 0.02f, r.width, r.height), key, st, Cream, alpha);
        }

        /// <summary>Width of the key glyph KeyCap draws for this label at this size (wider for "SPACE", "L-SHIFT").</summary>
        public static float KeyWidth(string key, float size)
        {
            if (key == null || key.Length <= 2) return size;
            var st = Style(Label, size * 0.5f / S, TextAnchor.MiddleCenter, false);
            return st.CalcSize(new GUIContent(key)).x + size * 0.7f;
        }

        // Long key names in a rounded box (a circle can't hold them); hold progress fills a gold line under it.
        static void KeyPill(Vector2 centre, string key, float size, float progress, float alpha)
        {
            float w = KeyWidth(key, size), h = size * 0.86f;
            var r = new Rect(centre.x - w * 0.5f, centre.y - h * 0.5f, w, h);
            float cap = h;   // rounded ends: half discs, then the middle
            var dark = new Color(0f, 0f, 0f, 0.45f * alpha);
            Draw(new Rect(r.x, r.y, cap, cap), Disc, dark);
            Draw(new Rect(r.xMax - cap, r.y, cap, cap), Disc, dark);
            Fill(new Rect(r.x + cap * 0.5f, r.y, w - cap, h), dark);
            var line = new Color(Cream.r, Cream.g, Cream.b, 0.9f * alpha);
            float t = Mathf.Max(1f, size * 0.06f);
            Fill(new Rect(r.x + cap * 0.5f, r.y, w - cap, t), line);
            Fill(new Rect(r.x + cap * 0.5f, r.yMax - t, w - cap, t), line);
            Draw(new Rect(r.x, r.y, cap, cap), Ring(0.1f), line);
            Draw(new Rect(r.xMax - cap, r.y, cap, cap), Ring(0.1f), line);
            // Hide the inner halves of the end rings so the outline reads as one rounded box.
            Fill(new Rect(r.x + cap * 0.5f, r.y + t, w - cap, h - 2f * t), dark);
            if (progress > 0f)
                Fill(new Rect(r.x + cap * 0.3f, r.yMax + t * 1.5f, (w - cap * 0.6f) * Mathf.Clamp01(progress), t * 2f),
                     new Color(Gold.r, Gold.g, Gold.b, alpha));
            var st = Style(Label, size * 0.5f / S, TextAnchor.MiddleCenter, false);
            Text(new Rect(r.x, r.y - size * 0.02f, r.width, r.height), key, st, Cream, alpha);
        }

        /// <summary>A thin modern bar: dark track, fill, a brighter leading edge, and quarter ticks.</summary>
        public static void Bar(Rect r, float t, Color fill, float alpha = 1f, float ghost = -1f)
        {
            t = Mathf.Clamp01(t);
            Fill(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0f, 0f, 0f, 0.55f * alpha));
            Fill(r, new Color(1f, 1f, 1f, 0.08f * alpha));
            if (ghost > t) Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(ghost), r.height), new Color(1f, 1f, 1f, 0.28f * alpha));
            Fill(new Rect(r.x, r.y, r.width * t, r.height), new Color(fill.r, fill.g, fill.b, alpha));
            if (t > 0.01f) Fill(new Rect(r.x + r.width * t - 2f, r.y, 2f, r.height), new Color(1f, 1f, 1f, 0.7f * alpha));
            for (int i = 1; i < 4; i++) Fill(new Rect(r.x + r.width * i / 4f, r.y, 1f, r.height), new Color(0f, 0f, 0f, 0.35f * alpha));
        }
    }
}
