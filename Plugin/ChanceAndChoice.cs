using System.Collections;
using Photon.Pun;
using UnityEngine;

namespace LimbusCompanyItems
{
    /// <summary>
    /// Chance &amp; Choice (Limbus Company's E.G.O gift): a small level valuable, a dial split blue "150%" and yellow
    /// "-50%" with a needle. Hold it and press [E] once: the needle spins, and the host rolls a coin. Its value
    /// becomes 150% or 50% of what it's worth now, sent to everyone. It can be spun again once it stops.
    /// </summary>
    internal class ChanceAndChoice : MonoBehaviour
    {
        internal const string LootName = "Valuable Chance and Choice";
        internal const string DisplayName = "Chance & Choice";
        const string Dial = "chance_dial", Needle = "chance_needle";
        const float SpinTime = 1.8f;
        const float Scale = 2.15f;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(new[] { Loot.SolidSmall, Loot.Small[0] }, LootName, out var baseMat, out var box);
            var model = new GameObject("Chance Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.transform.localScale = Vector3.one * Scale;       // a dinner-plate dial (~28 cm), not a coaster
            var dial = new GameObject("Dial") { layer = go.layer };
            dial.transform.SetParent(model.transform, false);
            dial.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Dial);
            var m = Assets.MakeMaterial(baseMat, DisplayName, Assets.LoadTexture(Dial + "_albedo"), 0.45f);
            if (m.HasProperty("_FresnelAmount")) m.SetFloat("_FresnelAmount", 0f);
            dial.AddComponent<MeshRenderer>().sharedMaterial = m;
            var needle = new GameObject("Needle") { layer = go.layer };
            needle.transform.SetParent(model.transform, false);
            needle.transform.localRotation = Quaternion.Euler(0f, -180f, 0f);        // at rest: pointing into the blue
            needle.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Needle);
            var nm = Assets.MakeMaterial(baseMat, DisplayName + " Needle", Assets.LoadPalette(Needle + "_albedo"), 0.5f);
            if (nm.HasProperty("_Metallic")) nm.SetFloat("_Metallic", 0.6f);
            needle.AddComponent<MeshRenderer>().sharedMaterial = nm;
            var b = Assets.LoadMesh(Dial).bounds; b.Encapsulate(Assets.LoadMesh(Needle).bounds);
            b = new Bounds(b.center * Scale, b.size * Scale);
            Loot.FitBox(box, b);
            Loot.SetValue(go, ValuableVolume.Type.Small, Plugin.ChanceValueMin.Value, Plugin.ChanceValueMax.Value, DisplayName);
            go.AddComponent<ChanceAndChoice>();
            Loot.Feel(go, null, "Default", null);
            Loot.Register(go, Plugin.ChanceSpawns.Value);
        }

        PhysGrabObject grab;
        ValuableObject vo;
        PhotonView view;
        Transform needle;
        bool spinning;      // CJ: spin as often as you like, just not while it's still turning
        float pressedAt = -9f;

        static string hint;
        static string Hint => hint ??= DisplayName + " - Spin <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            vo = GetComponent<ValuableObject>();
            view = GetComponent<PhotonView>();
            needle = transform.Find("Chance Model/Needle");
        }

        void Update()
        {
            Tell.Tick();
            if (spinning || !grab || !grab.grabbedLocal) return;
            if (ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
            if (!SemiFunc.InputDown(InputKey.Interact) || Time.time < pressedAt + 0.5f) return;
            pressedAt = Time.time;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(ChanceAskRPC), RpcTarget.MasterClient);
            else ChanceAskRPC();
        }

        /// <summary>Host: someone pressed [E]. Roll.</summary>
        [PunRPC]
        void ChanceAskRPC()
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || spinning || !vo) return;
            bool win = Random.value < 0.5f;
            float k = win ? 1.5f : 0.5f;
            float current = Mathf.Round(vo.dollarValueCurrent * k), original = Mathf.Round(vo.dollarValueOriginal * k);
            // where the needle stops: in the blue (left) half for 150%, the yellow (right) for 50%
            float angle = win ? Random.Range(120f, 240f) : Random.Range(-60f, 60f);
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(ChanceSpinRPC), RpcTarget.All, win, angle, current, original);
            else ChanceSpinRPC(win, angle, current, original);
        }

        /// <summary>Everyone: the spin, then the new value.</summary>
        [PunRPC]
        void ChanceSpinRPC(bool win, float angle, float current, float original, PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            if (spinning) return;
            spinning = true;
            StartCoroutine(Spin(win, angle, current, original));
        }

        IEnumerator Spin(bool win, float angle, float current, float original)
        {
            float from = needle ? -needle.localEulerAngles.y : 180f;
            float to = angle + 360f * 4f;
            while (to < from + 360f * 3f) to += 360f;
            for (float t = 0f; t < SpinTime; t += Time.deltaTime)
            {
                float e = 1f - Mathf.Pow(1f - t / SpinTime, 3f);        // fast, then slowing to a stop
                if (needle) needle.localRotation = Quaternion.Euler(0f, -Mathf.Lerp(from, to, e), 0f);
                yield return null;
            }
            if (needle) needle.localRotation = Quaternion.Euler(0f, -angle, 0f);
            // applied to what it's worth now, as the needle stops (any knocks it took while spinning still count)
            float k = win ? 1.5f : 0.5f;
            if (vo) { vo.dollarValueOriginal = Mathf.Round(vo.dollarValueOriginal * k); vo.dollarValueCurrent = Mathf.Round(vo.dollarValueCurrent * k); current = vo.dollarValueCurrent; }
            if (SemiFunc.IsMasterClientOrSingleplayer())
                Plugin.Log.LogDebug($"{DisplayName}: {(win ? "150%" : "50%")}, now worth ${current:0}.");
            spinning = false;
        }
    }
}
