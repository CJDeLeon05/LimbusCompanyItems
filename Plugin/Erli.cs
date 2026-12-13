using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using TMPro;
using UnityEngine;

namespace LimbusCompanyItems
{
    /// <summary>
    /// Érlì (而立): a long wooden staff wound with red paper strips (CJ's sprite). A shop item built on REPO's baseball
    /// bat, so it swings and hits like it. Hold it and press [E] to spend 10 stamina on a Mang, a ring of light round the
    /// staff near its tip: each Mang adds 40 damage to the next hit, up to 5 of them (+200). They stay until a hit lands
    /// on a monster or a player, and that hit uses them all up.
    /// The holder's own game spends the stamina (it owns it) and asks the host; the host keeps the count and tells
    /// everyone, so every game shows the same rings and the host (who deals the hits) uses the same damage.
    /// </summary>
    internal class Erli : MonoBehaviour
    {
        internal const string PrefabName = "Item Erli";
        internal const string DisplayName = "Érlì";
        const string Mesh = "erli";
        internal const int MangMax = 5, MangDamage = 40;
        internal const float MangStamina = 10f;
        const float MangKnockback = 0.2f;           // each Mang adds 20% to the hit's knockback

        // The model runs along its own z from the butt (z = 0) to the tip (z = 1.61); turned so it runs up the bat's y.
        static readonly Quaternion Turn = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
        const float GripInMesh = 0.2f;              // held 20 cm up from the butt, like a bat by its handle
        const float TipInMesh = 1.58f;
        const float Scale = 1.4f;                   // the model, made 40% bigger in game
        static Vector3 meshOffset;
        static Vector3 ToItem(float z) => Turn * new Vector3(0f, 0f, z * Scale) + meshOffset;

