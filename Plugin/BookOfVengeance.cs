using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace LimbusCompanyItems
{
    /// <summary>
    /// Book of Vengeance: a shop item. While it's in your inventory, every hit that actually takes health off you adds
    /// one strength (the same stat as REPO's strength upgrade, +0.2 grab strength each), up to a cap. The count is
    /// yours for the level: it's kept per player, works only while you have a book in your inventory, and starts over
    /// every level.
    ///
    /// Only the hurt player's own game sees their health drop, so that game counts the hit and tells everyone (an RPC on
    /// the book) its new count; every game then gives that player the grab strength (the host's physics reads every
    /// player's grip, like REPO's own upgrade sets it on every game).
    /// </summary>
    internal class BookOfVengeance : MonoBehaviour
    {
        internal const string PrefabName = "Item BookOfVengeance";
        internal const string DisplayName = "Book of Vengeance";
        const string Mesh = "bookofvengeance";
        const float PerStack = 0.2f;              // one strength upgrade

        internal static void BuildAndRegister()
        {
            const string basePath = "Items/Item Health Pack Small";
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{basePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(PrefabName).transform);
            go.name = PrefabName;

            Material baseMat = null;
            var pack = go.GetComponent<ItemHealthPack>();
            if (pack)
            {
                if (pack.mesh) baseMat = pack.mesh.sharedMaterial;
                if (pack.propLight && pack.propLight.lightComponent) pack.propLight.lightComponent.enabled = false;
                Object.DestroyImmediate(pack);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { if (!baseMat && r is MeshRenderer) baseMat = r.sharedMaterial; r.enabled = false; }
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
            var toggle = go.GetComponent<ItemToggle>();        // nothing to use: no [E] on its name
            if (toggle) Object.DestroyImmediate(toggle);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) { var main = ps.main; main.playOnAwake = false; }

            var mesh = Assets.LoadMesh(Mesh);
            var model = new GameObject(DisplayName + " Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            const float Size = 1.3f;                           // the book, 30% bigger than the mesh
            model.transform.localScale = Vector3.one * Size;
            model.transform.localPosition = new Vector3(0f, -mesh.bounds.size.y * Size / 2f, 0f);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial = Assets.MakeMaterial(baseMat, DisplayName, Assets.LoadTexture(Mesh + "_albedo"), 0.3f);
            var bounds = new Bounds(mesh.bounds.center * Size + model.transform.localPosition, mesh.bounds.size * Size);
            var box = go.transform.Find("Semi Box Collider");
            if (box) { box.localPosition = bounds.center; box.localRotation = Quaternion.identity; box.localScale = bounds.size; }
            Loot.FrameIcon(go, bounds, 40f);

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            if (!Plugin.VengeanceEnabled.Value) item.maxAmountInShop = 0;   // always registered (so a client whose config differs still has it); just never stocked
            item.description = "Every wound you take while you carry it makes you stronger. It forgets them by the next level.";
            item.itemType = SemiFunc.itemType.tool;
            item.itemVolume = SemiFunc.itemVolume.small;
            item.maxAmountInShop = 1;
            // priced like REPO's strength upgrade
            var like = Resources.Load<GameObject>("Items/Item Upgrade Player Grab Strength")?.GetComponent<ItemAttributes>()?.item?.value;
            var value = ScriptableObject.CreateInstance<Value>();
            value.name = "Value - " + DisplayName;
            value.valueMin = (like ? like.valueMin : 1000f) * Plugin.VengeancePrice.Value;
            value.valueMax = (like ? like.valueMax : 1500f) * Plugin.VengeancePrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<BookOfVengeance>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {value.valueMin:0}-{value.valueMax:0} ({(like ? "the strength upgrade's" : "no strength upgrade found, a fallback")} x{Plugin.VengeancePrice.Value}).");
        }

        // ------------------------------------------------------------------ the item (everyone)

        static readonly List<BookOfVengeance> All = new List<BookOfVengeance>();
        ItemEquippable equip;
        PhotonView view;

        void Start()
        {
            equip = GetComponent<ItemEquippable>();
            view = GetComponent<PhotonView>();
            var nv = GetComponent<NotValuableObject>();
            if (nv) nv.hasHealth = false;
            if (!All.Contains(this)) All.Add(this);
            Ticker.Ensure();
        }

        void OnDestroy() => All.Remove(this);

        PlayerAvatar Owner => equip && equip.isEquipped ? equip.GetOwnerPlayerAvatar() : null;

        static BookOfVengeance HeldBy(PlayerAvatar p)
        {
            foreach (var b in All) if (b && b.Owner == p) return b;
            return null;
        }

        // ------------------------------------------------------------------ counting (the hurt player's own game)

        /// <summary>My health just dropped by this much from a hit.</summary>
        internal static void Hurt(PlayerAvatar me, int enemyIndex)
        {
            if (!me || me.deadSet) return;
            if (Plugin.VengeanceMonsterOnly.Value && enemyIndex < 0) return;
            var book = HeldBy(me);
            if (!book) return;
            int id = me.photonView.ViewID;
            stacks.TryGetValue(id, out int n);
            int cap = Mathf.Max(0, HostSettings.VengeanceCap);
            if (n >= cap) return;
            n++;
            if (SemiFunc.IsMultiplayer() && book.view) book.view.RPC(nameof(VengeanceStacksRPC), RpcTarget.All, id, n);
            else stacks[id] = n;
        }

        [PunRPC]
        void VengeanceStacksRPC(int playerViewId, int n, PhotonMessageInfo info)
        {
            // only that player's own game may say how many they have
            var pv = PhotonView.Find(playerViewId);
            if (!pv || (info.Sender != null && pv.Owner != null && info.Sender != pv.Owner)) return;
            stacks[playerViewId] = Mathf.Clamp(n, 0, Mathf.Max(0, HostSettings.VengeanceCap));
        }

        // ------------------------------------------------------------------ the ticker (every game): give the strength

        static readonly Dictionary<int, int> stacks = new Dictionary<int, int>();      // player view id -> hits this level
        static readonly Dictionary<PhysGrabber, float> given = new Dictionary<PhysGrabber, float>();

        internal class Ticker : MonoBehaviour
        {
            static Ticker instance;
            static Object level;

            internal static void Ensure()
            {
                if (instance) return;
                var go = new GameObject("LimbusCompanyItems Vengeance");
                Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                instance = go.AddComponent<Ticker>();
            }

            void Update()
            {
                // a new level forgets every hit (the players' grabbers are new ones too)
                var lg = LevelGenerator.Instance;
                if (lg != level) { level = lg; stacks.Clear(); given.Clear(); }
                All.RemoveAll(b => !b);

                var want = new Dictionary<PhysGrabber, float>();
                foreach (var b in All)
                {
                    var p = b.Owner;
                    if (!p || p.deadSet || !p.physGrabber || want.ContainsKey(p.physGrabber)) continue;
                    stacks.TryGetValue(p.photonView.ViewID, out int n);
                    want[p.physGrabber] = n * PerStack;
                }
                // take back what's no longer theirs, then give what is
                foreach (var kv in new List<KeyValuePair<PhysGrabber, float>>(given))
                {
                    want.TryGetValue(kv.Key, out float w);
                    if (kv.Key && !Mathf.Approximately(w, kv.Value)) kv.Key.grabStrength += w - kv.Value;
                    if (!kv.Key || w == 0f) given.Remove(kv.Key); else given[kv.Key] = w;
                }
                foreach (var kv in want)
                {
                    if (given.ContainsKey(kv.Key) || kv.Value == 0f) continue;
                    kv.Key.grabStrength += kv.Value;
                    given[kv.Key] = kv.Value;
                }
            }
        }

        // ------------------------------------------------------------------ the hit

        [HarmonyPatch(typeof(PlayerHealth), nameof(PlayerHealth.Hurt))]
        internal static class HurtPatch
        {
            static void Prefix(PlayerHealth __instance, out int __state) => __state = __instance.health;

            static void Postfix(PlayerHealth __instance, int __state, int enemyIndex, bool hurtByHeal)
            {
                if (hurtByHeal || __instance.health >= __state) return;
                var me = __instance.playerAvatar;
                if (!me || (SemiFunc.IsMultiplayer() && !me.photonView.IsMine)) return;
                Hurt(me, enemyIndex);
            }
        }
    }
}
