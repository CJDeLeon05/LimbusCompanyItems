using System.Collections.Generic;
using System.Reflection;
using Photon.Pun;
using UnityEngine;

namespace LimbusCompanyItems
{
    /// <summary>
    /// Rien's ferrofluid weapon (Limbus Company): a gold tube holding a black fluid that takes a weapon's shape. A shop
    /// item built on REPO's whip, because one of its forms is that whip exactly; the other forms are rigid and swing
    /// like REPO's sword (its hold and hit settings are copied over), each scaled by its own damage, weight and knockback.
    /// Every time someone takes hold of it (picked up, or pulled out of an inventory slot) the host picks a form at random
    /// and the fluid grows out of the handle into it; let go and it sinks back to a bead in the mouth. The stiletto, rapier and
    /// lance lunge forward on [E]. The black spike at the bottom only shows while a form is out.
    /// </summary>
    [DefaultExecutionOrder(200)]        // after ItemMelee and the whip, so the form's settings win
    internal class Caduceus : MonoBehaviour
    {
        internal const string PrefabName = "Item Caduceus";
        internal const string DisplayName = "Caduceus";
        internal static readonly string[] Forms = { "Hatchet", "Stiletto", "BastardSword", "Rapier", "Hammer", "Greatsword", "Lance", "Scythe", "Spork", "Whip" };
        internal static readonly float[,] Defaults = {      // damage, weight, knockback (REPO's sword = 1)
            { 0.9f, 0.7f, 0.9f }, { 0.5f, 0.4f, 0.4f }, { 1f, 1f, 1f }, { 0.7f, 0.6f, 0.5f }, { 1.3f, 1.6f, 2f },
            { 1.6f, 1.8f, 1.4f }, { 1.1f, 1.5f, 1.2f }, { 1.2f, 1.3f, 1f }, { 0.3f, 0.3f, 0.3f } };
        const int Whip = 9, Stiletto = 1, Rapier = 3, Lance = 6, Scythe = 7, Hammer = 4, Spork = 8;

        // The model (Blender, exported to Unity axes): the handle runs along +z, its mouth (where the fluid comes out) at
        // the origin, the forms on along +z. Turned so that runs up the item's y, like REPO's melee weapons.
        // REPO's sword swings edge-first along its x (its flats face +-z): the model's flats face its +-x, so it is also
        // turned a quarter round the blade, putting the edges (and the hammer's face, the scythe's blade) along x.
        static readonly Quaternion Turn = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
        const float GripInModel = -0.105f;                  // the handle's middle, along the model's z

        static Vector3 meshOffset;
        static readonly Bounds[] formBounds = new Bounds[Forms.Length];    // each form, in the item's space
        static Dictionary<FieldInfo, object> swordMelee, whipMelee;
        // each form's sounds (swing loop, swing, hit, dink): the sword's for blades, the sledgehammer's for the hammer,
        // the frying pan's for the spork, the whip's own for the whip
        static readonly Sound[][] formSounds = new Sound[Forms.Length][];
        static Vector3 swordHurtLocal, swordHurtScale;

