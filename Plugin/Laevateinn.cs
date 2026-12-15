using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace LimbusCompanyItems
{
    /// <summary>
    /// Lævateinn (Limbus Company): Matthias's sword of overwhelming heat, kept boxed in seals. A shop item built on REPO's
    /// sword, so it swings and hits like it (for now). It runs on the sword's own battery: each time hits have spent a full
    /// charge's worth in all, recharged in between or not, it unboxes to its next form and refills, instead of breaking. Form 1 is the sealed case in gold chains; at 1 -> 2
    /// the chains fly off and the case's top half starts glowing; at 2 -> 3 the outer case bursts off, leaving the trimmed
    /// casing round a glowing core; at 3 -> 4 that comes off too, leaving the bare red-hot blade. Only form 4 needs the
    /// charging station. Each form hits harder, glows brighter and lights its surroundings more. The pieces that fly off
    /// knock players about and slightly hurt monsters (not the holder, for a moment).
    /// </summary>
    [DefaultExecutionOrder(200)]
    internal class Laevateinn : MonoBehaviour
    {
        internal const string PrefabName = "Item Laevateinn";
        internal const string DisplayName = "Lævateinn";

        static readonly string[] PartNames = { "Hilt", "Blade", "Chains", "Case_TopBlock", "Case_TopPlate", "Case_Collar", "Case_EndCap",
            "Case_Lower_1", "Case_Lower_2", "Case_Lower_3", "Case_Lower_4", "Core_FrontPlate", "Core_GlowTop", "Core_Lower", "Core_EndCap" };
        enum M { None, Dark, Sheet, Hot, Gold }
        // part -> its look in forms 1..4 (None: gone); the same table the model's states are built from
        static readonly Dictionary<string, M[]> States = new Dictionary<string, M[]> {
            ["Hilt"] = new[] { M.Dark, M.Dark, M.Dark, M.Dark },
            ["Blade"] = new[] { M.None, M.None, M.None, M.Hot },
            ["Chains"] = new[] { M.Gold, M.None, M.None, M.None },
            ["Case_TopBlock"] = new[] { M.Dark, M.Hot, M.None, M.None }, ["Case_TopPlate"] = new[] { M.Dark, M.Hot, M.None, M.None },
            ["Case_Collar"] = new[] { M.Dark, M.Sheet, M.None, M.None }, ["Case_EndCap"] = new[] { M.Dark, M.Sheet, M.None, M.None },
            ["Case_Lower_1"] = new[] { M.Dark, M.Sheet, M.None, M.None }, ["Case_Lower_2"] = new[] { M.Dark, M.Sheet, M.None, M.None },
            ["Case_Lower_3"] = new[] { M.Dark, M.Sheet, M.None, M.None }, ["Case_Lower_4"] = new[] { M.Dark, M.Sheet, M.None, M.None },
            ["Core_FrontPlate"] = new[] { M.None, M.None, M.Sheet, M.None }, ["Core_GlowTop"] = new[] { M.None, M.None, M.Hot, M.None },
            ["Core_Lower"] = new[] { M.None, M.None, M.Sheet, M.None }, ["Core_EndCap"] = new[] { M.None, M.None, M.Sheet, M.None },
        };
        static readonly float[] Glow = { 0f, 1f, 1.6f, 2.6f };          // emission strength per form
        static readonly float[] LightPower = { 0f, 1.2f, 2.2f, 3.6f };   // the orange light per form

        // The model's axes (Blender -> Unity): the blade along +z from the hilt, its glowing edge side up (+y), its flats
        // facing +-x. Turned so the blade runs up the sword's y like REPO's and the edge side faces +z: REPO tilts a held
        // sword's top forward, so the edge faces forward and down.
        static readonly Quaternion Turn = Quaternion.Euler(0f, 180f, 0f) * Quaternion.LookRotation(Vector3.up, Vector3.forward);   // CJ: was upside down (case top facing down)
        static Vector3 meshOffset;
        static readonly Bounds[] formBounds = new Bounds[4];
        static Material dark, sheet, hot, gold;
        const string FormsKept = "limbusLaevForm";   // each sword's form, kept between levels in the run's own save (a new save starts clean)

        const string UsedKept = "limbusLaevUsed";    // and the charge it has spent toward the next seal, in tenths of a percent

        static Dictionary<string, int> SavedForm() => Kept(FormsKept);

        static Dictionary<string, int> Kept(string name)
        {
            var st = StatsManager.instance;
            if (!st) return null;
            if (!st.dictionaryOfDictionaries.ContainsKey(name)) st.dictionaryOfDictionaries.Add(name, new Dictionary<string, int>());
            return st.dictionaryOfDictionaries[name];
        }

        Material hotMine;   // this sword's own copy of the glowing core, so two swords don't fight over one glow

        const float Size = 1.2f;                  // CJ: about 20% bigger than the model as built
        static Vector3 ToItem(Vector3 m) => Turn * (m * Size) + meshOffset;

        internal static void BuildAndRegister()
        {
            const string basePath = "Items/Item Melee Sword";
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{basePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(PrefabName).transform);
            go.name = PrefabName;

            var healthy = go.transform.Find("Mesh Healthy");
            var broken = go.transform.Find("Mesh Broken");
            var baseMat = healthy ? healthy.GetComponent<MeshRenderer>().sharedMaterial : null;
            dark = Metal(Assets.MakeMaterial(baseMat, DisplayName + " sealed", Assets.LoadTexture("laev_dark_albedo"), 0.55f), 0.3f);
            sheet = Metal(Assets.MakeMaterial(baseMat, DisplayName + " metal", Assets.LoadTexture("laev_sheet_albedo"), 0.55f), 0.3f);
            hot = Assets.MakeMaterial(baseMat, DisplayName + " hot", Assets.LoadTexture("laev_sheet_albedo"), 0.5f);
            var emit = Assets.LoadTexture("laev_emit_albedo");
            if (hot.HasProperty("_EmissionTexture")) hot.SetTexture("_EmissionTexture", emit);
            if (hot.HasProperty("_EmissionMap")) hot.SetTexture("_EmissionMap", emit);
            hot.EnableKeyword("_EMISSION");
            gold = Metal(Assets.MakeMaterial(baseMat, DisplayName + " chains", Assets.LoadPalette("laev_chains_albedo"), 0.7f), 0.35f);   // full metal goes black in REPO

            var hiltMesh = Assets.LoadMesh("laev_hilt");
            var grip = go.transform.Find("Force Grab Point");
            Vector3 at = grip ? grip.localPosition : new Vector3(0f, -0.41f, 0f);
            meshOffset = at - Turn * (hiltMesh.bounds.center * Size);   // the hilt stays in the hand

            var parts = new GameObject("Laevateinn Parts").transform;
            parts.SetParent(go.transform, false);
            var partBounds = new Dictionary<string, Bounds>();
            foreach (var n in PartNames)
            {
                var g = new GameObject(n);
                g.transform.SetParent(parts, false);
                g.transform.localPosition = meshOffset; g.transform.localRotation = Turn; g.transform.localScale = Vector3.one * Size;
                var mesh = Assets.LoadMesh("laev_" + n.ToLowerInvariant());
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = Mat(States[n][0]);
                g.SetActive(States[n][0] != M.None);
                var mb = mesh.bounds;
                var b = new Bounds(ToItem(mb.center), Vector3.zero);
                for (int k = 0; k < 8; k++)
                    b.Encapsulate(ToItem(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
                partBounds[n] = b;
            }
            for (int f = 0; f < 4; f++)
            {
                bool first = true; var b = new Bounds();
                foreach (var n in PartNames)
                {
                    if (States[n][f] == M.None || n == "Chains") continue;
                    if (first) { b = partBounds[n]; first = false; } else b.Encapsulate(partBounds[n]);
                }
                formBounds[f] = b;
            }
            // REPO's sword mesh: hidden (the hilt is a part of ours)
            foreach (var t in new[] { healthy, broken })
                if (t) foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

            var light = new GameObject("Laevateinn Light").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.transform.localPosition = formBounds[3].center;
            light.type = LightType.Point; light.color = new Color(1f, 0.45f, 0.12f); light.range = 3.5f; light.intensity = 0f; light.shadows = LightShadows.None;

            Shape(go.transform, 0);
            var cube = go.transform.Find("ItemEquipCube");
            if (cube) { cube.localPosition = formBounds[0].center; cube.localScale = new Vector3(formBounds[0].size.x * 0.8f, formBounds[0].size.y, 0.06f); }
            Loot.FrameIcon(go, formBounds[0]);

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            if (!Plugin.LaevEnabled.Value) item.maxAmountInShop = 0;   // always registered (so a client whose config differs still has it); just never stocked
            item.description = "A sword of overwhelming heat, boxed in seals. Use up a charge and a seal comes off.";
            item.maxAmountInShop = 1;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.LaevPrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.LaevPrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            var melee = go.GetComponent<ItemMelee>();
            if (melee) { melee.turnWeapon = false; melee.customRotation = Quaternion.identity; melee.orientationOffset = Vector3.zero; }
            go.AddComponent<Laevateinn>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {value.valueMin:0}-{value.valueMax:0} (the sword's x{Plugin.LaevPrice.Value}); damage per form " +
                $"x{Plugin.LaevDamage[0].Value}/x{Plugin.LaevDamage[1].Value}/x{Plugin.LaevDamage[2].Value}/x{Plugin.LaevDamage[3].Value} of the sword's.");
        }

        static Material Metal(Material m, float metal) { if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal); return m; }

        static Material Mat(M m) => m == M.Dark ? dark : m == M.Sheet ? sheet : m == M.Hot ? hot : m == M.Gold ? gold : null;

        /// <summary>The sword's body, hitbox and swing point for a form (the parts it has then).</summary>
        static void Shape(Transform root, int f)
        {
            var b = formBounds[f];
            var box = root.Find("Semi Box Collider");
            if (box) { box.localPosition = b.center; box.localScale = new Vector3(b.size.x * 0.8f, b.size.y, Mathf.Max(0.05f, b.size.z * 0.8f)); }
            float stretch = b.max.y / 0.63f;              // REPO's sword blade ends about 0.63 up
            var hurt = root.Find("Hurt Collider Rotation/Hurt Collider");
            if (hurt)
            {
                if (!baseHurtSaved) { baseHurtScale = hurt.localScale; baseHurtPos = hurt.localPosition; baseHurtSaved = true; }
                hurt.localScale = Vector3.Scale(baseHurtScale, new Vector3(1.2f, stretch, 1.2f));
                hurt.localPosition = Vector3.Scale(baseHurtPos, new Vector3(1f, stretch, 1f));
            }
            var swing = root.Find("Swing Point");
            if (swing) swing.localPosition = new Vector3(0f, b.max.y * 0.85f, 0f);
        }
        static bool baseHurtSaved;
        static Vector3 baseHurtScale, baseHurtPos;

        // ------------------------------------------------------------------ in play

        int form;
        PhotonView view;
        ItemBattery battery;
        ItemAttributes attributes;
        PhysGrabObject grab;
        Light glow;
        HurtCollider[] hurts;
        int[] baseDamage, basePlayerDamage;
        readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
        bool sent;
        float seed;

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        bool inited;
        void Start() => Init();

        /// <summary>Its parts, found once: from Start, or from an RPC that got here first.</summary>
        void Init()
        {
            if (inited) return;
            inited = true;
            view = GetComponent<PhotonView>();
            battery = GetComponent<ItemBattery>();
            attributes = GetComponent<ItemAttributes>();
            grab = GetComponent<PhysGrabObject>();
            var lt = transform.Find("Laevateinn Light");
            glow = lt ? lt.GetComponent<Light>() : null;
            hurts = GetComponentsInChildren<HurtCollider>(true);
            baseDamage = new int[hurts.Length]; basePlayerDamage = new int[hurts.Length];
            for (int i = 0; i < hurts.Length; i++) { baseDamage[i] = hurts[i].enemyDamage; basePlayerDamage[i] = hurts[i].playerDamage; }
            var pr = transform.Find("Laevateinn Parts");
            foreach (Transform t in pr) parts[t.name] = t;
            seed = Random.value * 100f;
            Apply(0, false);
        }

        void OnDestroy() { if (hotMine) Destroy(hotMine); }

        Material HotMine() => hotMine ? hotMine : (hotMine = hot ? new Material(hot) : null);

        void Update()
        {
            // host: a sword carried over from an earlier level keeps its form
            if (IsHost && !sent && attributes && !string.IsNullOrEmpty(attributes.instanceName) && LevelGenerator.Instance && LevelGenerator.Instance.Generated)
            {
                sent = true;
                var kept = SavedForm();
                if (kept != null && kept.TryGetValue(attributes.instanceName, out int f) && f != form) Send(f, false);
                var spent = Kept(UsedKept);
                if (spent != null && spent.TryGetValue(attributes.instanceName, out int u)) used += u / 10f;
            }
            if (glow)
            {
                float flick = 0.85f + 0.15f * Mathf.PerlinNoise(seed, Time.time * 7f) + 0.05f * Mathf.Sin(Time.time * 31f + seed);
                glow.intensity = LightPower[form] * Plugin.LaevLight.Value * flick;
                if (form > 0 && hotMine && hotMine.HasProperty("_EmissionColor"))
                    hotMine.SetColor("_EmissionColor", Color.white * Glow[form] * Plugin.LaevGlow.Value * (0.9f + 0.1f * flick));
            }
        }

        float used;     // host: charge spent on hits since the last seal came off, in percent; recharging doesn't lower it

        /// <summary>Host: a hit just cost it this much charge.</summary>
        void Spend(float charge)
        {
            if (charge <= 0f || form >= 3) return;
            used += charge;
            KeepUsed();
        }

        void KeepUsed()
        {
            if (!sent) return;      // what an earlier level saved isn't read yet
            var spent = Kept(UsedKept);
            if (spent != null && attributes && !string.IsNullOrEmpty(attributes.instanceName)) spent[attributes.instanceName] = Mathf.RoundToInt(used * 10f);
        }

        /// <summary>Host: a full charge's worth is spent, or the bar is empty. Returns true when it unboxed (and refilled) instead of breaking.</summary>
        internal bool TryUnbox()
        {
            if (!IsHost || form >= 3) return false;
            if (battery) battery.SetBatteryLife(100);
            used = Mathf.Max(0f, used - 100f);
            KeepUsed();
            Send(form + 1, true);
            return true;
        }

        void Send(int f, bool burst)
        {
            var kept = SavedForm();
            if (kept != null && attributes && !string.IsNullOrEmpty(attributes.instanceName)) kept[attributes.instanceName] = f;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(LaevFormRPC), RpcTarget.All, f, burst);
            else LaevFormRPC(f, burst);
        }

        /// <summary>Everyone: the sword takes form f; with burst, the parts that come off fly.</summary>
        [PunRPC]
        public void LaevFormRPC(int f, bool burst, PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            Init();
            if (f < 0 || f > 3) return;
            Apply(f, burst);
        }

        void Apply(int f, bool burst)
        {
            int was = form;
            form = f;
            foreach (var kv in parts)
            {
                var m = States[kv.Key][f];
                if (burst && m == M.None && States[kv.Key][was] != M.None && kv.Value.gameObject.activeSelf) Fly(kv.Value);
                kv.Value.gameObject.SetActive(m != M.None);
                if (m != M.None) kv.Value.GetComponent<MeshRenderer>().sharedMaterial = m == M.Hot ? HotMine() : Mat(m);
            }
            Shape(transform, f);
            for (int i = 0; i < hurts.Length; i++)
                if (hurts[i])
                {
                    hurts[i].enemyDamage = Mathf.RoundToInt(baseDamage[i] * Plugin.LaevDamage[f].Value);
                    hurts[i].playerDamage = Mathf.RoundToInt(basePlayerDamage[i] * Plugin.LaevDamage[f].Value);
                }
            if (burst && f > was && f >= 1)   // Matthias's own unsealing sounds from Limbus (SFX_10: ch_1, rl_1, f_1)
                Assets.Play(Assets.LoadSound("laev_unseal" + f), transform, 1f, 25f);
            if (burst)
            {
                var shake = GameDirector.instance ? GameDirector.instance.CameraImpact : null;
                if (shake) shake.ShakeDistance(4f, 2f, 10f, transform.position, 0.3f);
                Plugin.Log.LogDebug($"[Laevateinn] unboxed to form {f + 1}");
            }
        }

        /// <summary>A part flies off: a loose copy (only on this computer) that knocks players and nicks monsters.</summary>
        void Fly(Transform part)
        {
            var g = new GameObject("Laevateinn Piece " + part.name);
            g.SetActive(false);
            g.transform.SetPositionAndRotation(part.position, part.rotation);
            g.transform.localScale = part.lossyScale;
            var mf = part.GetComponent<MeshFilter>();
            g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = part.GetComponent<MeshRenderer>().sharedMaterial;
            var mb = mf.sharedMesh.bounds;
            var col = g.AddComponent<BoxCollider>(); col.center = mb.center; col.size = Vector3.Max(mb.size, Vector3.one * 0.02f);
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = 0.6f; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            // its hit: a trigger a little bigger than the piece, REPO's own hurt logic (each player is knocked on their own
            // computer; monsters are hurt by the host)
            var hg = new GameObject("Hurt");
            hg.transform.SetParent(g.transform, false);
            var hb = hg.AddComponent<BoxCollider>(); hb.center = mb.center; hb.size = Vector3.Max(mb.size * 1.15f, Vector3.one * 0.06f);
            var h = hg.AddComponent<HurtCollider>();
            h.playerLogic = true; h.playerKill = false; h.playerDamage = 0; h.playerDamageCooldown = 1f;
            h.playerHitForce = Plugin.LaevKnock.Value; h.playerTumbleForce = Plugin.LaevKnock.Value; h.playerTumbleTime = 0.5f;
            h.enemyLogic = true; h.enemyDamage = Plugin.LaevPieceDamage.Value; h.enemyKill = false; h.enemyStun = false; h.enemyDamageCooldown = 1f;
            h.enemyHitForce = Plugin.LaevKnock.Value * 0.5f;
            h.physLogic = false;
            h.hasTimer = true; h.timer = 1.5f; h.destroyOnTimerEnd = false;
            var holder = grab && grab.playerGrabbing.Count > 0 ? grab.playerGrabbing[0].playerAvatar : null;
            if (holder) h.ignorePlayers.Add(holder);
            g.SetActive(true);
            Vector3 c = transform.TransformPoint(formBounds[0].center);
            Vector3 away = (g.transform.TransformPoint(mb.center) - c);
            away = (away.sqrMagnitude < 1e-4f ? Random.onUnitSphere : away.normalized) + Vector3.up * 0.6f + Random.insideUnitSphere * 0.4f;
            rb.linearVelocity = (grab && grab.rb ? grab.rb.linearVelocity : Vector3.zero) + away.normalized * Plugin.LaevFlySpeed.Value;
            rb.angularVelocity = Random.insideUnitSphere * 12f;
            if (holder) g.AddComponent<Unignore>().Set(h, holder, 0.3f);
            g.AddComponent<Fade>();
        }

        class Unignore : MonoBehaviour
        {
            HurtCollider h; PlayerAvatar p; float at;
            internal void Set(HurtCollider hc, PlayerAvatar pl, float t) { h = hc; p = pl; at = Time.time + t; }
            void Update() { if (Time.time >= at) { if (h) h.ignorePlayers.Remove(p); Destroy(this); } }
        }

        /// <summary>A piece lies a while, then shrinks away.</summary>
        class Fade : MonoBehaviour
        {
            float t; Vector3 s;
            void Start() => s = transform.localScale;
            void Update()
            {
                t += Time.deltaTime;
                if (t > 6f) transform.localScale = s * Mathf.Max(0f, 1f - (t - 6f) / 0.8f);
                if (t > 6.8f) Destroy(gameObject);
            }
        }

        [HarmonyPatch]
        internal static class BatteryPatch
        {
            /// <summary>Host: once a full charge's worth is spent (or the bar is empty), an unboxing form unboxes and refills instead of breaking.</summary>
            [HarmonyPatch(typeof(ItemMelee), "BatteryCheckLogic")]
            [HarmonyPrefix]
            static bool Check(ItemMelee __instance)
            {
                if (!SemiFunc.IsMasterClientOrSingleplayer()) return true;
                var l = __instance.GetComponent<Laevateinn>();
                if (!l) return true;
                var b = l.battery;
                if (!b || b.batteryLife > 0f && (l.form >= 3 || l.used < 99.95f)) return true;
                return !l.TryUnbox();
            }

            // the two places a hit takes charge: count what each one took
            [HarmonyPatch(typeof(ItemMelee), nameof(ItemMelee.EnemyOrPVPSwingHitRPC))]
            [HarmonyPrefix]
            static void BeforeEnemyHit(ItemMelee __instance, out float __state) => __state = Charge(__instance);

            [HarmonyPatch(typeof(ItemMelee), nameof(ItemMelee.EnemyOrPVPSwingHitRPC))]
            [HarmonyPostfix]
            static void AfterEnemyHit(ItemMelee __instance, float __state) => Took(__instance, __state);

            [HarmonyPatch(typeof(ItemMelee), nameof(ItemMelee.SwingHitRPC))]
            [HarmonyPrefix]
            static void BeforeHit(ItemMelee __instance, out float __state) => __state = Charge(__instance);

            [HarmonyPatch(typeof(ItemMelee), nameof(ItemMelee.SwingHitRPC))]
            [HarmonyPostfix]
            static void AfterHit(ItemMelee __instance, float __state) => Took(__instance, __state);

            static float Charge(ItemMelee m) => m.itemBattery ? Mathf.Max(0f, m.itemBattery.batteryLife) : 0f;

            static void Took(ItemMelee m, float before)
            {
                if (!SemiFunc.IsMasterClientOrSingleplayer()) return;
                var l = m.GetComponent<Laevateinn>();
                if (l) l.Spend(before - Charge(m));
            }
        }
    }
}