        internal static void BuildAndRegister()
        {
            const string basePath = "Items/Item Melee Baseball Bat";
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{basePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(PrefabName).transform);
            go.name = PrefabName;

            var healthy = go.transform.Find("Mesh Healthy");
            var broken = go.transform.Find("Mesh Broken");
            var baseMat = healthy ? healthy.GetComponent<MeshRenderer>().sharedMaterial : null;
            var mesh = Assets.LoadMesh(Mesh);
            var albedo = Assets.LoadTexture(Mesh + "_albedo");
            var mat = Assets.MakeMaterial(baseMat, DisplayName, albedo, 0.2f);
            var dim = new Material(mat) { name = DisplayName + " (broken)" };
            foreach (var c in new[] { "_BaseColor", "_Color", "_AlbedoColor" }) if (dim.HasProperty(c)) dim.SetColor(c, new Color(0.45f, 0.45f, 0.45f));

            var grip = go.transform.Find("Force Grab Point");
            Vector3 at = grip ? grip.localPosition : new Vector3(0f, -0.558f, 0f);
            meshOffset = at - Turn * new Vector3(0f, 0f, GripInMesh * Scale);
            foreach (var (t, m) in new[] { (healthy, mat), (broken, dim) })
            {
                if (!t) continue;
                t.localPosition = meshOffset; t.localRotation = Turn; t.localScale = Vector3.one * Scale;
                t.GetComponent<MeshFilter>().sharedMesh = mesh;
                t.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
            float butt = ToItem(0f).y, top = ToItem(mesh.bounds.max.z).y, split = at.y + 0.15f * Scale;
            // its body: a capsule over the long part above the hands, boxes for the handle and the butt
            void Place(string name, float y0, float y1, float thick)
            {
                var t = go.transform.Find(name);
                if (t) { t.localPosition = new Vector3(0f, (y0 + y1) / 2f, 0f); t.localRotation = Quaternion.identity; t.localScale = new Vector3(thick, (y1 - y0) / (name.Contains("Capsule") ? 2f : 1f), thick); }
            }
            Place("Semi Capsule Collider", split, top, 0.09f * Scale);
            Place("Semi Box Collider (2)", at.y - 0.1f * Scale, split, 0.07f * Scale);
            Place("Semi Box Collider (3)", butt, at.y - 0.1f * Scale, 0.08f * Scale);
            var cube = go.transform.Find("ItemEquipCube");
            if (cube) { cube.localPosition = new Vector3(0f, (butt + top) / 2f, 0f); cube.localScale = new Vector3(0.09f * Scale, top - butt, 0.09f * Scale); }
            float stretch = (top - at.y) / 1.04f;          // the bat reaches about 1.04 above where it's held
            var hurtRot = go.transform.Find("Hurt Collider Rotation");
            var hurt = hurtRot ? hurtRot.Find("Hurt Collider") : null;
            if (hurt) { hurt.localScale = Vector3.Scale(hurt.localScale, new Vector3(1f, stretch, 1f)); hurt.localPosition = Vector3.Scale(hurt.localPosition, new Vector3(1f, stretch, 1f)); }
            var swing = go.transform.Find("Swing Point");
            if (swing) swing.localPosition = new Vector3(0f, top * 0.9f, 0f);
            foreach (var n in new[] { "Particle Swing", "Block Dink", "Particles", "Particles Ground Hit" })
            {
                var p = go.transform.Find(n);
                if (p) p.localPosition = new Vector3(p.localPosition.x, p.localPosition.y * stretch, p.localPosition.z);
            }
            Loot.FrameIcon(go, new Bounds(new Vector3(0f, (butt + top) / 2f, 0f), new Vector3(0.09f * Scale, top - butt, 0.09f * Scale)));

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "A long staff wound in red paper. [E] spends stamina on a ring of light that hits harder.";
            item.maxAmountInShop = Plugin.ErliEnabled.Value ? 1 : 0;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.ErliPrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.ErliPrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<Erli>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {value.valueMin:0}-{value.valueMax:0} (the bat's x{Plugin.ErliPrice.Value}).");
        }

        PhysGrabObject grab;
        PhotonView view;
        HurtCollider[] hurts;
        int[] baseEnemy, basePlayer;
        float[] baseEnemyForce, basePlayerForce, basePhysForce;
        int mangs;                  // everyone: how many rings are lit
        bool spend;                 // host: a hit landed this frame; put the rings out once it's done
        float pressedAt = -9f;
        int pending;                // holder: Mangs asked for that the host hasn't lit yet
        Transform[] rings;
        float killedAt = -9f;
        Light glow;
        static Material ringMat;
        static Mesh ringMesh;

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        static string hint;
        static string Hint()
        {
            if (hint != null) return hint;
            string name = DisplayName;
            var text = ItemInfoUI.instance ? ItemInfoUI.instance.GetComponentInChildren<TMP_Text>(true) : null;
            if (text && text.font && !text.font.HasCharacters(name, out var missing, true, true))
            {
                Plugin.Log.LogDebug($"{DisplayName}: the game's font has no \"{string.Concat(System.Array.ConvertAll(missing, c => char.ConvertFromUtf32((int)c)))}\"; showing \"Erli\".");
                name = "Erli";
            }
            return hint = name + " - Mang <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";
        }

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            hurts = GetComponentsInChildren<HurtCollider>(true);
            baseEnemy = new int[hurts.Length]; basePlayer = new int[hurts.Length];
            baseEnemyForce = new float[hurts.Length]; basePlayerForce = new float[hurts.Length]; basePhysForce = new float[hurts.Length];
            for (int i = 0; i < hurts.Length; i++)
            {
                baseEnemy[i] = hurts[i].enemyDamage; basePlayer[i] = hurts[i].playerDamage;
                baseEnemyForce[i] = hurts[i].enemyHitForce; basePlayerForce[i] = hurts[i].playerHitForce; basePhysForce[i] = hurts[i].physHitForce;
                var h = hurts[i];
                h.onImpactEnemy?.AddListener(() => HitEnemy(h));
                h.onImpactPlayer?.AddListener(() => HitPlayer(h));
                h.onImpactPhysObject?.AddListener(Landed);
            }
            MakeRings();
            SwapSwingSound();
        }

        // ---- sounds: Jia Qiu's, from the Canto 8 story scene where he lights five Mangs on the staff ----------------

        static readonly HashSet<Sound> swingSounds = new HashSet<Sound>();

        /// <summary>The bat's whoosh on each swing becomes the staff's swing. The hit thuds and the wind loop stay the bat's.</summary>
        void SwapSwingSound()
        {
            var melee = GetComponent<ItemMelee>();
            if (!melee || melee.soundSwing == null) return;
            var s = (Sound)typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(melee.soundSwing, null);
            s.Sounds = new[] { Assets.LoadSound("erli_swing") };
            s.Source = null;
            s.Volume = 0.6f; s.VolumeRandom = 0.05f; s.Pitch = 1f; s.PitchRandom = 0.04f;
            melee.soundSwing = s;
            swingSounds.Add(s);
            mySwing = s;
        }

        Sound mySwing;
        void OnDestroy() { if (mySwing != null) swingSounds.Remove(mySwing); }

        [HarmonyPatch]
        internal static class Hooks
        {
            /// <summary>The bat plays a quick second swing an octave up; the staff's swing keeps its own pitch.</summary>
            [HarmonyPatch(typeof(Sound), nameof(Sound.Play), new[] { typeof(Transform), typeof(float), typeof(float), typeof(float), typeof(float) })]
            [HarmonyPrefix]
            static void SwingPitch(Sound __instance) { if (swingSounds.Contains(__instance)) __instance.Pitch = 1f; }

            /// <summary>Host: remember which monster just died, so the hit that did it can tell.</summary>
            [HarmonyPatch(typeof(EnemyHealth), "Death")]
            [HarmonyPostfix]
            static void Died(EnemyHealth __instance) { lastDied = __instance; lastDiedFrame = Time.frameCount; }
        }

        static EnemyHealth lastDied;
        static int lastDiedFrame = -1;

        /// <summary>Host: a hurt box hit a monster (its damage is already dealt).</summary>
        void HitEnemy(HurtCollider h)
        {
            Landed();
            var e = h ? h.onImpactEnemyEnemy : null;
            if (e && e.HasHealth && e.Health == lastDied && lastDiedFrame == Time.frameCount) Killed();
        }

        /// <summary>The hit player's own game: a hurt box hit them.</summary>
        void HitPlayer(HurtCollider h)
        {
            if (IsHost) Landed();
            else if (mangs > 0 && view) view.RPC(nameof(SpendRPC), RpcTarget.MasterClient);
            var p = h ? h.onImpactPlayerAvatar : null;
            if (p && p.playerHealth && p.playerHealth.health <= 0) Killed();
        }

        void Killed()
        {
            if (mangs <= 0) return;                     // only a blow carrying Mangs
            if (Time.time < killedAt + 0.5f) return;
            killedAt = Time.time;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(KillRPC), RpcTarget.All);
            else KillRPC();
        }

