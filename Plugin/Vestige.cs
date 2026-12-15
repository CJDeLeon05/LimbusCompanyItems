using System.Collections;
using Photon.Pun;
using UnityEngine;

namespace LimbusCompanyItems
{
    /// <summary>
    /// Vestiges (Limbus Company's sellable gift dust): small glass jars packed to the brim with crystal shards, worth more each tier
    /// (Dark, Faint, Twinkling, Brilliant, Lunar). One level valuable: when the level places one, the host picks its
    /// tier (by each tier's weight, so the higher ones are rarer) and its value in that tier's range, and tells everyone,
    /// whose games colour its shards for that tier.
    /// </summary>
    internal class Vestige : MonoBehaviour
    {
        internal const string LootName = "Valuable Vestige";
        const string Jar = "vestige_jar", Shards = "vestige_shards";
        internal static readonly string[] Tiers = { "Dark", "Faint", "Twinkling", "Brilliant", "Lunar" };
        // each tier's five shard colours, as CJ's sprite sheet draws them
        static readonly Color32[][] Colours = {
            new Color32[] { new Color32(20, 20, 22, 255), new Color32(45, 45, 48, 255), new Color32(70, 70, 74, 255), new Color32(30, 30, 34, 255), new Color32(90, 90, 95, 255) },
            new Color32[] { new Color32(110, 110, 112, 255), new Color32(140, 140, 142, 255), new Color32(165, 165, 168, 255), new Color32(95, 95, 98, 255), new Color32(185, 185, 188, 255) },
            new Color32[] { new Color32(235, 228, 205, 255), new Color32(215, 205, 180, 255), new Color32(245, 240, 225, 255), new Color32(200, 188, 160, 255), new Color32(225, 215, 190, 255) },
            new Color32[] { new Color32(190, 150, 90, 255), new Color32(160, 120, 60, 255), new Color32(215, 180, 110, 255), new Color32(130, 95, 45, 255), new Color32(230, 200, 140, 255) },
            new Color32[] { new Color32(240, 90, 160, 255), new Color32(80, 150, 240, 255), new Color32(250, 220, 70, 255), new Color32(230, 60, 60, 255), new Color32(250, 250, 250, 255) },
        };
        static Material[] shardMats;
        static Material baseMaterial;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Small, LootName, out var baseMat, out var box);
            baseMaterial = baseMat;
            var model = new GameObject("Vestige Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            var shards = new GameObject("Shards") { layer = go.layer };
            shards.transform.SetParent(model.transform, false);
            shards.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Shards);
            shards.AddComponent<MeshRenderer>().sharedMaterial = ShardMaterial(0);
            var jar = new GameObject("Jar") { layer = go.layer };
            jar.transform.SetParent(model.transform, false);
            jar.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Jar);
            jar.AddComponent<MeshRenderer>().sharedMaterial = Glass();
            Loot.FitBox(box, Assets.LoadMesh(Jar).bounds);
            Loot.SetValue(go, ValuableVolume.Type.Small, Plugin.VestigeMin[0].Value, Plugin.VestigeMax[0].Value, "Vestige");
            go.AddComponent<Vestige>();
            Loot.Feel(go, null, "Default", null);         // a glass jar, but not a fragile one
            Loot.Register(go, Plugin.VestigeSpawns.Value);
        }

        static Material ShardMaterial(int tier)
        {
            shardMats ??= new Material[Tiers.Length];
            if (shardMats[tier]) return shardMats[tier];
            // the fill's mosaic is an index map (tools/vestige_cells.py): red = shard colour x 40, 255 = outline
            var src = Assets.LoadPalette(Shards + "_albedo");
            var px = src.GetPixels32();
            var outline = new Color32(12, 10, 12, 255);
            for (int i = 0; i < px.Length; i++)
            {
                int r = px[i].r;
                px[i] = r > 200 ? outline : Colours[tier][Mathf.Clamp((r + 20) / 40, 0, 4)];
            }
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true) { name = "vestige_" + Tiers[tier], wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 };
            t.SetPixels32(px); t.Apply();
            Object.Destroy(src);
            var m = Assets.MakeMaterial(baseMaterial, Tiers[tier] + " Vestige", t, tier == 4 ? 0.6f : 0.8f);
            if (m.HasProperty("_FresnelAmount")) m.SetFloat("_FresnelAmount", 0f);
            return shardMats[tier] = m;
        }

        /// <summary>Clear glass: Unity's Standard shader in Fade mode, glossy, mostly see-through.</summary>
        static Material Glass()
        {
            var m = new Material(Shader.Find("Standard")) { name = "Vestige Glass" };
            m.color = new Color(0.92f, 0.96f, 1f, 0.22f);
            m.SetFloat("_Mode", 2f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON"); m.EnableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_Glossiness", 0.95f); m.SetFloat("_Metallic", 0f);
            m.renderQueue = 3000;
            return m;
        }

        ValuableObject vo;
        PhotonView view;
        int tier = -1;

        void Start()
        {
            vo = GetComponent<ValuableObject>();
            view = GetComponent<PhotonView>();
            if (SemiFunc.IsMasterClientOrSingleplayer()) StartCoroutine(Pick());
        }

        /// <summary>The host: once REPO has given it a value, pick its tier and value and tell everyone.</summary>
        IEnumerator Pick()
        {
            while (vo && !vo.dollarValueSet) yield return null;
            if (!vo) yield break;
            float total = 0f;
            for (int i = 0; i < Tiers.Length; i++) total += Mathf.Max(0f, Plugin.VestigeWeight[i].Value);
            float r = Random.value * Mathf.Max(total, 0.0001f);
            int t = 0;
            for (; t < Tiers.Length - 1; t++) { r -= Mathf.Max(0f, Plugin.VestigeWeight[t].Value); if (r < 0f) break; }
            int lo = Plugin.VestigeMin[t].Value, hi = Mathf.Max(lo, Plugin.VestigeMax[t].Value);
            float value = Mathf.Round(Random.Range(lo, hi + 1) / 10f) * 10f;
            // Vanilla adds the chosen value once after valuable generation. Touching haulGoalMax here
            // would release StartRound's wait before the rest of the loot has been counted.
            if (SemiFunc.IsMultiplayer()) view.RPC(nameof(VestigeTierRPC), RpcTarget.All, t, value);
            else VestigeTierRPC(t, value);
        }

        [PunRPC]
        void VestigeTierRPC(int t, float value, PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            tier = Mathf.Clamp(t, 0, Tiers.Length - 1);
            if (!vo) vo = GetComponent<ValuableObject>();   // the RPC can beat Start
            vo.dollarValueOriginal = value; vo.dollarValueCurrent = value; vo.dollarValueSet = true;
            var r = transform.Find("Vestige Model/Shards")?.GetComponent<MeshRenderer>();
            if (r) r.sharedMaterial = ShardMaterial(tier);
            gameObject.name = Tiers[tier] + " Vestige";
            var tag = GetComponent<NameTag>(); if (tag) tag.Label = gameObject.name;
        }
    }
}
