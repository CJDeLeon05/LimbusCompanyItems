using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LimbusCompanyItems
{
    /// <summary>
    /// Level valuables made from Limbus Company's E.G.O gifts (models traced from their gift sprites, tools/blender_gift.py):
    ///   Golden Urn:     while it's in an extraction point when the extraction goes off, everything extracted there
    ///                   (the urn too) is worth BoostPercent more. The host raises those valuables' values when the
    ///                   extraction counts its haul and sends them out the way REPO sends every valuable's value.
    ///   Ancient Effigy: while you hold it, you sprint faster by BonusLevels sprint speed upgrades. Sprint speed is
    ///                   each player's own (REPO's upgrade sets it on that player's game only), so each game gives its
    ///                   own player the bonus while they're grabbing it.
    /// </summary>
    internal static class GiftLoot
    {
        const string Medium = "Valuables/03 Medium/Valuable Manor Vase";

        static GameObject Build(string name, string mesh, float smooth, float metal, int min, int max)
        {
            var go = Loot.CloneValuable(new[] { Medium, "Valuables/03 Medium/Valuable Manor Bottle" }, "Valuable " + name, out var baseMat, out var box);
            var m = Assets.LoadMesh(mesh);
            var mat = Assets.MakeMaterial(baseMat, name, Assets.LoadTexture(mesh + "_albedo"), smooth);
            if (metal > 0f && mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
            if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
            var model = new GameObject(name + " Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = m;
            model.AddComponent<MeshRenderer>().sharedMaterial = mat;
            Loot.FitBox(box, m.bounds);
            Loot.SetValue(go, ValuableVolume.Type.Medium, min, max, name);
            return go;
        }

        internal static void BuildUrn()
        {
            var go = Build("Golden Urn", "goldenurn", 0.75f, 0.6f, Plugin.UrnValueMin.Value, Plugin.UrnValueMax.Value);
            go.AddComponent<GoldenUrn>();
            Loot.Feel(go, null, "Strong", null);          // solid metal
            Loot.Register(go, Plugin.UrnSpawns.Value);
        }

        internal static void BuildEffigy()
        {
            var go = Build("Ancient Effigy", "ancienteffigy", 0.1f, 0f, Plugin.EffigyValueMin.Value, Plugin.EffigyValueMax.Value);
            go.AddComponent<AncientEffigy>();
            Loot.Feel(go, null, "Strong", null);          // stone
            Loot.Register(go, Plugin.EffigySpawns.Value);
        }
    }

    internal class GoldenUrn : MonoBehaviour
    {
        static readonly HashSet<ValuableObject> boosted = new HashSet<ValuableObject>();

        /// <summary>The host, as an extraction commits its haul (the valuables still in the point): with an urn among
        /// them, each is worth more, once.</summary>
        [HarmonyPatch(typeof(RoundDirector), nameof(RoundDirector.HaulCheck))]
        internal static class HaulPatch
        {
            static void Postfix(RoundDirector __instance)
            {
                if (!SemiFunc.IsMasterClientOrSingleplayer()) return;
                bool urn = false;
                foreach (var g in __instance.dollarHaulList) if (g && g.GetComponent<GoldenUrn>()) { urn = true; break; }
                if (!urn) return;
                float k = 1f + Plugin.UrnBoost.Value / 100f;
                boosted.RemoveWhere(v => !v);
                int added = 0;
                foreach (var g in __instance.dollarHaulList)
                {
                    var v = g ? g.GetComponent<ValuableObject>() : null;
                    if (!v || boosted.Contains(v)) continue;
                    boosted.Add(v);
                    float was = v.dollarValueCurrent, now = Mathf.Round(was * k);
                    v.dollarValueCurrent = now;
                    added += (int)now - (int)was;
                    if (SemiFunc.IsMultiplayer() && v.photonView) v.photonView.RPC("DollarValueSetRPC", Photon.Pun.RpcTarget.Others, now);
                }
                __instance.currentHaul += added;
                Plugin.Log.LogDebug($"Golden Urn: the haul is worth {Plugin.UrnBoost.Value}% more (+${added}).");
            }
        }
    }

    internal class AncientEffigy : MonoBehaviour
    {
        static readonly List<AncientEffigy> All = new List<AncientEffigy>();
        PhysGrabObject grab;

        void Start() { grab = GetComponent<PhysGrabObject>(); All.Add(this); Ticker.Ensure(); }
        void OnDestroy() => All.Remove(this);

        bool HeldByMe
        {
            get
            {
                if (!grab) return false;
                if (grab.grabbedLocal) return true;
                var me = PlayerAvatar.instance;
                foreach (var g in grab.playerGrabbing) if (g && me && g.playerAvatar == me) return true;
                return false;
            }
        }

        internal class Ticker : MonoBehaviour
        {
            static Ticker instance;
            static PlayerController given;     // whose controller has it
            static int amount;

            internal static void Ensure()
            {
                if (instance) return;
                var go = new GameObject("LimbusCompanyItems Effigy");
                Object.DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideAndDontSave;
                instance = go.AddComponent<Ticker>();
            }

            static void Add(PlayerController pc, int n)
            {
                pc.SprintSpeed += n; pc.SprintSpeedUpgrades += n; pc.playerOriginalSprintSpeed += n;
            }

            void Update()
            {
                All.RemoveAll(e => !e);
                var pc = PlayerController.instance;
                var me = PlayerAvatar.instance;
                bool held = false;
                if (pc && me && !me.deadSet) foreach (var e in All) if (e.HeldByMe) { held = true; break; }
                int want = held ? Mathf.Max(0, HostSettings.EffigyBonus) : 0;
                if (given != pc) { amount = 0; given = pc; }      // a new level's controller starts without it
                if (pc && want != amount) { Add(pc, want - amount); amount = want; }
            }
        }
    }
}