        internal static void BuildAndRegister()
        {
            const string basePath = "Items/Item Melee Whip", swordPath = "Items/Item Melee Sword";
            var basePrefab = Resources.Load<GameObject>(basePath);
            var swordPrefab = Resources.Load<GameObject>(swordPath);
            if (!basePrefab || !swordPrefab) throw new System.Exception($"\"{basePath}\" or \"{swordPath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(PrefabName).transform);
            go.name = PrefabName;

            // the rigid forms swing like the sword: its hold and hit settings, kept to switch back from the whip form
            var melee = go.GetComponent<ItemMelee>();
            var swordMeleeC = swordPrefab.GetComponent<ItemMelee>();
            whipMelee = Values(melee); swordMelee = Values(swordMeleeC);
            Apply(melee, swordMelee);
            Sound[] Set(ItemMelee m) => m ? new[] { m.soundSwingLoop, m.soundSwing, m.soundHit, m.soundDink } : null;
            var mine = Set(melee);
            Sound[] From(params string[] paths)
            {
                foreach (var pth in paths) { var pf = Resources.Load<GameObject>(pth); var im = pf ? pf.GetComponent<ItemMelee>() : null; if (im) return CopySounds(Set(im), mine); }
                Plugin.Log.LogWarning($"{DisplayName}: no sounds at {string.Join(" / ", paths)}; using the sword's.");
                return null;
            }
            var swordS = CopySounds(Set(swordMeleeC), mine);
            var hammerS = From("Items/Item Melee Sledge Hammer", "Items/Item Melee Sledgehammer") ?? swordS;
            var panS = From("Items/Item Melee Frying Pan") ?? swordS;
            for (int i = 0; i < Forms.Length; i++) formSounds[i] = i == Whip ? mine : i == Hammer ? hammerS : i == Spork ? panS : swordS;
            var hurt = go.transform.Find("Hurt Collider Rotation/Hurt Collider");
            var swordHurt = swordPrefab.transform.Find("Hurt Collider Rotation/Hurt Collider");
            if (!hurt || !swordHurt) throw new System.Exception("No hurt collider on the whip or the sword.");
            Apply(hurt.GetComponent<HurtCollider>(), Values(swordHurt.GetComponent<HurtCollider>()));
            hurt.parent.gameObject.SetActive(true); hurt.gameObject.SetActive(true);      // ItemMelee finds it at Start, then hides it
            hurt.parent.localPosition = Vector3.zero; hurt.parent.localRotation = Quaternion.identity;
            swordHurtLocal = swordHurt.localPosition; swordHurtScale = swordHurt.localScale;

            // looks
            var healthy = go.transform.Find("Mesh Healthy");
            var broken = go.transform.Find("Mesh Broken");
            // the sword's material, not the whip's: the whip's own handle material came out black in game
            var swordMesh = swordPrefab.transform.Find("Mesh Healthy");
            var baseMat = swordMesh && swordMesh.GetComponent<MeshRenderer>() ? swordMesh.GetComponent<MeshRenderer>().sharedMaterial
                        : healthy ? healthy.GetComponent<MeshRenderer>().sharedMaterial : null;
            var gold = Assets.MakeMaterial(baseMat, DisplayName, Assets.LoadPalette("rien_base_albedo"), 0.75f);
            if (gold.HasProperty("_Metallic")) gold.SetFloat("_Metallic", 0.3f);     // high metal reads as black in REPO's dark rooms
            var fluid = Assets.MakeMaterial(baseMat, DisplayName + " fluid", Assets.LoadPalette("rien_hatchet_albedo"), 0.93f);
            if (fluid.HasProperty("_Metallic")) fluid.SetFloat("_Metallic", 0.15f);
            // a wet, glossy black: not flat 0,0,0, with a cool sheen at the edges so its shape reads in the dark
            foreach (var c in new[] { "_BaseColor", "_Color", "_AlbedoColor" }) if (fluid.HasProperty(c)) fluid.SetColor(c, new Color(1.6f, 1.7f, 2.2f));
            if (fluid.HasProperty("_FresnelAmount")) fluid.SetFloat("_FresnelAmount", 0.55f);
            if (fluid.HasProperty("_FresnelColor")) fluid.SetColor("_FresnelColor", new Color(0.32f, 0.38f, 0.55f));
            var dim = new Material(gold) { name = DisplayName + " (broken)" };
            foreach (var c in new[] { "_BaseColor", "_Color", "_AlbedoColor" }) if (dim.HasProperty(c)) dim.SetColor(c, new Color(0.45f, 0.45f, 0.45f));

            var grip = go.transform.Find("Force Grab Point");
            Vector3 at = grip ? grip.localPosition : new Vector3(0f, -0.195f, 0f);
            meshOffset = at - Turn * new Vector3(0f, 0f, GripInModel);
            var baseMesh = Assets.LoadMesh("rien_base");
            foreach (var (t, m) in new[] { (healthy, gold), (broken, dim) })
            {
                if (!t) continue;
                t.localPosition = meshOffset; t.localRotation = Turn; t.localScale = Vector3.one;
                t.GetComponent<MeshFilter>().sharedMesh = baseMesh;
                t.GetComponent<MeshRenderer>().sharedMaterial = m;
                foreach (Transform ch in t) foreach (var r in ch.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
            var looks = new GameObject("Caduceus Fluid").transform;
            looks.SetParent(go.transform, false);
            Piece(looks, "Bud", "rien_bud", fluid);
            Piece(looks, "Spike", "rien_spike", fluid);
            for (int i = 0; i < Whip; i++)
            {
                var p = Piece(looks, Forms[i], "rien_" + Forms[i].ToLowerInvariant(), fluid);
                var mb = p.GetComponent<MeshFilter>().sharedMesh.bounds;
                var b = new Bounds(ToItem(mb.center, p.localRotation), Vector3.zero);
                for (int k = 0; k < 8; k++)
                    b.Encapsulate(ToItem(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)), p.localRotation));
                formBounds[i] = b;
            }
            // the whip form is REPO's whip, its lash in the same black fluid, coming out of the mouth
            var lash = go.transform.Find("Whip");
            if (lash)
            {
                lash.localPosition = meshOffset;
                // REPO's tentacle sets its renderer's material from its own field every frame: give it ours there too
                foreach (var t in lash.GetComponentsInChildren<SemiTentacle>(true)) t.material = fluid;
                foreach (var r in lash.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++) ms[i] = fluid;
                    r.sharedMaterials = ms;
                }
            }

            // the blade's own body (the whip's colliders are only the handle): one more box, sized to the form
            // the whip's handle colliders, moved onto our handle
            foreach (var hc in new[] { "Semi Capsule Collider", "Semi Box Collider (2)" })
            {
                var c = go.transform.Find(hc);
                if (c) c.localPosition = new Vector3(0f, at.y, 0f);
            }
            var box = go.transform.Find("Semi Box Collider (2)");
            if (box)
            {
                var blade = Object.Instantiate(box.gameObject, go.transform);
                blade.name = "Caduceus Blade Collider";
                foreach (var mr in blade.GetComponentsInChildren<MeshRenderer>(true)) mr.enabled = false;
                Rest(blade.transform);
            }
            var hb = new Bounds(meshOffset + new Vector3(0f, GripInModel, 0f), new Vector3(0.05f, 0.24f, 0.05f));
            var cube = go.transform.Find("ItemEquipCube");
            if (cube) { cube.localPosition = hb.center; cube.localScale = new Vector3(0.08f, hb.size.y, 0.08f); }
            Loot.FrameIcon(go, hb);

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            if (!Plugin.CaduceusEnabled.Value) item.maxAmountInShop = 0;   // always registered (so a client whose config differs still has it); just never stocked
            item.description = "A gold tube of black fluid. Take hold of it and the fluid becomes a weapon, never the same one twice in a row on purpose.";
            item.maxAmountInShop = 1;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.CaduceusPrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.CaduceusPrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<Caduceus>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");

            var sh = swordHurt.GetComponent<HurtCollider>();
            float swordMass = swordPrefab.GetComponent<Rigidbody>() ? swordPrefab.GetComponent<Rigidbody>().mass : 0f;
            Plugin.Log.LogInfo($"{DisplayName}: {value.valueMin:0}-{value.valueMax:0} (the whip's x{Plugin.CaduceusPrice.Value}). REPO's sword: enemy damage {sh.enemyDamage}, " +
                $"player damage {sh.playerDamage}, enemy hit force {sh.enemyHitForce}, phys hit force {sh.physHitForce}, mass {swordMass}.");
            for (int i = 0; i < Whip; i++)
                Plugin.Log.LogInfo($"  {Forms[i]}: enemy damage {Mathf.RoundToInt(sh.enemyDamage * Plugin.CaduceusDamage[i].Value)}, weight x{Plugin.CaduceusWeight[i].Value}, " +
                    $"knockback x{Plugin.CaduceusKnockback[i].Value}, reach {formBounds[i].max.y - meshOffset.y:0.00} m past the handle");
        }