        /// <summary>Everyone: a blow from the staff, with Mangs lit, killed something.</summary>
        [PunRPC]
        public void KillRPC() => Assets.Play(Assets.LoadSound("erli_kill"), transform, 1f, 25f);

        void Update()
        {
            Tell.Tick();
            if (!grab || !grab.grabbedLocal) return;
            if (ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint());
            if (!SemiFunc.InputDown(InputKey.Interact) || !SemiFunc.RunIsLevel() && !SemiFunc.RunIsShop() && !SemiFunc.RunIsArena()) return;
            if (Time.time > pressedAt + 1f) pending = 0;            // a request the host never answered
            if (Time.time < pressedAt + 0.2f || mangs + pending >= MangMax) return;
            var pc = PlayerController.instance;
            var me = PlayerAvatar.instance;
            if (!pc || pc.InputDisableTimer > 0f || me && me.isTumbling) return;
            if (pc.EnergyCurrent < MangStamina * (pending + 1)) return;
            pressedAt = Time.time;
            pending++;                                 // the stamina goes when the host lights it (MangsRPC)
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(MangRPC), RpcTarget.MasterClient);
            else MangRPC();
        }

        /// <summary>Host: the holder lit a Mang.</summary>
        [PunRPC]
        public void MangRPC(PhotonMessageInfo info = default)
        {
            if (!IsHost || mangs >= MangMax) return;
            if (info.Sender != null && grab && !grab.playerGrabbing.Exists(p => p && p.playerAvatar && p.playerAvatar.photonView.Owner == info.Sender)) return;
            Send(mangs + 1, info.Sender != null ? info.Sender.ActorNumber : -1);
        }

        /// <summary>Host: a hit on a player landed on that player's own game.</summary>
        [PunRPC]
        public void SpendRPC() => Landed();

        /// <summary>Host: one of its hurt boxes just hit a monster, a player or an object.</summary>
        void Landed() { if (IsHost && mangs > 0) spend = true; }

        void LateUpdate()
        {
            if (!spend) return;
            spend = false;                            // the hit already took its damage this frame; now put them out
            Send(0);
        }

