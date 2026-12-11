using System.Collections.Generic;
using UnityEngine;

namespace LimbusCompanyItems
{
    /// <summary>Glowing (additive) particle materials, made from one REPO itself draws particles with.</summary>
    internal static class Fx
    {
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly string[] TexProps = { "_MainTex", "_BaseMap", "_BaseTexture", "_AlbedoTexture" };
        static bool HasTex(Material m) { foreach (var p in TexProps) if (m.HasProperty(p)) return true; return false; }

        static Material template;
        static bool templateTried;

        /// <summary>The best particle material on REPO's weapons: unlit and additive if there is one.</summary>
        static Material Template
        {
            get
            {
                if (templateTried) return template;
                templateTried = true;
                var found = new List<Material>();
                foreach (var path in new[] { "Items/Item Gun Laser", "Items/Item Gun Handgun", "Items/Item Gun Shotgun", "Items/Item Melee Stun Baton" })
                {
                    var g = Resources.Load<GameObject>(path);
                    if (!g) continue;
                    var gun = g.GetComponent<ItemGun>();
                    var roots = new List<GameObject> { g };
                    if (gun && gun.muzzleFlashPrefab) roots.Add(gun.muzzleFlashPrefab);
                    if (gun && gun.bulletPrefab) roots.Add(gun.bulletPrefab);
                    foreach (var root in roots)
                        foreach (var r in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
                        {
                            var m = r.sharedMaterial;
                            if (m && m.shader && m.shader.isSupported && HasTex(m) && !found.Contains(m)) found.Add(m);
                        }
                }
                int Score(Material m)
                {
                    int sc = 0;
                    if (m.shader.name.Contains("Unlit")) sc += 4;
                    if (m.HasProperty("_DstBlend") && Mathf.Approximately(m.GetFloat("_DstBlend"), 1f)) sc += 2;   // additive
                    if (m.shader.name.Contains("Surface")) sc -= 4;
                    return sc;
                }
                if (found.Count == 0) { Plugin.Log.LogWarning("No REPO particle material found, building one."); return null; }
                found.Sort((a, b) => Score(b).CompareTo(Score(a)));
                template = found[0];
                Plugin.Log.LogDebug($"Effects draw with REPO's \"{template.name}\" (shader {template.shader.name}).");
                return template;
            }
        }

        internal static Material Mat(string tex)
        {
            if (mats.TryGetValue(tex, out var m) && m) return m;
            var t = Assets.LoadTexture(tex);
            if (Template)
            {
                m = new Material(Template) { name = "Limbus FX " + tex };
                foreach (var p in TexProps)
                    if (m.HasProperty(p)) { m.SetTexture(p, t); m.SetTextureScale(p, Vector2.one); m.SetTextureOffset(p, Vector2.zero); }
                // Every colour the borrowed material has goes neutral (the laser's is blue), so the texture's own
                // colour and the particles' colour are what show.
                var sh = m.shader;
                for (int i = 0; i < sh.GetPropertyCount(); i++)
                {
                    if (sh.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Color) continue;
                    string n = sh.GetPropertyName(i);
                    if (n.Contains("Emission")) continue;
                    // grey of the same strength: the blue goes, the glow (and alpha) the shader expects stays
                    var c = m.GetColor(n);
                    float v = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                    m.SetColor(n, new Color(v, v, v, c.a));
                }
                if (m.HasProperty("_TilingX")) { m.SetFloat("_TilingX", 1f); m.SetFloat("_TilingY", 1f); }
                if (m.HasProperty("_OffsetX")) { m.SetFloat("_OffsetX", 0f); m.SetFloat("_OffsetY", 0f); }
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", null);
                m.DisableKeyword("_EMISSION");
                return mats[tex] = m;
            }
            var shader = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
            m = new Material(shader) { name = "Limbus FX " + tex, mainTexture = t };
            if (m.HasProperty("_Mode"))
            {
                m.SetFloat("_Mode", 4f);   // additive
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_ALPHABLEND_ON");
                m.SetOverrideTag("RenderType", "Transparent");
            }
            m.renderQueue = 3100;
            return mats[tex] = m;
        }
    }
}
