using System.Collections.Generic;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Zusammengesetzte Icons: Statuseffekt aus ein oder zwei Gewuerzen, Essen mit kleinen Gewuerz-Marken oben links (rechts sitzt die Gabel des Spiels).</summary>
    internal static class SpiceIcons
    {
        private const int Size = 128;
        private static readonly Dictionary<int, Color[]> spices = new Dictionary<int, Color[]>();
        private static readonly Dictionary<string, Sprite> food = new Dictionary<string, Sprite>();
        private static readonly Sprite[] dots = new Sprite[2];

        internal static Sprite ForEffect(SpiceEffects.Fx fx)
        {
            var px = new Color[Size * Size];
            if (fx.Glaze >= 0) Draw(px, Honey(fx.Glaze), 0, 0, Size);
            else if (fx.B < 0) Draw(px, Spice(fx.A), 0, 0, Size);
            else
            {
                Draw(px, Spice(fx.A), 0, Size - 84, 84);
                Draw(px, Spice(fx.B), Size - 84, 0, 84);
            }
            return Make(px, "HH_SE_" + fx.Id);
        }

        internal static Sprite ForFood(Sprite src, List<int> list, int glaze, string key)
        {
            if (src == null) return null;
            string id = src.GetInstanceID() + "|" + key;
            if (food.TryGetValue(id, out var s)) return s;
            var px = Read(src);
            if (px == null) return food[id] = src;
            for (int i = 0; i < list.Count && i < 2; i++) Draw(px, Spice(list[i]), 0, Size - 50 - i * 46, 50);
            if (glaze >= 0) Draw(px, Honey(glaze), list.Count > 0 ? 44 : 0, Size - 46, 46); // neben den Gewuerzen, links von der Gabel
            return food[id] = Make(px, "HH_Food_" + key);
        }

        internal static Sprite Dot(bool enemy)
        {
            int n = enemy ? 1 : 0;
            if (dots[n] != null) return dots[n];
            var col = enemy ? new Color(1f, 0.35f, 0.2f) : new Color(0.75f, 1f, 0.55f);
            var px = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f));
                    float a = Mathf.Clamp01(34f - d);
                    px[y * Size + x] = Color.Lerp(new Color(0.1f, 0.06f, 0.03f, a), new Color(col.r, col.g, col.b, a), Mathf.Clamp01(26f - d));
                }
            return dots[n] = Make(px, "HH_Dot" + n);
        }

        private static Color[] Spice(int index) => Item(index, Herbs.SpicePrefix + Herbs.All[index].Id);
        private static Color[] Honey(int glaze) => Item(100 + glaze, SpiceEffects.HoneyPrefab(glaze));

        private static Color[] Item(int index, string prefabName)
        {
            if (spices.TryGetValue(index, out var px)) return px;
            var prefab = Jotunn.Managers.PrefabManager.Instance.GetPrefab(prefabName);
            var icons = prefab != null ? prefab.GetComponent<ItemDrop>().m_itemData.m_shared.m_icons : null;
            px = icons != null && icons.Length > 0 ? Read(icons[0]) : null;
            return spices[index] = px ?? new Color[Size * Size];
        }

        /// <summary>Liest ein Icon (auch aus nicht lesbaren Atlanten) als 128 x 128.</summary>
        private static Color[] Read(Sprite src)
        {
            try
            {
                var tex = src.texture;
                var r = src.textureRect;
                var rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
                var prev = RenderTexture.active;
                Graphics.Blit(tex, rt, new Vector2(r.width / tex.width, r.height / tex.height), new Vector2(r.x / tex.width, r.y / tex.height));
                RenderTexture.active = rt;
                var copy = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                var px = copy.GetPixels();
                Object.Destroy(copy);
                return px;
            }
            catch (System.Exception e)
            {
                HerbsAndHives.Warn("Icon lesen: " + e.Message);
                return null;
            }
        }

        /// <summary>Verkleinert (Flaechenmittel) und legt das Bild darueber.</summary>
        private static void Draw(Color[] dst, Color[] src, int ox, int oy, int size)
        {
            float step = (float)Size / size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int tx = ox + x, ty = oy + y;
                    if (tx < 0 || ty < 0 || tx >= Size || ty >= Size) continue;
                    float r = 0, g = 0, b = 0, a = 0;
                    int n = 0, x0 = (int)(x * step), y0 = (int)(y * step);
                    int x1 = Mathf.Min(Size, Mathf.CeilToInt((x + 1) * step)), y1 = Mathf.Min(Size, Mathf.CeilToInt((y + 1) * step));
                    for (int sy = y0; sy < y1; sy++)
                        for (int sx = x0; sx < x1; sx++)
                        {
                            var c = src[sy * Size + sx];
                            r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a; n++;
                        }
                    if (n == 0 || a <= 0f) continue;
                    float alpha = a / n;
                    var under = dst[ty * Size + tx];
                    float k = under.a * (1f - alpha), outA = alpha + k;
                    dst[ty * Size + tx] = new Color((r / a * alpha + under.r * k) / outA, (g / a * alpha + under.g * k) / outA, (b / a * alpha + under.b * k) / outA, outA);
                }
        }

        private static Sprite Make(Color[] px, string name)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px);
            tex.Apply(true, true);
            var s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f));
            s.name = name;
            return s;
        }
    }
}