        static Vector3 ToItem(Vector3 m, Quaternion q) => q * m + meshOffset;

        // CJ: the scythe came out facing the wrong way. Its mesh has the blade on the opposite side to the hatchet's,
        // so it's turned half round the handle to put the blade on the same side as the other forms' edges.
        static Quaternion TurnFor(string mesh) => mesh == "rien_scythe" ? Quaternion.Euler(0f, 180f, 0f) * Turn : Turn;

        static Transform Piece(Transform parent, string name, string mesh, Material mat)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = meshOffset; g.transform.localRotation = TurnFor(mesh);
            g.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(mesh);
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            g.SetActive(false);
            return g.transform;
        }

        static void Rest(Transform blade)
        {
            blade.localPosition = meshOffset + new Vector3(0f, -0.03f, 0f);
            blade.localScale = new Vector3(0.025f, 0.05f, 0.025f);
        }

        // ------------------------------------------------------------------ copying settings between components

        /// <summary>Copies of another weapon's sounds, playing through our own audio sources.</summary>
        static Sound[] CopySounds(Sound[] from, Sound[] ours)
        {
            if (from == null) return null;
            var r = new Sound[from.Length];
            for (int i = 0; i < from.Length; i++)
            {
                if (from[i] == null) { r[i] = ours[i]; continue; }
                var c = new Sound();
                foreach (var f in typeof(Sound).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (f.Name != "Source" && f.Name != "LowPassIgnoreColliders" && f.Name != "onLoopComplete") f.SetValue(c, f.GetValue(from[i]));
                c.Source = ours[i] != null ? ours[i].Source : null;
                r[i] = c;
            }
            return r;
        }

        static Dictionary<FieldInfo, object> Values(Component c)
        {
            var d = new Dictionary<FieldInfo, object>();
            foreach (var f in c.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (f.FieldType.IsValueType && !f.IsInitOnly) d[f] = f.GetValue(c);
            return d;
        }

        static void Apply(Component c, Dictionary<FieldInfo, object> d)
        {
            foreach (var kv in d)
            {
                if (kv.Key.Name == "currentState") continue;
                kv.Key.SetValue(c, kv.Value);
            }
        }

        // ------------------------------------------------------------------ the item in play

        PhysGrabObject grab;
        ItemMelee melee;
        ItemMeleeWhip whip;
        PhotonView view;
        Rigidbody rb;
        HurtCollider hurt;
        Transform hurtT, blade, swingPoint, bud, spike;
        Renderer[] lash;
        readonly Transform[] pieces = new Transform[Forms.Length];
        int baseDamage, basePlayerDamage;
        float baseEnemyForce, baseEnemyTorque, basePhysForce, basePhysTorque, baseTumble;
        float baseMass, baseMassOriginal;
        bool started;

        int form = -1;             // what is out now (-1: just the bead)
        int shown = -1;            // what is growing / shrinking
        float grow;                // 0..1
        bool wasHeld;
        int lastRoll = -1;
        int pending = -1;          // host: the form rolled on grab, waiting for the hold to settle and for room to grow
        float heldSince;
        Vector3 bladeFullPos, bladeFullScale;
        float bladeBottom;
        float cooldownUntil, pressedAt = -9f, thrustUntil;
        int pushSteps;
        Vector3 pushDir;

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        bool inited;
        void Start() => Init();

        /// <summary>Its parts, found once: from Start, or from an RPC that got here first.</summary>
        void Init()
        {
            if (inited) return;
            inited = true;
            grab = GetComponent<PhysGrabObject>();
            melee = GetComponent<ItemMelee>();
            whip = GetComponent<ItemMeleeWhip>();
            view = GetComponent<PhotonView>();
            rb = GetComponent<Rigidbody>();
            hurtT = transform.Find("Hurt Collider Rotation/Hurt Collider");
            hurt = hurtT ? hurtT.GetComponent<HurtCollider>() : null;
            if (hurt)
            {
                baseDamage = hurt.enemyDamage; basePlayerDamage = hurt.playerDamage;
                baseEnemyForce = hurt.enemyHitForce; baseEnemyTorque = hurt.enemyHitTorque;
                basePhysForce = hurt.physHitForce; basePhysTorque = hurt.physHitTorque; baseTumble = hurt.playerTumbleForce;
            }
            blade = transform.Find("Caduceus Blade Collider");
            swingPoint = transform.Find("Swing Point");
            var looks = transform.Find("Caduceus Fluid");
            bud = looks.Find("Bud"); spike = looks.Find("Spike");
            for (int i = 0; i < Whip; i++) pieces[i] = looks.Find(Forms[i]);
            var l = transform.Find("Whip");
            lash = l ? l.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            bud.gameObject.SetActive(true);
            SetForm(-1, true);
        }

        void Update()
        {
            Tell.Tick();
            if (!started && rb) { started = true; baseMass = rb.mass > 0f ? rb.mass : 0.1f; baseMassOriginal = grab ? grab.massOriginal : baseMass; ApplyMass(); }
            if (IsHost && grab)
            {
                bool held = grab.grabbed;
                if (held && !wasHeld) { pending = Roll(); heldSince = Time.time; }
                else if (!held && wasHeld) { pending = -1; Send(-1); }
                wasHeld = held;
                // emerge only once the hold has settled (lifted off the floor into the hold pose) and there's room
                if (held && pending >= 0 && Time.time > heldSince + 0.3f && Clear(pending)) { Send(pending); pending = -1; }
                if (thrustUntil > 0f && Time.time > thrustUntil) { thrustUntil = 0f; SetDamage(form, 1f); }
            }
            Animate();
            if (!grab || !grab.grabbedLocal || !Thrusts(form)) return;
            if (ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
            if (!SemiFunc.InputDown(InputKey.Interact) || Time.time < cooldownUntil || Time.time < pressedAt + 0.25f) return;
            pressedAt = Time.time;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(CaduceusThrustAskRPC), RpcTarget.MasterClient);
            else CaduceusThrustAskRPC();
        }

        static string hint;
        static string Hint => hint ??= DisplayName + " - Thrust <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        int Roll()
        {
            int n = Random.Range(0, Forms.Length);
            if (n == lastRoll && Forms.Length > 1) n = (n + Random.Range(1, Forms.Length)) % Forms.Length;
            lastRoll = n;
            return n;
        }

        static readonly Collider[] overlaps = new Collider[32];

        /// <summary>Host: would form n, full size in the pose it's held in now, fit without going into anything solid?</summary>
        bool Clear(int n)
        {
            if (n < 0 || n >= Whip) return true;
            var b = formBounds[n];
            float bottom = meshOffset.y + 0.06f;                 // from just past the mouth (the handle itself is in the hand)
            var lo = new Vector3(b.min.x, Mathf.Max(b.min.y, bottom), b.min.z);
            var c = (lo + b.max) * 0.5f; var half = (b.max - lo) * 0.5f;
            int k = Physics.OverlapBoxNonAlloc(transform.TransformPoint(c), Vector3.Max(half, Vector3.one * 0.01f), overlaps, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < k; i++)
            {
                var o = overlaps[i];
                if (!o || o.transform.IsChildOf(transform)) continue;
                if (o.GetComponentInParent<PlayerAvatar>() || o.GetComponentInParent<PlayerController>() || o.GetComponentInParent<PlayerTumble>()) continue;
                return false;
            }
            return true;
        }

        void Send(int n)
        {
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(CaduceusFormRPC), RpcTarget.All, n);
            else CaduceusFormRPC(n);
        }

        /// <summary>Everyone: the fluid takes form n (-1: sinks back into the handle).</summary>
        [PunRPC]
        public void CaduceusFormRPC(int n, PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            if (n < -1 || n >= Forms.Length) return;
            Init();
            SetForm(n, false);
        }

        void SetForm(int n, bool instant)
        {
            form = n;
            bool isWhip = n == Whip;
            if (whip) whip.enabled = isWhip;
            foreach (var r in lash) if (r) r.enabled = isWhip;
            if (melee) Apply(melee, isWhip ? whipMelee : swordMelee);
            var snd = n >= 0 ? formSounds[n] : null;
            if (melee && snd != null) { melee.soundSwingLoop = snd[0] ?? melee.soundSwingLoop; melee.soundSwing = snd[1] ?? melee.soundSwing; melee.soundHit = snd[2] ?? melee.soundHit; melee.soundDink = snd[3] ?? melee.soundDink; }
            if (melee && isWhip) melee.swingLogicOnly = true;
            if (spike) spike.gameObject.SetActive(n >= 0);
            if (n >= 0 && n < Whip)
            {
                var b = formBounds[n];
                float bottom = meshOffset.y, top = b.max.y, len = Mathf.Max(0.05f, top - bottom);
                float wide = n == Scythe ? 1.6f : n == Hammer ? 1.3f : 1f;
                if (hurtT)
                {
                    hurtT.localPosition = new Vector3(swordHurtLocal.x * wide, bottom + len * 0.5f, swordHurtLocal.z * wide);
                    hurtT.localScale = new Vector3(swordHurtScale.x * wide, len * 1.05f, swordHurtScale.z * wide);
                }
                if (blade)
                {
                    bladeFullPos = new Vector3(b.center.x, bottom + len * 0.5f, b.center.z);
                    bladeFullScale = new Vector3(Mathf.Max(0.02f, b.size.x), len, Mathf.Max(0.02f, b.size.z));
                    bladeBottom = bottom;
                    BladeGrow(instant ? 1f : 0.05f);
                }
                if (swingPoint) swingPoint.localPosition = new Vector3(0f, bottom + len * 0.85f, 0f);
                SetDamage(n, 1f);
            }
            else if (blade) Rest(blade);
            ApplyMass();
            if (n >= 0) { if (shown >= 0 && shown < Whip && pieces[shown]) pieces[shown].gameObject.SetActive(false); shown = n; grow = instant ? 1f : 0f; }
            else if (instant) { if (shown >= 0 && shown < Whip && pieces[shown]) pieces[shown].gameObject.SetActive(false); shown = -1; grow = 0f; }
            Plugin.Log.LogDebug($"[Caduceus] form {(n < 0 ? "none" : Forms[n])}");
        }

        void ApplyMass()
        {
            if (!rb || !started) return;
            float w = form >= 0 && form < Whip ? Plugin.CaduceusWeight[form].Value : 1f;
            rb.mass = baseMass * w;
            if (grab) grab.massOriginal = baseMassOriginal * w;
        }

        void SetDamage(int n, float k)
        {
            if (!hurt || n < 0 || n >= Whip) return;
            float d = Plugin.CaduceusDamage[n].Value * k, f = Plugin.CaduceusKnockback[n].Value;
            hurt.enemyDamage = Mathf.RoundToInt(baseDamage * d);
            hurt.playerDamage = Mathf.RoundToInt(basePlayerDamage * d);
            hurt.enemyHitForce = baseEnemyForce * f; hurt.enemyHitTorque = baseEnemyTorque * f;
            hurt.physHitForce = basePhysForce * f; hurt.physHitTorque = basePhysTorque * f; hurt.playerTumbleForce = baseTumble * f;
        }

        /// <summary>The fluid grows out of the mouth into the form, or sinks back to the bead.</summary>
        void Animate()
        {
            bool rigid = form >= 0 && form < Whip;
            if (bud) bud.gameObject.SetActive(form < 0 && (shown < 0 || shown >= Whip || grow <= 0.02f));
            if (shown < 0 || shown >= Whip) { if (form < 0) shown = -1; return; }
            var p = pieces[shown];
            if (!p) return;
            grow = Mathf.MoveTowards(grow, rigid && form == shown ? 1f : 0f, Time.deltaTime / (rigid ? 0.35f : 0.2f));
            p.gameObject.SetActive(grow > 0.01f);
            float s = grow >= 1f ? 1f : EaseOutBack(grow);
            float w = Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(s));
            p.localScale = new Vector3(w, w, s);              // the model's length runs along its z (the item's y)
            if (rigid && form == shown) BladeGrow(Mathf.Clamp01(grow));
            if (grow <= 0f && form != shown) { p.gameObject.SetActive(false); shown = form; grow = 0f; }
        }

