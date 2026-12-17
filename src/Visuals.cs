using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Platzhalter-Optik: Vanilla-Modelle und -Icons einfaerben, bis eigene Modelle und Icons da sind.</summary>
    internal static class Visuals
    {
        internal static void Tint(GameObject go, Color tint)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].HasProperty("_Color")) continue;
                    var m = new Material(mats[i]);
                    m.color = mats[i].color * tint;
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Eigenes Icon aus der DLL, sonst das getoente Vanilla-Icon.</summary>
        internal static void SetIcon(ItemDrop.ItemData.SharedData s, Color tint, string id)
        {
            var own = Models.LoadSprite("icons." + id + ".png");
            if (own != null) s.m_icons = new[] { own };
            else if (s.m_icons != null && s.m_icons.Length > 0) s.m_icons = new[] { TintIcon(s.m_icons[0], tint, id) };
        }

        /// <summary>Kopiert das Icon (auch aus nicht lesbaren Atlanten) und toent es: Helligkeit bleibt, Farbe kommt vom Tint.</summary>
        internal static Sprite TintIcon(Sprite src, Color tint, string name)
        {
            try
            {
                var rect = src.textureRect;
                int w = (int)rect.width, h = (int)rect.height;
                var tex = src.texture;
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
                var prev = RenderTexture.active;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(rect.x, rect.y, w, h), 0, 0);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                var px = copy.GetPixels();
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i];
                    float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    var t = new Color(lum * tint.r, lum * tint.g, lum * tint.b) * 1.35f;
                    px[i] = new Color(Mathf.Lerp(c.r, t.r, 0.7f), Mathf.Lerp(c.g, t.g, 0.7f), Mathf.Lerp(c.b, t.b, 0.7f), c.a);
                }
                copy.SetPixels(px);
                copy.Apply();
                copy.name = "HH_Icon_" + name;
                return Sprite.Create(copy, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            }
            catch (System.Exception e)
            {
                HerbsAndHives.Warn("Icon " + name + ": " + e.Message);
                return src;
            }
        }
    }
}
