using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Jotunn.Managers;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Laedt eigene Modelle, Texturen und Icons aus der DLL (eingebettete Ressourcen).
    /// Modelle kommen als .hhm (aus tools/export_hives.py), nicht als Unity-Asset-Bundle:
    /// so passt es zu jeder Unity-Version des Spiels.</summary>
    internal static class Models
    {
        private static readonly Assembly Asm = typeof(Models).Assembly;
        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

        internal static byte[] ReadResource(string name)
        {
            using (var s = Asm.GetManifestResourceStream("HerbsAndHives." + name))
            {
                if (s == null) return null;
                using (var ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
            }
        }

        /// <summary>Mesh aus "&lt;ordner&gt;.&lt;Name&gt;.hhm": Kopf HHM1, Anzahl Ecken, Anzahl Indizes, je Ecke Position, Normale, UV.</summary>
        internal static Mesh LoadMesh(string res)
        {
            if (meshes.TryGetValue(res, out var cached)) return cached;
            var data = ReadResource(res);
            if (data == null) throw new Exception("Ressource fehlt: " + res);
            using (var br = new BinaryReader(new MemoryStream(data)))
            {
                if (new string(br.ReadChars(4)) != "HHM1") throw new Exception("Falsches Format: " + res);
                int vc = br.ReadInt32(), ic = br.ReadInt32();
                var pos = new Vector3[vc]; var nrm = new Vector3[vc]; var uv = new Vector2[vc];
                for (int i = 0; i < vc; i++)
                {
                    pos[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    nrm[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                    uv[i] = new Vector2(br.ReadSingle(), br.ReadSingle());
                }
                var idx = new int[ic];
                for (int i = 0; i < ic; i++) idx[i] = br.ReadInt32();
                var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(res) };
                if (vc > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.vertices = pos; mesh.normals = nrm; mesh.uv = uv;
                mesh.triangles = idx;
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                mesh.UploadMeshData(false);
                meshes[res] = mesh;
                return mesh;
            }
        }

        internal static Texture2D LoadTexture(string res, bool linear)
        {
            if (textures.TryGetValue(res, out var cached)) return cached;
            var data = ReadResource(res);
            if (data == null) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = res };
            if (!ImageConversion.LoadImage(tex, data, false)) return null;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 4;
            tex.Compress(true);
            tex.Apply(false, true); // Mipmaps sind schon da
            textures[res] = tex;
            return tex;
        }

        internal static Sprite LoadSprite(string res)
        {
            var data = ReadResource(res);
            if (data == null) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = res }; // Mipmaps: Icons sind 256, im Inventar viel kleiner
            if (!ImageConversion.LoadImage(tex, data, true)) return null;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        private static Material pieceTemplate;

        /// <summary>Vorlage fuer alle eigenen Materialien: ein Vanilla-Bauteil mit Shader Custom/Piece.
        /// Nicht einfach der erste Renderer: das kann die Schneeschicht sein (anderer Shader).</summary>
        internal static Material PieceTemplate()
        {
            if (pieceTemplate != null) return pieceTemplate;
            foreach (var name in new[] { "piece_beehive", "stake_wall", "woodwall", "wood_wall_half", "piece_chest_wood" })
            {
                var go = PrefabManager.Instance.GetPrefab(name);
                if (go == null) continue;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var m = r.sharedMaterial;
                    if (m == null || m.shader == null || !m.shader.name.Contains("Custom/Piece")) continue;
                    HerbsAndHives.Log("Material-Vorlage: " + m.name + " (" + m.shader.name + ") von " + name);
                    return pieceTemplate = m;
                }
            }
            throw new Exception("kein Material mit Custom/Piece gefunden");
        }

        /// <summary>Eigenes Material mit Valheim-Shader (Licht, Naesse), matt, mit eigener Farb- und Normal-Textur.</summary>
        internal static Material MakeMaterial(string colorRes, string normalRes)
        {
            var col = LoadTexture(colorRes, false);
            if (col == null) throw new Exception("Textur fehlt: " + colorRes);
            var nrm = LoadTexture(normalRes, true);
            var m = new Material(PieceTemplate()) { name = "HH_" + Path.GetFileNameWithoutExtension(colorRes) };
            if (m.HasProperty("_Color")) m.color = Color.white;
            m.SetTexture("_MainTex", col);
            m.SetTextureScale("_MainTex", Vector2.one);
            m.SetTextureOffset("_MainTex", Vector2.zero);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", nrm);
            if (nrm != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            // Glanz-Textur schwarz statt leer: leer liest der Shader als Weiss = volles Metall
            foreach (var p in new[] { "_MetallicGlossMap", "_EmissionMap" }) if (m.HasProperty(p)) m.SetTexture(p, Texture2D.blackTexture);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            foreach (var p in new[] { "_Glossiness", "_Smoothness", "_GlossMapScale" }) if (m.HasProperty(p)) m.SetFloat(p, 0.05f);
            // Custom/Piece schneidet nach Alpha aus und verrauscht nach Weltposition: beides aus
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0f);
            foreach (var p in new[] { "_ValueNoise", "_ValueNoiseVertex" }) if (m.HasProperty(p)) m.SetFloat(p, 0f);
            foreach (var k in new[] { "_VALUENOISEVERTEX_ON", "_VALUENOISE_ON", "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON" }) m.DisableKeyword(k);
            m.renderQueue = 2000;
            return m;
        }

        /// <summary>Entfernt alle sichtbaren Modelle. Partikel und Collider bleiben.</summary>
        internal static void RemoveVisuals(GameObject go)
        {
            foreach (var lod in go.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(lod);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mf = r.GetComponent<MeshFilter>();
                UnityEngine.Object.DestroyImmediate(r);
                if (mf != null) UnityEngine.Object.DestroyImmediate(mf);
            }
        }

        /// <summary>Modell fuer einen Gegenstand am Boden: auf size Meter verkleinert, mittig auf dem Drehpunkt.
        /// Hohe Modelle liegen auf der Seite, flache bleiben aufrecht.</summary>
        internal static void ReplaceItemModel(GameObject go, string res, float size)
        {
            var model = ReplaceModel(go, res);
            model.layer = LayerMask.NameToLayer("item"); // sonst findet das Spiel ihn nicht zum Aufheben und Stapeln
            var b = model.GetComponent<MeshFilter>().sharedMesh.bounds;
            float scale = size / Mathf.Max(b.size.x, b.size.y, b.size.z);
            var rot = b.size.y > Mathf.Max(b.size.x, b.size.z) ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            model.GetComponent<BoxCollider>().isTrigger = false;
            model.transform.localScale = Vector3.one * scale;
            model.transform.localRotation = rot;
            model.transform.localPosition = -(rot * (b.center * scale));
        }

        /// <summary>Schaltet Leuchten und Funken der Vanilla-Vorlage ab (Lichter und Partikel).</summary>
        internal static void RemoveGlow(GameObject go)
        {
            foreach (var l in go.GetComponentsInChildren<Light>(true))
            {
                l.enabled = false;
                if (l.gameObject != go) l.gameObject.SetActive(false);
            }
            foreach (var p in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var em = p.emission; em.enabled = false;
                if (p.gameObject != go) p.gameObject.SetActive(false);
            }
        }

        /// <summary>Ersetzt Optik und Kollision eines geklonten Prefabs durch ein eigenes Modell (Kind "HH_Model" mit Box-Collider).
        /// res = "ordner.Name" ohne Endung. Partikel bleiben erhalten.</summary>
        internal static GameObject ReplaceModel(GameObject go, string res)
        {
            // Zuerst alles laden: schlaegt das fehl, bleibt die Vanilla-Optik unangetastet
            var mesh = LoadMesh(res + ".hhm");
            var mat = MakeMaterial(res + "_c.jpg", res + "_n.jpg");

            RemoveVisuals(go);
            int layer = go.layer; bool trigger = false, first = true;
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                if (first) { layer = c.gameObject.layer; trigger = c.isTrigger; first = false; }
                UnityEngine.Object.DestroyImmediate(c);
            }

            var model = new GameObject("HH_Model") { layer = layer };
            model.transform.SetParent(go.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = model.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            var box = model.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center; box.size = mesh.bounds.size; box.isTrigger = trigger;
            return model;
        }
    }
}