        void Send(int n, int lighter = -1)
        {
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(MangsRPC), RpcTarget.All, n, lighter);
            else MangsRPC(n, lighter);
        }

        /// <summary>Everyone: this many Mangs are lit now.</summary>
        [PunRPC]
        public void MangsRPC(int n, int lighter, PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            n = Mathf.Clamp(n, 0, MangMax);
            // the one who lit it pays for it (singleplayer: always the local player)
            bool mine = n > mangs && (lighter < 0 ? !SemiFunc.IsMultiplayer() : PhotonNetwork.LocalPlayer != null && PhotonNetwork.LocalPlayer.ActorNumber == lighter);
            if (mine)
            {
                if (pending > 0) pending--;
                var pc = PlayerController.instance;
                if (pc) pc.EnergyCurrent = Mathf.Max(0f, pc.EnergyCurrent - MangStamina);
            }
            if (n < mangs) StartCoroutine(Burst(mangs));
            if (n > mangs) Assets.Play(Assets.LoadSound(n >= MangMax ? "erli_mang5" : "erli_mang"), transform, 1f, 20f);
            mangs = n;
            for (int i = 0; i < hurts.Length; i++)
            {
                if (!hurts[i]) continue;
                hurts[i].enemyDamage = baseEnemy[i] + MangDamage * n;
                if (basePlayer[i] > 0) hurts[i].playerDamage = basePlayer[i] + MangDamage * n;
                hurts[i].enemyHitForce = baseEnemyForce[i] * (1f + MangKnockback * n);
                hurts[i].playerHitForce = basePlayerForce[i] * (1f + MangKnockback * n);
                hurts[i].physHitForce = basePhysForce[i] * (1f + MangKnockback * n);
            }
            for (int i = 0; i < rings.Length; i++) rings[i].gameObject.SetActive(i < n);
            if (glow) glow.intensity = n * 0.5f;                                     // a steady glow, brighter with each Mang
        }

        // ---- the rings ----------------------------------------------------------------------------------------------

        void MakeRings()
        {
            if (!ringMesh) ringMesh = Torus(0.1125f, 0.007f, 40, 8);   // 50% wider than first made
            if (!ringMat)
            {
                var shader = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
                ringMat = new Material(shader) { name = DisplayName + " Mang" };
                ringMat.color = new Color(1f, 0.9f, 0.55f);
            }
            rings = new Transform[MangMax];
            for (int i = 0; i < MangMax; i++)
            {
                var r = new GameObject("Mang " + (i + 1)) { layer = gameObject.layer };
                r.transform.SetParent(transform, false);
                r.transform.localPosition = ToItem(TipInMesh - 0.1f - 0.14f * (MangMax - 1 - i));   // the first lights lowest, the rest climb to the tip
                r.transform.localScale = Vector3.one * Scale;
                r.AddComponent<MeshFilter>().sharedMesh = ringMesh;
                var mr = r.AddComponent<MeshRenderer>(); mr.sharedMaterial = ringMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.SetActive(false);
                rings[i] = r.transform;
            }
            var l = new GameObject("Mang Light") { layer = gameObject.layer };
            l.transform.SetParent(transform, false);
            l.transform.localPosition = ToItem(TipInMesh - 0.38f);
            glow = l.AddComponent<Light>();
            glow.type = LightType.Point; glow.color = new Color(1f, 0.85f, 0.5f); glow.range = 2.5f; glow.intensity = 0f; glow.shadows = LightShadows.None;
        }

        /// <summary>When a hit uses them up: the lit rings flare out and fade.</summary>
        IEnumerator Burst(int lit)
        {
            var copies = new GameObject[lit];
            for (int i = 0; i < lit; i++)
            {
                copies[i] = Instantiate(rings[i].gameObject, rings[i].parent);
                copies[i].SetActive(true);
            }
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                foreach (var c in copies) if (c) c.transform.localScale = Vector3.one * Scale * (1f + t * 8f);
                yield return null;
            }
            foreach (var c in copies) if (c) Destroy(c);
        }

        static Mesh Torus(float radius, float tube, int seg, int sides)
        {
            var v = new Vector3[seg * sides]; var tri = new int[seg * sides * 6];
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < sides; j++)
                {
                    float a = 2f * Mathf.PI * i / seg, b = 2f * Mathf.PI * j / sides;
                    var c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    v[i * sides + j] = c * (radius + tube * Mathf.Cos(b)) + Vector3.up * tube * Mathf.Sin(b);
                    int i2 = (i + 1) % seg, j2 = (j + 1) % sides, k = (i * sides + j) * 6;
                    tri[k] = i * sides + j; tri[k + 1] = i * sides + j2; tri[k + 2] = i2 * sides + j;
                    tri[k + 3] = i2 * sides + j; tri[k + 4] = i * sides + j2; tri[k + 5] = i2 * sides + j2;
                }
            var m = new Mesh { name = "Mang", vertices = v, triangles = tri };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
