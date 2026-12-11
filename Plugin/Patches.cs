using HarmonyLib;
using UnityEngine;

namespace LimbusCompanyItems
{
    [HarmonyPatch]
    internal static class Patches
    {
        /// <summary>While one of our messages is up, nothing else may replace it: a held item's name tag asks for the
        /// same text box every frame.</summary>
        [HarmonyPatch(typeof(ItemInfoUI), nameof(ItemInfoUI.ItemInfoText))]
        [HarmonyPrefix]
        static bool HoldToldText(string message)
        {
            var now = Tell.ShowingNow;
            return now == null || message == now;
        }

        // ---- Entranced (Pink Shoes): this player's own game walks them, not their keys ----------------------------

        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.InputMovementX))]
        [HarmonyPrefix]
        static bool MoveX(ref float __result) { if (!Entranced.On) return true; __result = Entranced.MoveX; return false; }

        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.InputMovementY))]
        [HarmonyPrefix]
        static bool MoveY(ref float __result) { if (!Entranced.On) return true; __result = Entranced.MoveY; return false; }

        /// <summary>Sprint is theirs to choose; jump, crouch and a deliberate tumble are not yours.</summary>
        static bool Taken(InputKey key, out bool value)
        {
            value = false;
            if (!Entranced.On) return false;
            if (key == InputKey.Sprint) { value = Entranced.Sprint; return true; }
            return key == InputKey.Jump || key == InputKey.Crouch || key == InputKey.Tumble;
        }

        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.InputDown))]
        [HarmonyPrefix]
        static bool Down(InputKey key, ref bool __result)
        {
            if (!Taken(key, out var v)) return true;
            __result = key == InputKey.Sprint ? false : v;
            return false;
        }

        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.InputHold))]
        [HarmonyPrefix]
        static bool Hold(InputKey key, ref bool __result)
        {
            if (!Taken(key, out var v)) return true;
            __result = v;
            return false;
        }
    }

    /// <summary>What the Pink Shoes' wearer's own game wants their legs to do, read by the input patches.</summary>
    internal static class Entranced
    {
        internal static float MoveX, MoveY;
        internal static bool Sprint;
        static float until;
        /// <summary>Kept on by the shoes every frame; if they stop asking (taken off, destroyed), it lets go by itself.</summary>
        internal static bool On => Time.time < until;
        internal static void Keep() => until = Time.time + 0.25f;
        internal static void Release() { until = 0f; MoveX = MoveY = 0f; Sprint = false; }
    }

    /// <summary>A short message on this player's screen, in the game's item text box, kept up for a few seconds.</summary>
    internal static class Tell
    {
        static string showing; static float until;
        internal static string ShowingNow => showing != null && Time.time < until ? showing : null;

        internal static void Local(string text, float seconds = 3f)
        {
            if (!ItemInfoUI.instance) return;
            showing = text; until = Time.time + seconds;
            ItemInfoUI.instance.ItemInfoText(null, text);
        }

        /// <summary>Every frame: the text box fades unless it's asked again.</summary>
        internal static void Tick()
        {
            var now = ShowingNow;
            if (now != null && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, now);
        }
    }
}

namespace LimbusCompanyItems
{
    /// <summary>The few settings every game must agree on, taken from the host: the host puts its values on the room,
    /// everyone else reads them from there (their own config only when there's no room or no value yet).</summary>
    internal class HostSettings : UnityEngine.MonoBehaviour
    {
        const string Prefix = "limbusItems.";
        float nextCheck;

        internal static int Int(string key, int mine)
        {
            if (!Photon.Pun.PhotonNetwork.InRoom || Photon.Pun.PhotonNetwork.IsMasterClient) return mine;
            var props = Photon.Pun.PhotonNetwork.CurrentRoom?.CustomProperties;
            return props != null && props.TryGetValue(Prefix + key, out var v) && v is int i ? i : mine;
        }

        internal static int EffigyBonus => Int("effigyBonus", Plugin.EffigyBonus.Value);
        internal static int VengeanceCap => Int("vengeanceCap", Plugin.VengeanceCap.Value);
        internal static int StallHealthCost => Int("stallHealth", Plugin.StallHealthCost.Value);

        void Update()
        {
            if (UnityEngine.Time.unscaledTime < nextCheck) return;
            nextCheck = UnityEngine.Time.unscaledTime + 2f;
            if (!Photon.Pun.PhotonNetwork.InRoom || !Photon.Pun.PhotonNetwork.IsMasterClient) return;
            var room = Photon.Pun.PhotonNetwork.CurrentRoom;
            if (room == null) return;
            var want = new ExitGames.Client.Photon.Hashtable();
            void Put(string k, int v) { if (!(room.CustomProperties.TryGetValue(Prefix + k, out var o) && o is int i && i == v)) want[Prefix + k] = v; }
            Put("effigyBonus", Plugin.EffigyBonus.Value);
            Put("vengeanceCap", Plugin.VengeanceCap.Value);
            Put("stallHealth", Plugin.StallHealthCost.Value);
            if (want.Count > 0) room.SetCustomProperties(want);
        }
    }
}