        /// <summary>The blade's collider grows with the fluid, so it never appears full size inside something.</summary>
        void BladeGrow(float k)
        {
            if (!blade || form < 0 || form >= Whip) return;
            k = Mathf.Max(0.05f, k);
            float len = bladeFullScale.y * k;
            blade.localScale = new Vector3(bladeFullScale.x * Mathf.Lerp(0.3f, 1f, k), len, bladeFullScale.z * Mathf.Lerp(0.3f, 1f, k));
            blade.localPosition = new Vector3(bladeFullPos.x, bladeBottom + len * 0.5f, bladeFullPos.z);
        }

        static float EaseOutBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1f; x -= 1f; return 1f + c3 * x * x * x + c1 * x * x; }

        // ------------------------------------------------------------------ the thrust (stiletto, rapier, lance)

        static bool Thrusts(int f) => f == Stiletto || f == Rapier || f == Lance;   // CJ: the stiletto thrusts too

        [PunRPC]
        public void CaduceusThrustAskRPC()
        {
            if (!IsHost || Time.time < cooldownUntil || !Thrusts(form)) return;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(CaduceusThrustRPC), RpcTarget.All);
            else CaduceusThrustRPC();
        }

        /// <summary>Everyone: a lunge straight forward. The host pushes the weapon and turns the harder hit on.</summary>
        [PunRPC]
        public void CaduceusThrustRPC(PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            cooldownUntil = Time.time + Mathf.Max(0.2f, Plugin.CaduceusThrustCooldown.Value);
            if (!IsHost || !grab || !rb) return;
            var holder = grab.playerGrabbing.Count > 0 ? grab.playerGrabbing[0] : null;
            pushDir = holder && holder.playerAvatar ? holder.playerAvatar.PlayerVisionTarget.VisionTransform.forward : transform.up;
            pushSteps = 2;
            thrustUntil = Time.time + 0.45f;
            SetDamage(form, form == Lance ? Plugin.CaduceusLanceThrust.Value : Plugin.CaduceusRapierThrust.Value);
            grab.OverrideGrabStrength(0.15f, 0.3f);
            grab.OverrideKnockOutOfGrabDisable(0.5f);
            if (melee) melee.ForceSwing(0.45f);
        }

        void FixedUpdate()
        {
            if (pushSteps <= 0 || !rb || rb.isKinematic) return;
            pushSteps--;
            rb.AddForce(pushDir * (rb.mass * Mathf.Max(0f, Plugin.CaduceusThrustPush.Value) / 2f), ForceMode.Impulse);
        }
    }
}
