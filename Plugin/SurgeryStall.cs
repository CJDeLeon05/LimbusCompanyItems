using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LimbusCompanyItems
{
    /// <summary>
    /// The surgery stall (CJ's design): one booth from the assembly line, found in levels as REPO's own Tall loot. Hold it and press [E] and you're shut inside, in surgery.
    /// A terminal comes up on your screen asking "Do you love the city you live in?", three times.
    ///   Yes three times: an operation. -HealthPerSurgery max health (never below MinHealth) for +1 strength, the same
    ///     stat as REPO's strength upgrade. Kept for the run, and it can be done again.
    ///   No three times: the whole stall explodes. It hurts the one inside and throws everyone near; the stall is gone.
    ///   Anything else: nothing. The door opens and you step out.
    /// The one inside answers in their own game and sends the three answers to the host, who decides and tells everyone.
    /// Each surgery is counted in a save dictionary of the game's (limbusSurgery: steamID -> max health taken), so max health
    /// comes back lowered at every level the way REPO's own upgrades come back raised.
    /// </summary>
    internal class SurgeryStall : MonoBehaviour
    {
        internal const string LootName = "Valuable Surgery Stall";
        internal const string DisplayName = "Have You Become Strong?";   // CJ's name for the surgery stall
        const string Mesh = "surgerystall", DisplayMesh = "surgerystall_display", MonitorMesh = "surgerystall_monitor", DoorMesh = "surgerystall_door";
        static readonly Vector3 Hinge = new Vector3(-0.4698f, 0f, -0.522f);   // the door's left edge, in the model
        const float DoorOpen = 100f, DoorTime = 0.4f;
        internal const string Surgeries = "limbusSurgery";
        const int MinHealth = 10;
        // CJ: REPO's Tall loot. Its volume is 2.4 wide, 3 tall, 1.2 deep, running forward from the spot (wall behind);
        // the stall (1.18 x 2.92 x 1.12, door 1.94 m) sits in it from 0.03 to 1.15 forward, the door facing out.
        const float Forward = 0.59f;
        internal static readonly Vector3 PlaceHalf = new Vector3(0.6f, 1.46f, 0.58f);
        static readonly Vector3 Inside = new Vector3(0f, 0.18f, Forward);      // where the one inside stands
        static readonly Vector3 Outside = new Vector3(0f, 0.1f, Forward + 1.05f);    // where they step out (in front of the door)
        internal static PrefabRef Prefab;
        static Material segOff, segOn;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(new[] { "Valuables/04 Big/Valuable Manor Television", "Valuables/04 Big/Valuable Museum Boombox" },
                                        LootName, out var baseMat, out var box);
            Loot.Mass(go, 6f);
            // the model's door faces its -z; turned round so the door faces +z, away from the wall it's set against
            var model = new GameObject("Stall Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            model.transform.localPosition = new Vector3(0f, 0f, Forward);
            model.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Mesh);
            model.AddComponent<MeshRenderer>().sharedMaterial = Assets.MakeMaterial(baseMat, DisplayName, Assets.LoadTexture(Mesh + "_albedo"), 0.35f);
            // CJ: the door swings open (outward, into the room) to let them in or out, and shuts again
            var hinge = new GameObject("Stall Door Hinge") { layer = go.layer };
            hinge.transform.SetParent(model.transform, false);
            hinge.transform.localPosition = Hinge;
            var door = new GameObject("Stall Door") { layer = go.layer };
            door.transform.SetParent(hinge.transform, false);
            door.transform.localPosition = -Hinge;
            door.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(DoorMesh);
            door.AddComponent<MeshRenderer>().sharedMaterial = Assets.MakeMaterial(baseMat, DisplayName + " Door", Assets.LoadTexture(DoorMesh + "_albedo"), 0.35f);
            var seg = new GameObject("Stall Display") { layer = go.layer };
            seg.transform.SetParent(model.transform, false);
            seg.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(DisplayMesh);
            var tex = Assets.LoadTexture(DisplayMesh + "_albedo");
            segOff = Assets.MakeMaterial(baseMat, DisplayName + " Display", tex, 0.6f);
            segOn = Assets.MakeMaterial(baseMat, DisplayName + " Display On", tex, 0.6f);
            foreach (var t in new[] { "_EmissionTexture", "_EmissionMap" }) if (segOn.HasProperty(t)) segOn.SetTexture(t, tex);
            if (segOn.HasProperty("_EmissionColor")) segOn.SetColor("_EmissionColor", Color.white * 2.5f);
            segOn.EnableKeyword("_EMISSION");
            seg.AddComponent<MeshRenderer>().sharedMaterial = segOff;
            // CJ: the little monitor inside shows the question to anyone looking in, and lights the inside a little
            var mon = new GameObject("Stall Monitor") { layer = go.layer };
            mon.transform.SetParent(model.transform, false);
            mon.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(MonitorMesh);
            var mTex = Assets.LoadTexture(MonitorMesh + "_albedo");
            var mm = Assets.MakeMaterial(baseMat, DisplayName + " Monitor", mTex, 0.7f);
            foreach (var t in new[] { "_EmissionTexture", "_EmissionMap" }) if (mm.HasProperty(t)) mm.SetTexture(t, mTex);
            if (mm.HasProperty("_EmissionColor")) mm.SetColor("_EmissionColor", Color.white * 0.8f);
            mm.EnableKeyword("_EMISSION");
            mon.AddComponent<MeshRenderer>().sharedMaterial = mm;
            var light = new GameObject("Stall Monitor Light");
            light.transform.SetParent(model.transform, false);
            light.transform.localPosition = new Vector3(0f, 1.48f, 0.25f);
            var l = light.AddComponent<Light>();
            l.type = LightType.Point; l.range = 1.3f; l.intensity = 0.7f; l.color = new Color(0.45f, 1f, 0.55f); l.shadows = LightShadows.None;
            var tg = new GameObject("Stall Monitor Text", typeof(RectTransform)) { layer = go.layer };
            tg.transform.SetParent(model.transform, false);
            tg.transform.localPosition = new Vector3(0f, 1.479f, 0.392f);
            tg.AddComponent<TextMeshPro>().text = Idle;   // set up properly in Start, once it's live (SetUpMonitor)

            Loot.FitBox(box, new Bounds(new Vector3(0f, 1.46f, Forward), new Vector3(1.18f, 2.92f, 1.12f)));
            Loot.SetValue(go, ValuableVolume.Type.Tall, Plugin.StallValueMin.Value, Plugin.StallValueMax.Value, DisplayName);
            Loot.Feel(go, null, "Strong+", null);
            go.AddComponent<SurgeryStall>();
            Prefab = Loot.Register(go, Plugin.StallSpawns.Value);
        }

        const string Idle = "DO YOU LOVE THE CITY YOU LIVE IN?";
        /// <summary>For ModTestKit's MISC tab (found by reflection, as SCPItems' machines are).</summary>
        internal static string SpawnForTest() => Placer.PlaceForTest(Prefab, PlaceHalf, DisplayName);

        PhysGrabObject grab;
        PhotonView view;
        TMP_Text monitor;
        Transform doorHinge;
        Coroutine swinging;
        static HingeAudio doorSounds;

        /// <summary>Everyone: the door swings open, waits a moment, and swings shut.</summary>
        void SwingDoor()
        {
            if (!doorHinge) return;
            if (swinging != null) StopCoroutine(swinging);
            swinging = StartCoroutine(Swing());
        }

        IEnumerator Swing()
        {
            DoorSound(true);
            yield return Turn(DoorOpen);
            yield return new WaitForSeconds(0.7f);
            yield return Turn(0f);
            DoorSound(false);
            swinging = null;
        }

        IEnumerator Turn(float to)
        {
            float from = doorHinge.localEulerAngles.y; if (from > 180f) from -= 360f;
            for (float t = 0f; t < DoorTime; t += Time.deltaTime)
            {
                if (!doorHinge) yield break;
                doorHinge.localRotation = Quaternion.Euler(0f, Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / DoorTime)), 0f);
                yield return null;
            }
            if (doorHinge) doorHinge.localRotation = Quaternion.Euler(0f, to, 0f);
        }

        /// <summary>A REPO door's own open / close sound (borrowed from any hinged door in the level).</summary>
        void DoorSound(bool open)
        {
            if (!doorSounds)
            {
                var h = FindAnyObjectByType<PhysGrabHinge>();
                if (h) doorSounds = h.hingeAudio;
            }
            if (!doorSounds) return;
            try { (open ? doorSounds.Open : doorSounds.Close)?.Play(doorHinge ? doorHinge.position : transform.position); } catch (System.Exception) { }
        }
        MeshRenderer display;
        Collider[] mine;
        PlayerAvatar inside;
        bool gone;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            var d = transform.Find("Stall Model/Stall Display");
            display = d ? d.GetComponent<MeshRenderer>() : null;
            doorHinge = transform.Find("Stall Model/Stall Door Hinge");
            var mt = transform.Find("Stall Model/Stall Monitor Text");
            monitor = mt ? mt.GetComponent<TMP_Text>() : null;
            SetUpMonitor();
            mine = GetComponentsInChildren<Collider>(true);
        }

        static string hint;
        static string Hint => hint ??= "Have You Become Strong? <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";   // CJ's wording
        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        void Update()
        {
            Tell.Tick();
            if (grab && grab.grabbedLocal && !inside && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
            if (!inside && !gone && SemiFunc.RunIsLevel() && grab && grab.grabbedLocal && SemiFunc.InputDown(InputKey.Interact)
                && PlayerAvatar.instance && !PlayerAvatar.instance.deadSet)
            {
                int me = PlayerAvatar.instance.photonView ? PlayerAvatar.instance.photonView.ViewID : -1;
                if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(StallInRPC), RpcTarget.MasterClient, me);
                else StallInRPC(me);
            }
            // the red segments: dark when empty, blinking while someone's in surgery
            if (display) display.sharedMaterial = inside && Mathf.Repeat(Time.time, 0.8f) < 0.5f ? segOn : segOff;

            if (!inside) return;
            if (!inside.gameObject || inside.deadSet || (!inside.isActiveAndEnabled && !inside.deadSet)) { Let(false); return; }
            if (inside.isLocal) Hold();
        }

        void FixedUpdate() { if (inside && inside.isLocal && !inside.deadSet) Hold(); }

        // ------------------------------------------------------------------ the host

        [PunRPC]
        public void StallInRPC(int who, PhotonMessageInfo info = default)
        {
            if (!IsHost || inside || gone || !SemiFunc.RunIsLevel()) return;
            var p = WhoIs(who);
            if (!p || p.deadSet || p.isDisabled) return;
            if (info.Sender != null && p.photonView && p.photonView.Owner != info.Sender) return;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(StallTakeRPC), RpcTarget.All, who);
            else StallTakeRPC(who);
        }

        /// <summary>Host: the one inside has answered three times (1: yes, 0: no, per answer).</summary>
        [PunRPC]
        public void StallAnswersRPC(bool a, bool b, bool c, PhotonMessageInfo info = default)
        {
            if (!IsHost || !inside || gone) return;
            if (info.Sender != null && inside.photonView && inside.photonView.Owner != info.Sender) return;
            int outcome = a && b && c ? 1 : !a && !b && !c ? 2 : 0;
            int who = inside.photonView ? inside.photonView.ViewID : -1;
            Plugin.Log.LogDebug($"{DisplayName}: {(outcome == 1 ? "surgery" : outcome == 2 ? "it explodes" : "mixed answers, nothing")}.");
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(StallOutcomeRPC), RpcTarget.All, who, outcome);
            else StallOutcomeRPC(who, outcome);
            if (outcome == 2) StartCoroutine(Remove());
        }

        IEnumerator Remove()
        {
            gone = true;
            yield return new WaitForSeconds(0.3f);
            if (grab) grab.DestroyPhysGrabObject();
        }

        // ------------------------------------------------------------------ everyone

        [PunRPC]
        public void StallTakeRPC(int who, PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            var p = WhoIs(who);
            if (!p) return;
            inside = p;
            Ignore(p, true);
            ShowProgress(0, 0);
            SwingDoor();
            if (p.isLocal)
            {
                if (PhysGrabber.instance && PhysGrabber.instance.grabbed && grab && PhysGrabber.instance.grabbedPhysGrabObject == grab)
                    PhysGrabber.instance.ReleaseObject(grab.photonView ? grab.photonView.ViewID : -1, 0.5f);
                try { SurgeryTerminal.Open(this); }
                catch (System.Exception e)
                {
                    // no terminal: let them straight back out (mixed answers do nothing) rather than trap them inside
                    Plugin.Log.LogError($"{DisplayName}: the terminal couldn't open: {e}");
                    SurgeryTerminal.Close();
                    Answer(true, false, true);
                    return;
                }
                SurgeryTerminal.Sound(m => m.soundWindowPopUp, 0.6f);   // REPO's own menu pop-up
            }
        }

        [PunRPC]
        public void StallOutcomeRPC(int who, int outcome, PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            var p = WhoIs(who);
            if (outcome == 1 && p) Operate(p);
            if (outcome == 2)
            {
                gone = true;
                Explode(transform.TransformPoint(new Vector3(0f, 1.3f, Forward)), 1.6f, Plugin.StallBlastDamage.Value, 80);
            }
            Let(outcome != 2);
        }

        /// <summary>Everyone, for the same player: +1 strength the way REPO's upgrade gives it, one more surgery on the
        /// books, and the patient's own game lowers their max health and tells the others.</summary>
        static void Operate(PlayerAvatar p)
        {
            string id = SemiFunc.PlayerGetSteamID(p);
            if (string.IsNullOrEmpty(id)) return;
            if (PunManager.instance) PunManager.instance.UpgradePlayerGrabStrength(id);
            int cost = Mathf.Max(0, HostSettings.StallHealthCost);
            var d = Dict();
            if (d != null) d[id] = (d.TryGetValue(id, out var n) ? n : 0) + cost;   // max health taken so far, not a count
            var h = p.playerHealth;
            if (!h) return;
            h.maxHealth = Mathf.Max(MinHealth, h.maxHealth - cost);
            if (p.isLocal)
            {
                if (h.health > h.maxHealth) h.health = h.maxHealth;
                if (StatsManager.instance) StatsManager.instance.SetPlayerHealth(id, h.health, false);
                if (SemiFunc.IsMultiplayer() && h.photonView) h.photonView.RPC("UpdateHealthRPC", RpcTarget.Others, h.health, h.maxHealth, true, false);
            }
        }

        void Let(bool stepOut)
        {
            var p = inside;
            inside = null;
            if (monitor) monitor.text = Idle;
            if (stepOut) SwingDoor();
            if (!p) return;
            Ignore(p, false);
            if (p.isLocal)
            {
                SurgeryTerminal.Close();
                if (stepOut && !p.deadSet)
                {
                    Vector3 at = transform.TransformPoint(Outside);
                    var pc = PlayerController.instance;
                    if (pc) { pc.transform.position = at; if (pc.rb) { pc.rb.position = at; pc.rb.linearVelocity = Vector3.zero; } }
                }
            }
        }

        /// <summary>The one inside and the stall pass through each other.</summary>
        void Ignore(PlayerAvatar p, bool on)
        {
            if (mine == null) mine = GetComponentsInChildren<Collider>(true);
            var theirs = new List<Collider>(p.GetComponentsInChildren<Collider>(true));
            if (p.isLocal && PlayerController.instance) theirs.AddRange(PlayerController.instance.GetComponentsInChildren<Collider>(true));
            foreach (var a in mine)
                foreach (var b in theirs)
                    if (a && b) Physics.IgnoreCollision(a, b, on);
        }

        /// <summary>Our own player, inside: kept there, the mouse free for the terminal.</summary>
        void Hold()
        {
            var pc = PlayerController.instance;
            if (!pc) return;
            Vector3 at = transform.TransformPoint(Inside);
            pc.transform.position = at;
            if (pc.rb) { pc.rb.position = at; pc.rb.linearVelocity = Vector3.zero; }
            var me = pc.playerAvatarScript;
            if (me && me.rb) { me.rb.position = at; me.transform.position = at; }
            pc.OverrideSpeed(0f, 0.2f); pc.OverrideDisableTurn(0.2f);
            if (CameraAim.Instance) CameraAim.Instance.OverrideAimStop();
        }

        /// <summary>Everyone: what the monitor inside shows (answers so far, from the one inside).</summary>
        [PunRPC]
        public void StallProgressRPC(int answered, int yes, PhotonMessageInfo info = default)
        {
            if (info.Sender != null && inside && inside.photonView && inside.photonView.Owner != info.Sender) return;
            ShowProgress(answered, yes);
        }

        static Material monitorMat;
        const float ScreenW = 0.26f, ScreenH = 0.18f;

        /// <summary>The monitor's words: flat on its screen, kept inside it (cut off, never spilling out), and drawn
        /// with the ordinary depth-tested text shader, so the stall's walls hide them (the chat's font material doesn't).</summary>
        void SetUpMonitor()
        {
            if (!monitor) return;
            var font = ChatUI.instance && ChatUI.instance.chatText ? ChatUI.instance.chatText.font : null;
            if (!font) font = TMP_Settings.defaultFontAsset;
            if (!monitorMat && font && font.atlasTexture)
            {
                var sh = Shader.Find("TextMeshPro/Distance Field") ?? Shader.Find("TextMeshPro/Mobile/Distance Field");
                if (sh)
                {
                    monitorMat = new Material(font.material ? font.material : new Material(sh)) { shader = sh, name = "Surgery Stall Monitor Text" };
                    monitorMat.SetTexture("_MainTex", font.atlasTexture);
                }
            }
            if (!font || !monitorMat) { monitor.gameObject.SetActive(false); Plugin.Log.LogWarning($"{DisplayName}: no text shader for the monitor; it stays blank."); return; }
            monitor.font = font;
            monitor.fontSharedMaterial = monitorMat;
            var rt = monitor.rectTransform;
            rt.localScale = Vector3.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(ScreenW, ScreenH);
            monitor.enableWordWrapping = true;
            monitor.overflowMode = TextOverflowModes.Truncate;
            monitor.alignment = TextAlignmentOptions.Center;
            monitor.color = new Color(0.4f, 1f, 0.5f);
            monitor.margin = Vector4.zero;
            monitor.enableAutoSizing = true; monitor.fontSizeMin = 0.01f; monitor.fontSizeMax = 0.5f;
            monitor.ForceMeshUpdate();
            // if it still came out bigger than the screen, it's hidden rather than floating over the stall
            var b = monitor.textBounds.size;
            if (b.x > ScreenW * 1.2f || b.y > ScreenH * 1.2f) { monitor.gameObject.SetActive(false); Plugin.Log.LogWarning($"{DisplayName}: monitor text came out {b.x:0.00} x {b.y:0.00} m; hidden."); }
        }

        void ShowProgress(int answered, int yes)
        {
            if (!monitor) return;
            monitor.text = Idle;   // CJ: no guides; it only ever shows the question
        }

        /// <summary>From the terminal: an answer given (for the monitor).</summary>
        internal void Progress(int answered, int yes)
        {
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(StallProgressRPC), RpcTarget.All, answered, yes);
            else ShowProgress(answered, yes);
        }

        /// <summary>From the terminal: the three answers.</summary>
        internal void Answer(bool a, bool b, bool c)
        {
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(StallAnswersRPC), RpcTarget.MasterClient, a, b, c);
            else StallAnswersRPC(a, b, c);
        }

        void OnDestroy()
        {
            if (inside) { Ignore(inside, false); if (inside.isLocal) SurgeryTerminal.Close(); }
        }

        static PlayerAvatar WhoIs(int viewId)
        {
            if (viewId < 0) return null;
            var v = PhotonView.Find(viewId);
            return v ? v.GetComponent<PlayerAvatar>() : null;
        }

        static ParticleScriptExplosion boom;
        /// <summary>A grenade-style explosion (the Rubber Duck's), on this game.</summary>
        static void Explode(Vector3 at, float size, int damage, int enemyDamage)
        {
            if (!boom)
            {
                var duck = Resources.Load<GameObject>("Items/Item Rubber Duck");
                var duckBoom = duck ? duck.GetComponentInChildren<ParticleScriptExplosion>(true) : null;
                if (!duckBoom) return;
                var holder = new GameObject("LimbusCompanyItems Explosions");
                DontDestroyOnLoad(holder);
                boom = holder.AddComponent<ParticleScriptExplosion>();
                foreach (var f in typeof(ParticleScriptExplosion).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                    f.SetValue(boom, f.GetValue(duckBoom));
            }
            boom.Spawn(at, size, damage, enemyDamage, 1.5f);
        }

        // ------------------------------------------------------------------ the surgeries, kept for the run

        internal static Dictionary<string, int> Dict()
        {
            var s = StatsManager.instance;
            if (!s) return null;
            if (!s.dictionaryOfDictionaries.ContainsKey(Surgeries)) s.dictionaryOfDictionaries.Add(Surgeries, new Dictionary<string, int>());
            return s.dictionaryOfDictionaries[Surgeries];
        }

        [HarmonyPatch]
        internal static class Patches
        {
            /// <summary>Our dictionary is among the game's from the start, so saves keep it and the game syncs it.</summary>
            [HarmonyPostfix, HarmonyPatch(typeof(StatsManager), "Start")]
            static void Start() => Dict();

            /// <summary>Max health comes back at each level lowered by the surgeries (never below MinHealth).</summary>
            [HarmonyPostfix, HarmonyPatch(typeof(StatsManager), nameof(StatsManager.GetPlayerMaxHealth))]
            static void MaxHealth(string _steamID, ref int __result)
            {
                var d = Dict();
                if (d == null || _steamID == null || !d.TryGetValue(_steamID, out var n) || n <= 0) return;
                __result = Mathf.Max(MinHealth - 100, __result - n);
            }
        }

        // ------------------------------------------------------------------ placing it

        /// <summary>The stall spawns as REPO's own Tall loot; this is only ModTestKit's test placement.</summary>
        internal static class Placer
        {
            /// <summary>ModTestKit's MISC tab: against the wall the camera faces (as SCPItems' PlaceForTest).</summary>
            internal static string PlaceForTest(PrefabRef prefab, Vector3 half, string label)
            {
                if (prefab == null) return label + " isn't registered";
                if (!SemiFunc.IsMasterClientOrSingleplayer()) return "Only the host can place " + label;
                var me = PlayerAvatar.instance;
                if (!me) return "Join a level first";
                Physics.SyncTransforms();
                var cam = Camera.main ? Camera.main.transform : me.transform;
                int walls = LayerMask.GetMask("Default");
                Vector3 f = cam.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = me.transform.forward; f.Normalize();
                Vector3 origin = me.transform.position + Vector3.up * 0.6f;
                Vector3 at; Quaternion rot;
                if (Physics.Raycast(origin, f, out var hit, 8f, walls, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.3f)
                { Vector3 n = hit.normal; n.y = 0f; n.Normalize(); rot = Quaternion.LookRotation(n); at = hit.point + n * 0.05f; }
                else { rot = Quaternion.LookRotation(-f); at = me.transform.position + f * 1.2f; }
                if (!Physics.Raycast(new Vector3(at.x, me.transform.position.y + 1f, at.z), Vector3.down, out var floor, 3f, walls, QueryTriggerInteraction.Ignore))
                    return "No floor there for " + label;
                REPOLib.Modules.Valuables.SpawnValuable(prefab, floor.point + Vector3.up * 0.03f, rot);
                return $"Placed {label} {Vector3.Distance(floor.point, me.transform.position):0.0} m away";
            }
        }
    }

    /// <summary>
    /// The terminal on the patient's screen: an old green CRT asking "Do you love the city you live in?" three times,
    /// YES and NO to click. Its own overlay canvas and cursor (as RuinaPages' loadout), only in the patient's game.
    /// </summary>
    internal class SurgeryTerminal : MonoBehaviour
    {
        static SurgeryTerminal inst;
        SurgeryStall stall;
        RectTransform canvasRect, cursor, yesRt, noRt;
        Image yesBack, noBack;
        TMP_Text body;
        readonly List<bool> answers = new List<bool>();
        float typedAt, waitUntil;
        bool ticked;

        /// <summary>One of REPO's own menu sounds, quietly, for the one inside.</summary>
        internal static void Sound(System.Func<MenuManager, global::Sound> pick, float volume)
        {
            var m = MenuManager.instance;
            var me = PlayerAvatar.instance;
            if (!m || !me) return;
            try { pick(m)?.Play(me.transform.position, volume); } catch (System.Exception) { }
        }
        int openedFrame;
        const string Question = "DO YOU LOVE THE CITY YOU LIVE IN?";
        static readonly Color Green = new Color(0.35f, 1f, 0.45f), Dim = new Color(0.1f, 0.35f, 0.14f), Screen_ = new Color(0.01f, 0.05f, 0.02f, 0.96f);

        internal static void Open(SurgeryStall s)
        {
            if (!inst) inst = new GameObject("Surgery Terminal").AddComponent<SurgeryTerminal>();
            DontDestroyOnLoad(inst.gameObject);
            inst.Begin(s);
        }

        internal static void Close() { if (inst) Destroy(inst.gameObject); inst = null; }

        TMP_FontAsset Font()
        {
            try { if (ChatUI.instance && ChatUI.instance.chatText && ChatUI.instance.chatText.font) return ChatUI.instance.chatText.font; } catch (System.Exception) { }
            var all = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            return all.Length > 0 ? all[0] : null;
        }

        void Begin(SurgeryStall s)
        {
            stall = s; answers.Clear(); ticked = false; typedAt = Time.time; waitUntil = 0f; openedFrame = Time.frameCount;
            if (canvasRect) return;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 400;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
            canvasRect = GetComponent<RectTransform>();
            var font = Font();

            var shade = Box(transform, "Shade", Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f));
            shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one; shade.offsetMin = shade.offsetMax = Vector2.zero;
            var bezel = Box(transform, "Bezel", Vector2.zero, new Vector2(980f, 600f), new Color(0.16f, 0.15f, 0.13f, 1f));
            var screen = Box(bezel, "Screen", Vector2.zero, new Vector2(920f, 540f), Screen_);
            body = Text(screen, "Body", font, 44f, Green, TextAlignmentOptions.Center, new Vector2(0f, 60f), new Vector2(860f, 240f));
            (yesRt, yesBack) = Button(screen, font, "YES", new Vector2(-170f, -170f));
            (noRt, noBack) = Button(screen, font, "NO", new Vector2(170f, -170f));
            // scanlines
            for (int i = 0; i < 54; i++)
            {
                var l = Box(screen, "Line", new Vector2(0f, -270f + i * 10f + 5f), new Vector2(920f, 2f), new Color(0f, 0f, 0f, 0.22f));
                l.GetComponent<Image>().raycastTarget = false;
            }
            cursor = Box(transform, "Cursor", Vector2.zero, new Vector2(14f, 22f), Green);
            cursor.pivot = new Vector2(0f, 1f);
        }

        (RectTransform, Image) Button(Transform parent, TMP_FontAsset font, string label, Vector2 at)
        {
            var rt = Box(parent, label, at, new Vector2(240f, 80f), Dim);
            var inner = Box(rt, "Inner", Vector2.zero, new Vector2(232f, 72f), Screen_);
            var t = Text(rt, "Label", font, 40f, Green, TextAlignmentOptions.Center, Vector2.zero, new Vector2(240f, 80f));
            t.text = label;
            return (rt, inner.GetComponent<Image>());
        }

        static RectTransform Box(Transform parent, string name, Vector2 at, Vector2 size, Color c)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)g.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = at; rt.sizeDelta = size;
            g.GetComponent<Image>().color = c;
            return rt;
        }

        static TMP_Text Text(Transform parent, string name, TMP_FontAsset font, float size, Color c, TextAlignmentOptions align, Vector2 at, Vector2 box)
        {
            var g = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)g.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = at; rt.sizeDelta = box;
            var t = g.AddComponent<TextMeshProUGUI>();
            if (font) t.font = font;
            t.fontSize = size; t.color = c; t.alignment = align; t.raycastTarget = false;
            return t;
        }

        static bool Under(RectTransform rt, Vector3 mouse) => rt && RectTransformUtility.RectangleContainsScreenPoint(rt, mouse, null);

        void Update()
        {
            if (!stall || !PlayerAvatar.instance || PlayerAvatar.instance.deadSet) { Close(); return; }
            try { SemiFunc.CursorUnlock(0.1f); } catch (System.Exception) { }
            if (MenuCursor.instance) MenuCursor.instance.OverrideHide(0.1f);
            var mouse = Input.mousePosition;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, mouse, null, out var local)) cursor.anchoredPosition = local;
            cursor.SetAsLastSibling();

            // the question types itself out, again each round (CJ: no counters or guides)
            bool done = answers.Count >= 3;

            string q = done ? "" : Question;
            int shown = Mathf.Clamp(Mathf.FloorToInt((Time.time - typedAt) * 30f), 0, q.Length);
            bool blink = Mathf.Repeat(Time.time, 1f) < 0.5f;
            body.text = q.Substring(0, shown) + (blink ? "_" : " ");
            if (!done && shown >= q.Length && !ticked) { ticked = true; Sound(m => m.soundTick, 0.5f); }   // the question's up
            bool ready = !done && shown >= q.Length && Time.time >= waitUntil && Time.frameCount > openedFrame + 1;
            yesRt.gameObject.SetActive(!done); noRt.gameObject.SetActive(!done);
            bool overYes = ready && Under(yesRt, mouse), overNo = ready && Under(noRt, mouse);
            yesBack.color = overYes ? Dim : Screen_; noBack.color = overNo ? Dim : Screen_;
            if (!ready || !Input.GetMouseButtonDown(0) || !(overYes || overNo)) return;

            answers.Add(overYes);
            int yes = 0; foreach (var a in answers) if (a) yes++;
            stall.Progress(answers.Count, yes);
            Sound(m => overYes ? m.soundConfirm : m.soundDeny, 0.6f);   // REPO's own menu confirm / deny
            ticked = false;
            typedAt = Time.time; waitUntil = Time.time + 0.4f;
            if (answers.Count == 3) stall.Answer(answers[0], answers[1], answers[2]);
        }
    }
}
