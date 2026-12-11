using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace LimbusCompanyItems
{
    /// <summary>
    /// Great Magicked Beeper (Limbus Company's "Someone's Device" E.G.O gift, the Index's pager): a small level valuable.
    /// Every so often it beeps (the Index pager sound) and gives out a prescript in chat. Do it near the beeper
    /// (within Near metres) before the time runs out and it says SUCCESS and is worth 40% more; miss it and it says
    /// FAILED in red and is worth 5% less. Stacks with no cap. One prescript at a time; the next comes
    /// 30-60 s after the last one ends.
    ///
    /// The host picks prescripts and judges everything it can see (deaths, monsters, valuables, chat, carts, drones,
    /// mines, grenades, jumps). What only a player's own game knows (stamina, crouch timing, turning around, being
    /// grabbed) that player's game checks for itself and tells the host.
    /// REPO doesn't track who kills whom, so a "kill" prescript is met by the death happening near the beeper.
    /// </summary>
    internal class Prescript : MonoBehaviour
    {
        internal const string LootName = "Valuable Great Magicked Beeper";
        internal const string DisplayName = "Great Magicked Beeper";
        const string Mesh = "prescriptbeeper";
        const float Near = 10f, Limit = 300f, Win = 1.4f, Lose = 0.95f, ModelScale = 2.08f;   // 1.6 + 30% (CJ)

        enum K
        {
            // easy
            Jump, CrouchStill, Crawl, OutOfStamina, StandStill, SayFaithful, Tumble, OverHead, DropAll, TurnAround,
            // medium
            PickUpRich, DamageValuable, IntoTruck, Extract, GrabPlayer, MeleeMonster, ThrowFar, HealthPack, FallDamage, SayMonsterName,
            // hard
            BreakValuable, DuckAt, MineStand, PanHit, TranqBat, StunGrenadeAt, FeatherDroneOn, RideCart, FillCart, ZeroGMonster,
            // consequential
            KillX, XDies, KillMonster, GrenadeKill, LoseHalf, ReviveX, MonsterGrab, BreakRich, KillXHeldY, AllButX,
        }

        static string Text(K k, string x, string y)
        {
            switch (k)
            {
                case K.Jump: return "Jump once.";
                case K.CrouchStill: return "Crouch for 10 seconds without moving.";
                case K.Crawl: return "Crawl for 5 seconds.";
                case K.OutOfStamina: return "Sprint until you are out of stamina.";
                case K.StandStill: return "Stand still for 30 seconds.";
                case K.SayFaithful: return $"{x} must say \"I am faithful\" in chat.";
                case K.Tumble: return "Tumble once.";
                case K.OverHead: return "Hold the beeper above your head for 5 seconds.";
                case K.DropAll: return "Drop everything you are holding.";
                case K.TurnAround: return "Turn around three times.";
                case K.PickUpRich: return "Pick up a valuable worth more than $5,000.";
                case K.DamageValuable: return "Damage a valuable, but do not break it.";
                case K.IntoTruck: return "Carry the beeper into the truck.";
                case K.Extract: return "Extract one valuable.";
                case K.GrabPlayer: return $"{x} must grab {y} for 5 seconds.";
                case K.MeleeMonster: return "Hit a monster with a melee weapon.";
                case K.ThrowFar: return "Throw a valuable 10 metres or more.";
                case K.HealthPack: return "Heal with a health pack.";
                case K.FallDamage: return "Take fall damage.";
                case K.SayMonsterName: return "Say a nearby monster's name in chat.";
                case K.BreakValuable: return "Break a valuable all the way.";
                case K.DuckAt: return $"Throw a Rubber Duck at {x}.";
                case K.MineStand: return "Detonate a mine while standing on it.";
                case K.PanHit: return $"Hit {x} with a Frying Pan.";
                case K.TranqBat: return "Tranq a monster, then hit it with a Baseball Bat.";
                case K.StunGrenadeAt: return $"Throw a Stun Grenade at {x}.";
                case K.FeatherDroneOn: return $"Use a Feather Drone on {x}.";
                case K.RideCart: return "Ride the cart while another player pushes it.";
                case K.FillCart: return "Fill the cart with 3 or more valuables.";
                case K.ZeroGMonster: return "Use a Zero Gravity Drone on a monster.";
                case K.KillX: return $"Kill {x}.";
                case K.XDies: return $"{x} must die.";
                case K.KillMonster: return "Kill a monster.";
                case K.GrenadeKill: return "Kill a monster with a grenade.";
                case K.LoseHalf: return "Lose half your health.";
                case K.ReviveX: return $"Revive {x}.";
                case K.MonsterGrab: return "Let a monster grab you.";
                case K.BreakRich: return "Break a valuable worth more than $10,000.";
                case K.KillXHeldY: return $"Kill {x} while holding an item {y} last held.";
                case K.AllButX: return $"Everyone except {x} must die.";
            }
            return "...";
        }

        // ---- build ---------------------------------------------------------------------------------------------

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(new[] { Loot.SolidSmall, Loot.Small[0] }, LootName, out var baseMat, out var box);
            var model = new GameObject("Beeper Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.transform.localScale = Vector3.one * ModelScale;
            var mesh = Assets.LoadMesh(Mesh);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var m = Assets.MakeMaterial(baseMat, DisplayName, Assets.LoadTexture(Mesh + "_albedo"), 0.45f);
            if (m.HasProperty("_FresnelAmount")) m.SetFloat("_FresnelAmount", 0f);
            model.AddComponent<MeshRenderer>().sharedMaterial = m;
            // the LCD and its asterisks glow
            var screen = new GameObject("Beeper Screen") { layer = go.layer };
            screen.transform.SetParent(model.transform, false);
            screen.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Mesh + "_screen");
            var sTex = Assets.LoadTexture(Mesh + "_screen_albedo");
            var sm = Assets.MakeMaterial(baseMat, DisplayName + " screen", sTex, 0.6f);
            if (sm.HasProperty("_FresnelAmount")) sm.SetFloat("_FresnelAmount", 0f);
            foreach (var t in new[] { "_EmissionTexture", "_EmissionMap" }) if (sm.HasProperty(t)) sm.SetTexture(t, sTex);
            if (sm.HasProperty("_EmissionColor")) sm.SetColor("_EmissionColor", Color.white * 1.4f);
            sm.EnableKeyword("_EMISSION");
            screen.AddComponent<MeshRenderer>().sharedMaterial = sm;
            // the beige clip plate is metal (the sprite's dark streaks are its sheen)
            var clip = new GameObject("Beeper Clip") { layer = go.layer };
            clip.transform.SetParent(model.transform, false);
            var clipMesh = Assets.LoadMesh(Mesh + "_clip");
            clip.AddComponent<MeshFilter>().sharedMesh = clipMesh;
            var cm = Assets.MakeMaterial(baseMat, DisplayName + " clip", Assets.LoadTexture(Mesh + "_clip_albedo"), 0.75f);
            if (cm.HasProperty("_Metallic")) cm.SetFloat("_Metallic", 0.5f);
            clip.AddComponent<MeshRenderer>().sharedMaterial = cm;
            // REPO's world text (the chat-bubble look), shown above the pager
            go.AddComponent<SemiWorldText>().widthMultiplier = 2.5f;
            var b = mesh.bounds; b.Encapsulate(clipMesh.bounds); b = new Bounds(b.center * ModelScale, b.size * ModelScale);
            Loot.FitBox(box, b);
            Loot.SetValue(go, ValuableVolume.Type.Small, Plugin.PrescriptValueMin.Value, Plugin.PrescriptValueMax.Value, DisplayName);
            go.AddComponent<Prescript>();
            Loot.Feel(go, null, "Default", null);
            Loot.Register(go, Plugin.PrescriptSpawns.Value);
        }

        // ---- state ---------------------------------------------------------------------------------------------

        static readonly List<Prescript> all = new List<Prescript>();

        // what's in the level, looked up at most twice a second (the checks run every frame while a prescript is up)
        static readonly Dictionary<System.Type, (float at, Object[] found)> scans = new Dictionary<System.Type, (float, Object[])>();
        static T[] Scan<T>() where T : Object
        {
            if (!scans.TryGetValue(typeof(T), out var s) || Time.time > s.at + 0.5f || Time.time < s.at)
                scans[typeof(T)] = s = (Time.time, Object.FindObjectsByType<T>(FindObjectsSortMode.None));
            return System.Array.FindAll((T[])s.found, o => o);   // without any destroyed since
        }
        PhysGrabObject grab;
        ValuableObject vo;
        PhotonView view;
        RoomVolumeCheck rooms;

        // everyone: the prescript now
        int serial;            // which prescript this is (0: none)
        K kind;
        PlayerAvatar px, py;
        string text;
        float endsAt;          // local clock

        // host
        float nextAt = -1f;
        float startedAt;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            vo = GetComponent<ValuableObject>();
            view = GetComponent<PhotonView>();
            rooms = GetComponent<RoomVolumeCheck>();
            all.Add(this);
        }

        void OnDestroy() => all.Remove(this);

        bool Active => serial != 0;
        Vector3 Pos => grab ? grab.centerPoint : transform.position;
        bool NearMe(Vector3 p) => Vector3.Distance(p, Pos) <= Near;
        bool NearMe(PlayerAvatar p) => p && !p.isDisabled && NearMe(AvatarPos(p));

        static Vector3 AvatarPos(PlayerAvatar p)
        {
            if (!p) return Vector3.positiveInfinity;
            if (p.isLocal && PlayerController.instance) return PlayerController.instance.transform.position;
            return p.transform.position;
        }

        static bool Dead(PlayerAvatar p) => p && (p.deadSet || p.isDisabled);
        static List<PlayerAvatar> Players => SemiFunc.PlayerGetList();
        static string Name(PlayerAvatar p) => p ? SemiFunc.PlayerGetName(p) : "someone";

        static bool InLevel => SemiFunc.RunIsLevel() && GameDirector.instance && GameDirector.instance.currentState == GameDirector.gameState.Main;

        void Update()
        {
            Bubble();
            if (Active) LocalCheck();
            if (!SemiFunc.IsMasterClientOrSingleplayer()) return;
            if (!InLevel || !vo) return;
            if (!Active)
            {
                // it wakes up the first time someone takes hold of it, then keeps going on its own
                if (nextAt < 0f) { if (grab && grab.grabbed) nextAt = Time.time + 1.5f; else return; }
                if (Time.time >= nextAt) Pick();
                return;
            }
            HostCheck();
            if (Active && Time.time - startedAt > Limit) Resolve(false);
        }

        // ---- host: picking and judging -------------------------------------------------------------------------

        void Pick()
        {
            var players = Players.FindAll(p => p && !p.isDisabled);
            for (int tries = 0; tries < 40; tries++)
            {
                var k = (K)Random.Range(0, (int)K.AllButX + 1);
                PlayerAvatar x = null, y = null;
                if (!Possible(k, players, ref x, ref y)) continue;
                serialHost++;
                Send(serialHost, k, x, y);
                return;
            }
            nextAt = Time.time + 10f;
        }

        static int serialHost;

        /// <summary>Can this prescript be done right now (the players or monsters it names exist)? Picks {X} and {Y}.
        /// A prescript that needs an item nobody owns is still given out: that's on purpose.</summary>
        bool Possible(K k, List<PlayerAvatar> players, ref PlayerAvatar x, ref PlayerAvatar y)
        {
            var alive = players.FindAll(p => !p.deadSet);
            var dead = Players.FindAll(p => p && p.deadSet);
            PlayerAvatar Any(List<PlayerAvatar> l) => l.Count > 0 ? l[Random.Range(0, l.Count)] : null;
            switch (k)
            {
                case K.SayFaithful: case K.DuckAt: case K.PanHit: case K.StunGrenadeAt: case K.FeatherDroneOn: case K.KillX: case K.XDies:
                    x = Any(alive); return x;
                case K.GrabPlayer:
                    if (alive.Count < 2) return false;
                    { var a = Any(alive); x = a; y = Any(alive.FindAll(p => p != a)); return x && y; }
                case K.KillXHeldY:
                    if (alive.Count < 3) return false;
                    { var a = Any(alive); x = a; y = Any(alive.FindAll(p => p != a)); return x && y; }
                case K.AllButX:
                    if (alive.Count < 2) return false;
                    x = Any(alive); return x;
                case K.ReviveX:
                    x = Any(dead); return x;
                case K.RideCart:
                    return alive.Count >= 2 && Object.FindObjectsOfType<PhysGrabCart>().Length > 0;
                case K.FillCart:
                    return Object.FindObjectsOfType<PhysGrabCart>().Length > 0;
                case K.SayMonsterName: case K.MeleeMonster: case K.KillMonster: case K.GrenadeKill: case K.TranqBat:
                case K.ZeroGMonster: case K.MonsterGrab:
                    return EnemyDirector.instance && EnemyDirector.instance.enemiesSpawned.Count > 0;
                case K.PickUpRich:
                    return System.Array.Exists(Object.FindObjectsOfType<ValuableObject>(), v => v != vo && v.dollarValueCurrent > 5000f);
                case K.BreakRich:
                    return System.Array.Exists(Object.FindObjectsOfType<ValuableObject>(), v => v != vo && v.dollarValueCurrent > 10000f);
            }
            return true;
        }

        void Send(int s, K k, PlayerAvatar x, PlayerAvatar y)
        {
            int xv = x && x.photonView ? x.photonView.ViewID : 0, yv = y && y.photonView ? y.photonView.ViewID : 0;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(PrescriptGiveRPC), RpcTarget.All, s, (int)k, xv, yv);
            else PrescriptGiveRPC(s, (int)k, xv, yv);
        }

        static PlayerAvatar ByView(int id)
        {
            if (id == 0) return null;
            if (!SemiFunc.IsMultiplayer()) return PlayerAvatar.instance;
            var v = PhotonView.Find(id);
            return v ? v.GetComponent<PlayerAvatar>() : null;
        }

        /// <summary>Everyone: a new prescript.</summary>
        [PunRPC]
        void PrescriptGiveRPC(int s, int k, int xView, int yView, PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            serial = s; kind = (K)k; px = ByView(xView); py = ByView(yView);
            text = Text(kind, Name(px), Name(py));
            endsAt = Time.time + Limit;
            startedAt = Time.time;
            ResetLocal();
            ResetHost();
            Assets.Play(Assets.LoadSound("prescript_beep"), transform, 1f, 30f);
            Say("PRESCRIPT: " + text, 9f, false);
            if (SemiFunc.IsMasterClientOrSingleplayer()) Plugin.Log.LogDebug($"{DisplayName}: prescript \"{text}\"");
        }

        /// <summary>A player's own game: their part of this prescript is done.</summary>
        [PunRPC]
        void PrescriptMetRPC(int s)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || s != serial || !Active) return;
            Resolve(true);
        }

        void Met()
        {
            if (!Active) return;
            if (SemiFunc.IsMasterClientOrSingleplayer()) { Resolve(true); return; }
            if (localSent) return;
            localSent = true;
            if (view) view.RPC(nameof(PrescriptMetRPC), RpcTarget.MasterClient, serial);
        }

        void Resolve(bool met)
        {
            if (!Active || !vo) return;
            float k = met ? Win : Lose;
            float current = Mathf.Round(vo.dollarValueCurrent * k), original = Mathf.Round(vo.dollarValueOriginal * k);
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(PrescriptEndRPC), RpcTarget.All, serial, met, current, original);
            else PrescriptEndRPC(serial, met, current, original);
            nextAt = Time.time + Random.Range(30f, 60f);
            Plugin.Log.LogDebug($"{DisplayName}: {(met ? "fulfilled" : "not fulfilled")}, now worth ${current:0}.");
        }

        /// <summary>Everyone: the prescript is over, met or not.</summary>
        [PunRPC]
        void PrescriptEndRPC(int s, bool met, float current, float original, PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            if (s != serial) return;
            serial = 0;
            if (vo) { vo.dollarValueOriginal = original; vo.dollarValueCurrent = current; }
            Assets.Play(Assets.LoadSound("prescript_beep"), transform, 1f, 30f);
            if (met) Say("SUCCESS", 5f, false);
            else Say("FAILED", 6f, true);
        }

        // ---- the bubble: REPO's chat-text look, above the pager, typing itself out ----

        WorldSpaceUITTS bubble;
        string bubbleText;
        float bubbleStart, bubbleUntil;
        bool bubbleRed;
        const float TypeSpeed = 28f;     // letters a second

        void Say(string line, float seconds, bool red)
        {
            if (bubble) Destroy(bubble.gameObject);
            bubble = null;
            bubbleText = line; bubbleRed = red; bubbleStart = Time.time; bubbleUntil = Time.time + seconds;
            var src = GetComponent<SemiWorldText>();
            if (!src || !WorldSpaceUIParent.instance) return;
            try
            {
                bubble = WorldSpaceUIParent.instance.WorldText(src, line, seconds);
                if (!bubble) return;
                bubble.offsetPosition = Vector3.up * 0.22f;
                bubble.worldPosition = bubble.followPosition = src.transform.position + bubble.offsetPosition;
                bubble.text.maxVisibleCharacters = 0;
            }
            catch (System.Exception e) { Plugin.Log.LogDebug($"{DisplayName}: no text bubble ({e.Message})"); bubble = null; }
        }

        void Bubble()
        {
            if (!bubble || bubbleText == null) return;
            int shown = Mathf.Min(bubbleText.Length, Mathf.FloorToInt((Time.time - bubbleStart) * TypeSpeed));
            bubble.text.maxVisibleCharacters = shown;
            bubble.displayTimer = Mathf.Max(0f, bubbleUntil - Time.time);
            if (bubbleRed)      // the words go red once they've been written out
            {
                float k = Mathf.Clamp01((Time.time - bubbleStart - bubbleText.Length / TypeSpeed) / 0.4f);
                var c = Color.Lerp(Color.white, new Color(1f, 0.12f, 0.12f), k);
                bubble.text.text = $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{bubbleText}</color>";
            }
            if (Time.time > bubbleUntil) bubbleText = null;
        }

        // ---- host judging --------------------------------------------------------------------------------------

        // what the patches saw this frame or recently (host)
        readonly Dictionary<PlayerAvatar, bool> wasDead = new Dictionary<PlayerAvatar, bool>();
        readonly Dictionary<PlayerAvatar, Vector3> lastAlivePos = new Dictionary<PlayerAvatar, Vector3>();
        readonly Dictionary<PhysGrabObject, PlayerAvatar> holder = new Dictionary<PhysGrabObject, PlayerAvatar>();
        readonly Dictionary<PhysGrabObject, PlayerAvatar> prevHolder = new Dictionary<PhysGrabObject, PlayerAvatar>();
        readonly Dictionary<PhysGrabObject, float> releasedAt = new Dictionary<PhysGrabObject, float>();
        readonly Dictionary<PhysGrabObject, Vector3> releasedFrom = new Dictionary<PhysGrabObject, Vector3>();
        readonly Dictionary<ItemMine, bool> mineWas = new Dictionary<ItemMine, bool>();
        PhysGrabObject damaged; float damagedAt;
        float scanAt;
        PhysGrabObject[] tracked = new PhysGrabObject[0];

        void ResetHost()
        {
            wasDead.Clear(); lastAlivePos.Clear(); holder.Clear(); prevHolder.Clear(); releasedAt.Clear(); releasedFrom.Clear();
            mineWas.Clear(); damaged = null; scanAt = 0f;
            foreach (var p in Players) if (p) { wasDead[p] = p.deadSet; lastAlivePos[p] = AvatarPos(p); }
        }

        void HostCheck()
        {
            var players = Players;
            // deaths and revivals
            foreach (var p in players)
            {
                if (!p) continue;
                bool d = p.deadSet;
                wasDead.TryGetValue(p, out bool was);
                if (!d) lastAlivePos[p] = AvatarPos(p);
                if (d && !was) OnDeath(p);
                if (!d && was && kind == K.ReviveX && p == px && NearMe(p)) { Resolve(true); return; }
                wasDead[p] = d;
            }
            if (!Active) return;
            switch (kind)
            {
                case K.AllButX:
                    if (px && !px.deadSet && NearMe(px) && players.TrueForAll(p => !p || p == px || p.deadSet)) Resolve(true);
                    return;
                case K.IntoTruck:
                    if (rooms && rooms.inTruck) Resolve(true);
                    return;
                case K.PickUpRich:
                    foreach (var v in Scan<ValuableObject>())
                    {
                        if (v == vo || v.dollarValueCurrent <= 5000f) continue;
                        var g = v.GetComponent<PhysGrabObject>();
                        if (g && g.playerGrabbing.Count > 0 && NearMe(g.centerPoint)) { Resolve(true); return; }
                    }
                    return;
                case K.DamageValuable:
                    if (damaged && Time.time > damagedAt + 1f) { if (!damaged.dead) Resolve(true); damaged = null; }
                    return;
                case K.FillCart:
                    foreach (var c in Scan<PhysGrabCart>())
                    {
                        if (!NearMe(c.transform.position)) continue;
                        int n = 0;
                        foreach (var o in c.itemsInCart) if (o && o.GetComponent<ValuableObject>()) n++;
                        if (n >= 3) { Resolve(true); return; }
                    }
                    return;
                case K.RideCart:
                    foreach (var p in players)
                    {
                        if (!p || p.deadSet || !NearMe(p)) continue;
                        var cart = Riding(p);
                        if (!cart) continue;
                        var cg = cart.GetComponent<PhysGrabObject>();
                        if (cg && cg.rb && cg.rb.velocity.magnitude > 0.5f && cg.playerGrabbing.Exists(g => g && g.playerAvatar && g.playerAvatar != p)) { Resolve(true); return; }
                    }
                    return;
                case K.FeatherDroneOn:
                case K.ZeroGMonster:
                    foreach (var d in Scan<ItemDrone>())
                    {
                        if (!d.magnetActive) continue;
                        if (kind == K.FeatherDroneOn && d.GetComponent<ItemDroneFeather>() && px && NearMe(px)
                            && (d.playerAvatarTarget == px || (d.magnetTargetPhysGrabObject && d.magnetTargetPhysGrabObject.GetComponent<PlayerTumble>()?.playerAvatar == px))) { Resolve(true); return; }
                        if (kind == K.ZeroGMonster && d.GetComponent<ItemDroneZeroGravity>() && d.magnetTargetPhysGrabObject && d.magnetTargetPhysGrabObject.isEnemy
                            && NearMe(d.magnetTargetPhysGrabObject.centerPoint)) { Resolve(true); return; }
                    }
                    return;
                case K.MineStand:
                    foreach (var mine in Scan<ItemMine>())
                    {
                        bool on = mine.state == ItemMine.States.Triggering || mine.state == ItemMine.States.Triggered;
                        mineWas.TryGetValue(mine, out bool before);
                        mineWas[mine] = on;
                        if (on && !before && mine.triggeredPlayerAvatar && NearMe(mine.triggeredPlayerAvatar)) { Resolve(true); return; }
                    }
                    return;
                case K.ThrowFar: case K.DuckAt: case K.KillXHeldY:
                    Track();
                    if (kind == K.ThrowFar)
                        foreach (var kv in releasedAt)
                        {
                            var g = kv.Key;
                            if (!g || Time.time - kv.Value > 5f || !g.GetComponent<ValuableObject>() || g.playerGrabbing.Count > 0) continue;
                            if (NearMe(releasedFrom[g]) && Flat(g.centerPoint - releasedFrom[g]) >= 10f) { Resolve(true); return; }
                        }
                    if (kind == K.DuckAt && px && NearMe(px))
                        foreach (var kv in releasedAt)
                        {
                            var g = kv.Key;
                            if (!g || Time.time - kv.Value > 3f || !g.GetComponent<ItemRubberDuck>()) continue;
                            if (holder.TryGetValue(g, out var by) && by == px) continue;
                            if (Vector3.Distance(g.centerPoint, AvatarPos(px) + Vector3.up * 0.9f) < 1.3f) { Resolve(true); return; }
                        }
                    return;
            }
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        static PhysGrabCart Riding(PlayerAvatar p)
        {
            if (p.isLocal && PlayerController.instance)
            {
                var cg = PlayerController.instance.CollisionGrounded;
                if (!cg || !cg.physRiding) return null;
                var v = SemiFunc.IsMultiplayer() ? PhotonView.Find(cg.physRidingID) : null;
                if (v) return v.GetComponent<PhysGrabCart>();
                // single player: whatever's under them
                foreach (var c in Scan<PhysGrabCart>())
                    if (Vector3.Distance(c.transform.position, AvatarPos(p)) < 1.5f) return c;
                return null;
            }
            return p.clientPhysRiding && p.clientPhysRidingObject ? p.clientPhysRidingObject.GetComponent<PhysGrabCart>() : null;
        }

        /// <summary>Host: who holds what (for throws and for "an item Y last held").</summary>
        void Track()
        {
            if (Time.time > scanAt) { scanAt = Time.time + 0.5f; tracked = Object.FindObjectsOfType<PhysGrabObject>(); }
            foreach (var g in tracked)
            {
                if (!g || g.isPlayer || g.isEnemy) continue;
                PlayerAvatar now = g.playerGrabbing.Count > 0 && g.playerGrabbing[g.playerGrabbing.Count - 1] ? g.playerGrabbing[g.playerGrabbing.Count - 1].playerAvatar : null;
                holder.TryGetValue(g, out var had);
                if (now && now != had)
                {
                    if (had) prevHolder[g] = had;
                    holder[g] = now;
                    releasedAt.Remove(g);
                }
                if (!now && had && !releasedAt.ContainsKey(g))
                {
                    releasedAt[g] = Time.time; releasedFrom[g] = g.centerPoint;
                }
                if (now) { releasedAt.Remove(g); }
            }
        }

        void OnDeath(PlayerAvatar p)
        {
            if (!Active) return;
            lastAlivePos.TryGetValue(p, out var where);
            bool near = NearMe(where);
            if ((kind == K.KillX || kind == K.XDies) && p == px && near) Resolve(true);
            else if (kind == K.KillXHeldY && p == px && near)
            {
                foreach (var kv in holder)
                {
                    var g = kv.Key; var by = kv.Value;
                    if (!g || !by || by == px || by == py || g.playerGrabbing.Count == 0) continue;
                    if (prevHolder.TryGetValue(g, out var before) && before == py && Vector3.Distance(AvatarPos(by), where) < 6f) { Resolve(true); return; }
                }
            }
        }

        // ---- host: events from the game (patches) --------------------------------------------------------------

        static IEnumerable<Prescript> HostActive()
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer()) yield break;
            foreach (var p in all.ToArray()) if (p && p.Active) yield return p;
        }

        static float lastGrenadeAt = -9f; static Vector3 lastGrenadePos;

        internal static void Jumped(PlayerAvatar p)
        {
            foreach (var b in HostActive()) if (b.kind == K.Jump && b.NearMe(p)) b.Resolve(true);
        }

        internal static void Said(PlayerAvatar p, string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            string m = message.ToLowerInvariant();
            foreach (var b in HostActive())
            {
                if (b.kind == K.SayFaithful && p == b.px && b.NearMe(p) && m.Contains("i am faithful")) b.Resolve(true);
                else if (b.kind == K.SayMonsterName && b.NearMe(p) && EnemyDirector.instance)
                    foreach (var e in EnemyDirector.instance.enemiesSpawned)
                    {
                        if (!e || !e.Spawned || !e.Enemy || string.IsNullOrEmpty(e.enemyName)) continue;
                        var at = e.Enemy.CenterTransform ? e.Enemy.CenterTransform.position : e.Enemy.transform.position;
                        if (b.NearMe(at) && m.Contains(e.enemyName.ToLowerInvariant())) { b.Resolve(true); break; }
                    }
            }
        }

        internal static void Broke(PhysGrabObjectImpactDetector d, float valueLost)
        {
            if (valueLost <= 0f || !d || !d.isValuable) return;
            var g = d.GetComponent<PhysGrabObject>();
            foreach (var b in HostActive())
                if (b.kind == K.DamageValuable && g && g != b.grab && b.NearMe(g.centerPoint)) { b.damaged = g; b.damagedAt = Time.time; }
        }

        internal static void Destroyed(PhysGrabObjectImpactDetector d, float valueBefore)
        {
            if (!d || !d.isValuable) return;
            var g = d.GetComponent<PhysGrabObject>();
            if (!g) return;
            foreach (var b in HostActive())
            {
                if (g == b.grab || !b.NearMe(g.centerPoint)) continue;
                if (b.kind == K.BreakValuable || (b.kind == K.BreakRich && valueBefore > 10000f)) b.Resolve(true);
            }
        }

        internal static void Extracting(ExtractionPoint e)
        {
            if (!e || !RoundDirector.instance) return;
            foreach (var b in HostActive())
            {
                if (b.kind != K.Extract || !b.NearMe(e.transform.position)) continue;
                foreach (var o in RoundDirector.instance.dollarHaulList)
                    if (o && o != b.gameObject) { b.Resolve(true); break; }
            }
        }

        internal static void EnemyHurt(EnemyHealth h)
        {
            var e = h ? h.GetComponent<Enemy>() : null;
            if (!e) return;
            var at = e.CenterTransform ? e.CenterTransform.position : e.transform.position;
            foreach (var b in HostActive())
            {
                if (!b.NearMe(at)) continue;
                if (b.kind == K.MeleeMonster && MeleeNear(at, null)) b.Resolve(true);
                else if (b.kind == K.TranqBat && e.IsStunned() && MeleeNear(at, "Baseball")) b.Resolve(true);
            }
        }

        static bool MeleeNear(Vector3 at, string named)
        {
            foreach (var m in Scan<ItemMelee>())
            {
                if (named != null && !m.name.Contains(named)) continue;
                var g = m.GetComponent<PhysGrabObject>();
                if (g && g.playerGrabbing.Count > 0 && Vector3.Distance(g.centerPoint, at) < 4f) return true;
            }
            return false;
        }

        internal static void EnemyDied(EnemyHealth h)
        {
            var e = h ? h.GetComponent<Enemy>() : null;
            if (!e) return;
            var at = e.CenterTransform ? e.CenterTransform.position : e.transform.position;
            foreach (var b in HostActive())
            {
                if (!b.NearMe(at)) continue;
                if (b.kind == K.KillMonster) b.Resolve(true);
                else if (b.kind == K.GrenadeKill && Time.time - lastGrenadeAt < 2f && Vector3.Distance(lastGrenadePos, at) < 8f) b.Resolve(true);
            }
        }

        internal static void GrenadeWentOff(ItemGrenade gr)
        {
            if (!gr) return;
            lastGrenadeAt = Time.time; lastGrenadePos = gr.transform.position;
            if (!gr.name.Contains("Stun")) return;
            var g = gr.GetComponent<PhysGrabObject>();
            foreach (var b in HostActive())
            {
                if (b.kind != K.StunGrenadeAt || !b.px || !b.NearMe(b.px)) continue;
                var by = g ? g.lastPlayerGrabbing : null;
                if (by == b.px) continue;
                if (Vector3.Distance(gr.transform.position, AvatarPos(b.px)) < 4f) b.Resolve(true);
            }
        }

        internal static void HealthPackUsed(ItemHealthPack pack)
        {
            if (!pack) return;
            foreach (var b in HostActive()) if (b.kind == K.HealthPack && b.NearMe(pack.transform.position)) b.Resolve(true);
        }

        // ---- each player's own game: what only it knows ---------------------------------------------------------

        bool localSent;
        float since;           // how long the current pose has been held
        bool hadSomething;
        float turned, lastYaw;
        int startHealth;
        bool fellHurt, panHit;

        void ResetLocal()
        {
            localSent = false; since = 0f; hadSomething = false; turned = 0f; fellHurt = false; panHit = false;
            lastYaw = PlayerController.instance ? PlayerController.instance.transform.eulerAngles.y : 0f;
            var me = PlayerAvatar.instance;
            startHealth = me && me.playerHealth ? me.playerHealth.health : 100;
        }

        internal static void LocalFell()
        {
            foreach (var b in all) if (b && b.Active && b.kind == K.FallDamage) b.fellHurt = true;
        }

        internal static void LocalHitByPan()
        {
            foreach (var b in all) if (b && b.Active && b.kind == K.PanHit && b.px == PlayerAvatar.instance) b.panHit = true;
        }

        void LocalCheck()
        {
            var me = PlayerAvatar.instance;
            var pc = PlayerController.instance;
            if (!me || !pc || me.deadSet || localSent) return;
            bool near = NearMe(pc.transform.position);
            float dt = Time.deltaTime;
            switch (kind)
            {
                case K.CrouchStill:
                    since = near && (me.isCrouching || me.isCrawling) && !me.isMoving ? since + dt : 0f;
                    if (since >= 10f) Met();
                    break;
                case K.Crawl:
                    since = near && me.isCrawling ? since + dt : 0f;
                    if (since >= 5f) Met();
                    break;
                case K.StandStill:
                    since = near && !me.isMoving ? since + dt : 0f;
                    if (since >= 30f) Met();
                    break;
                case K.OutOfStamina:
                    if (near && pc.EnergyCurrent <= 1f && (me.isSprinting || pc.sprinting)) Met();
                    break;
                case K.Tumble:
                    if (near && me.isTumbling) Met();
                    break;
                case K.OverHead:
                {
                    var pg = PhysGrabber.instance;
                    var cam = Camera.main;
                    bool up = pg && pg.grabbed && pg.grabbedPhysGrabObject == grab && cam && Pos.y > cam.transform.position.y + 0.15f;
                    since = up ? since + dt : 0f;
                    if (since >= 5f) Met();
                    break;
                }
                case K.DropAll:
                {
                    bool holding = (PhysGrabber.instance && PhysGrabber.instance.grabbed) || HasInventory();
                    if (holding) hadSomething = true;
                    else if (hadSomething && near) Met();
                    break;
                }
                case K.TurnAround:
                {
                    float yaw = pc.transform.eulerAngles.y;
                    if (near) turned += Mathf.DeltaAngle(lastYaw, yaw);
                    lastYaw = yaw;
                    if (Mathf.Abs(turned) >= 1080f) Met();
                    break;
                }
                case K.GrabPlayer:
                {
                    if (me != px) break;
                    var pg = PhysGrabber.instance;
                    var t = pg && pg.grabbed && pg.grabbedPhysGrabObject ? pg.grabbedPhysGrabObject.GetComponent<PlayerTumble>() : null;
                    since = near && t && t.playerAvatar == py ? since + dt : 0f;
                    if (since >= 5f) Met();
                    break;
                }
                case K.FallDamage:
                    if (fellHurt && near) Met();
                    fellHurt = false;
                    break;
                case K.PanHit:
                    if (panHit && near) Met();
                    panHit = false;
                    break;
                case K.LoseHalf:
                {
                    var h = me.playerHealth;
                    if (h && near && startHealth - h.health >= h.maxHealth / 2) Met();
                    if (h && h.health > startHealth) startHealth = h.health;
                    break;
                }
                case K.MonsterGrab:
                {
                    var t = me.tumble;
                    if (near && t && t.CocoonHeld()) Met();
                    break;
                }
            }
        }

        static bool HasInventory()
        {
            var inv = Inventory.instance;
            if (!inv) return false;
            foreach (var s in inv.inventorySpots) if (s && s.CurrentItem) return true;
            return false;
        }

        // ---- patches -------------------------------------------------------------------------------------------

        [HarmonyPatch]
        internal static class Hooks
        {
            [HarmonyPatch(typeof(PlayerAvatar), "JumpRPC")]
            [HarmonyPostfix]
            static void Jump(PlayerAvatar __instance) { if (all.Count > 0) Jumped(__instance); }

            [HarmonyPatch(typeof(PlayerAvatar), "ChatMessageSpeak")]
            [HarmonyPostfix]
            static void Chat(PlayerAvatar __instance, string _message) { if (all.Count > 0) Said(__instance, _message); }

            [HarmonyPatch(typeof(PhysGrabObjectImpactDetector), "Break")]
            [HarmonyPostfix]
            static void Break(PhysGrabObjectImpactDetector __instance, float valueLost) { if (all.Count > 0) Broke(__instance, valueLost); }

            [HarmonyPatch(typeof(PhysGrabObjectImpactDetector), nameof(PhysGrabObjectImpactDetector.DestroyObject))]
            [HarmonyPrefix]
            static void DestroyBefore(PhysGrabObjectImpactDetector __instance, out float __state)
            {
                var v = __instance ? __instance.GetComponent<ValuableObject>() : null;
                var g = __instance ? __instance.GetComponent<PhysGrabObject>() : null;
                __state = v ? Mathf.Max(v.dollarValueOriginal, v.dollarValueCurrent) : 0f;
                if (g && g.dead) __state = -1f;
            }

            [HarmonyPatch(typeof(PhysGrabObjectImpactDetector), nameof(PhysGrabObjectImpactDetector.DestroyObject))]
            [HarmonyPostfix]
            static void DestroyAfter(PhysGrabObjectImpactDetector __instance, float __state)
            {
                if (all.Count == 0 || __state < 0f) return;
                var g = __instance ? __instance.GetComponent<PhysGrabObject>() : null;
                if (g && g.dead) Destroyed(__instance, __state);
            }

            [HarmonyPatch(typeof(ExtractionPoint), "DestroyTheFirstPhysObjectsInHaulList")]
            [HarmonyPrefix]
            static void ExtractOne(ExtractionPoint __instance) { if (all.Count > 0) Extracting(__instance); }

            [HarmonyPatch(typeof(ExtractionPoint), "DestroyAllPhysObjectsInHaulList")]
            [HarmonyPrefix]
            static void ExtractAll(ExtractionPoint __instance) { if (all.Count > 0) Extracting(__instance); }

            [HarmonyPatch(typeof(EnemyHealth), nameof(EnemyHealth.Hurt))]
            [HarmonyPostfix]
            static void Hurt(EnemyHealth __instance) { if (all.Count > 0) EnemyHurt(__instance); }

            [HarmonyPatch(typeof(EnemyHealth), "Death")]
            [HarmonyPostfix]
            static void Death(EnemyHealth __instance) { if (all.Count > 0) EnemyDied(__instance); }

            [HarmonyPatch(typeof(ItemGrenade), "TickEndRPC")]
            [HarmonyPrefix]
            static void Grenade(ItemGrenade __instance) { if (all.Count > 0 && SemiFunc.IsMasterClientOrSingleplayer()) GrenadeWentOff(__instance); }

            [HarmonyPatch(typeof(ItemHealthPack), "UsedRPC")]
            [HarmonyPostfix]
            static void Pack(ItemHealthPack __instance) { if (all.Count > 0) HealthPackUsed(__instance); }

            [HarmonyPatch(typeof(PlayerTumble), "BreakImpact")]
            [HarmonyPrefix]
            static void FallBefore(PlayerTumble __instance, out int __state)
            {
                __state = __instance && __instance.playerAvatar && __instance.playerAvatar.playerHealth ? __instance.playerAvatar.playerHealth.health : -1;
            }

            [HarmonyPatch(typeof(PlayerTumble), "BreakImpact")]
            [HarmonyPostfix]
            static void FallAfter(PlayerTumble __instance, int __state)
            {
                if (all.Count == 0 || __state < 0 || !__instance.playerAvatar || !__instance.playerAvatar.isLocal) return;
                if (__instance.playerAvatar.playerHealth.health < __state) LocalFell();
            }

            [HarmonyPatch(typeof(HurtCollider), "PlayerHurt")]
            [HarmonyPostfix]
            static void HitPlayer(HurtCollider __instance, PlayerAvatar _player)
            {
                if (all.Count == 0 || !_player || !_player.isLocal || !__instance) return;
                var melee = __instance.GetComponentInParent<ItemMelee>();
                if (melee && melee.name.Contains("Frying Pan")) LocalHitByPan();
            }
        }
    }
}
