using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

namespace LimbusCompanyItems
{
    /// <summary>
    /// F-04-10-13, Pink Shoes (Limbus Company, Canto II): a pair of pink high-heel slippers, small loot.
    /// Hold them and press [E] to put them on. Whoever wears them is entranced: their own game walks them to the nearest
    /// living player nearby (or, with no player nearby, the nearest monster nearby) and keeps them pressed up against it,
    /// hugging and rubbing, while it says pickup lines out loud for them (as the Love Potion does). With nobody nearby to
    /// fall for, they walk free until someone comes along. Their eyes swirl pink and a pink
    /// ribbon wraps round their body. The shoes come off when the wearer is knocked over (any tumble they didn't choose:
    /// a hit, a stun, a fall) or dies. They are still loot: worn into the extraction point, they count.
    /// The host owns them: it puts them on, carries the (invisible, untouchable) valuable along with the wearer, and takes
    /// them off. Every player's game draws the shoes, the eyes and the ribbon. The wearer's own game does the walking.
    /// </summary>
    internal class PinkShoes : MonoBehaviour
    {
        internal const string LootName = "Valuable Pink Shoes";
        internal const string DisplayName = "Haunted Shoes";
        const string Mesh = "pinkshoe";
        const float Size = 1.3f;                   // how much bigger than the model (a 23 cm shoe) they are, on the floor and on the feet
        const float HeelToLeg = 0.055f * Size;     // from where the leg goes in, near the heel, to the shoe's middle (its model's origin)
        const float HugDistance = 0.95f;           // body to body (metres): closer than this they're hugging
        static readonly Color Pink = new Color(1f, 0.35f, 0.7f, 1f);

        static Material material, ribbonMaterial;

        // ------------------------------------------------------------------ what they say
        // Said to the one they've fallen for ({name}).
        static readonly string[] Lines =
        {
            "Hey {name}, are you a valuable? Because I'd carry you all the way to extraction.",
            "{name}, are you the taxman? Because you just took everything from me.",
            "{name}, is your health low? Because you made my heart drop.",
            "{name}, you must be a monster, because I can't stop running towards you.",
            "Hold still, {name}. I just want one little hug. Or forty.",
            "{name}, are you an extraction point? I'd stand next to you forever.",
            "{name}, you make my little servos go clippity-cloppity.",
            "Do you believe in love at first scan, {name}, or should I walk past again?",
            "{name}, let's go dancing. These shoes won't let me stop anyway.",
            "{name}, pink is my favourite colour now. It's actually my only colour now.",
            "Don't run, {name}! I only want to wrap you up in ribbons. Lovingly.",
            "{name}, you're worth more than every valuable on this map.",
            "{name}, call me the shop, because I've got everything you need.",
            "{name}, my eyes are spinning and it's all because of you.",
            "Clippity-cloppity, {name}, here I come!",
            "{name}, are you a cart? Because I want to ride with you.",
            "Is it hot in here or is it just {name}'s cooling fan?",
            "{name}, you're so cute I forgot how to walk. Oh wait, the shoes are doing it.",
            "{name}, I'd give you my last upgrade.",
            "Don't mind me, {name}. I'll just be right here. Very right here.",
            "{name}, did it hurt when you fell out of the truck?",
            "{name}, I'd tumble for you. I can't right now, but I would.",
        };
        const string FirstLine = "Oh... they fit perfectly.";

        // ------------------------------------------------------------------ the item

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Small, LootName, out var baseMat, out var box);
            var palette = Assets.LoadPalette(Mesh + "_albedo");
            material = Assets.MakeMaterial(baseMat, "Pink Shoes", palette, 0.75f);
            // the game's rim light (fresnel) lit the insides up white
            if (material.HasProperty("_FresnelAmount")) material.SetFloat("_FresnelAmount", 0f);
            // Only the saturated pinks are patent and glossy: the pale lining and footbed and the heel's dark tip are matte.
            if (material.HasProperty("_SmoothnessTexture"))
            {
                var px = palette.GetPixels32();
                for (int i = 0; i < px.Length; i++) { byte v = px[i].r - px[i].g > 80 ? (byte)255 : (byte)25; px[i] = new Color32(v, v, v, 255); }
                var mask = new Texture2D(palette.width, palette.height, TextureFormat.RGBA32, false)
                    { name = Mesh + "_smoothness", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                mask.SetPixels32(px); mask.Apply();
                material.SetTexture("_SmoothnessTexture", mask);
            }
            // The ribbon: one flat glossy pink.
            var ribbonTex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "pinkshoes_ribbon", filterMode = FilterMode.Point };
            ribbonTex.SetPixel(0, 0, new Color(1f, 0.45f, 0.75f)); ribbonTex.Apply();
            ribbonMaterial = Assets.MakeMaterial(baseMat, "Pink Shoes Ribbon", ribbonTex, 0.6f);
            if (ribbonMaterial.HasProperty("_FresnelAmount")) ribbonMaterial.SetFloat("_FresnelAmount", 0f);
            ribbonMaterial.SetOverrideTag("RenderType", "Opaque");

            var pair = new GameObject("Pink Shoes Model") { layer = go.layer };
            pair.transform.SetParent(go.transform, false);
            foreach (var side in new[] { 1f, -1f })
            {
                var s = Shoe(pair.transform, side);
                s.transform.localPosition = new Vector3(0.058f * Size * side, 0f, 0f);
                s.layer = go.layer;
            }
            Loot.FitBox(box, new Bounds(new Vector3(0f, 0.042f * Size, 0f), new Vector3(0.21f, 0.084f, 0.24f) * Size));
            Loot.SetValue(go, ValuableVolume.Type.Small, Plugin.PinkValueMin.Value, Plugin.PinkValueMax.Value, DisplayName);
            go.AddComponent<PinkShoes>();
            Loot.Register(go, Plugin.PinkSpawns.Value);
        }

        /// <summary>One shoe: the right one, or the left (mirrored).</summary>
        static GameObject Shoe(Transform parent, float side)
        {
            var s = new GameObject(side > 0 ? "Pink Shoe R" : "Pink Shoe L");
            s.transform.SetParent(parent, false);
            s.transform.localScale = new Vector3(side * Size, Size, Size);
            s.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Mesh);
            s.AddComponent<MeshRenderer>().sharedMaterial = material;
            return s;
        }

        PhysGrabObject grab;
        PhotonView view;
        Collider[] colliders;
        Renderer[] pairRenderers;
        PlayerAvatar wearer;
        bool worn;   // set with wearer; if the wearer's gone (left the game) while it's still set, the shoes come back
        float woreAt;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            colliders = GetComponentsInChildren<Collider>(true);
            var model = transform.Find("Pink Shoes Model");
            pairRenderers = model ? model.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            if (!All.Contains(this)) All.Add(this);
        }

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        /// <summary>Every pair in the level: one pair to a player.</summary>
        static readonly List<PinkShoes> All = new List<PinkShoes>();
        static bool Shod(PlayerAvatar p) { All.RemoveAll(s => !s); return p && All.Exists(s => s.wearer == p); }

        void Send(string rpc, params object[] args)
        {
            bool toHost = rpc == nameof(PutOnRPC);
            if (GameManager.Multiplayer() && view) view.RPC(rpc, toHost ? RpcTarget.MasterClient : RpcTarget.All, args);
            else if (rpc == nameof(WearRPC)) WearRPC((int)args[0]);
            else if (rpc == nameof(PutOnRPC)) PutOnRPC((int)args[0]);
            else TakeOffRPC();
        }

        static string hint;
        /// <summary>"Pink Shoes [E]": the game's own label for a thing you can use, with the player's own key.</summary>
        static string Hint => hint ??= DisplayName + " <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        void Update()
        {
            Tell.Tick();
            if (!grab) return;
            if (worn && !wearer) Abandoned();
            if (!wearer)
            {
                bool shod = Shod(PlayerAvatar.instance);
                if (grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, shod ? DisplayName : Hint);
                if (!shod && grab.grabbedLocal && SemiFunc.RunIsLevel() && PlayerAvatar.instance && PlayerAvatar.instance.photonView
                    && PlayerController.instance && PlayerController.instance.InputDisableTimer <= 0f && SemiFunc.InputDown(InputKey.Interact))
                    Send(nameof(PutOnRPC), PlayerAvatar.instance.photonView.ViewID);
                return;
            }
            // Worn: nobody can grab them, nothing can break them.
            grab.OverrideGrabDisable(0.2f);
            grab.OverrideIndestructible(0.2f);
            if (grab.grabbedLocal && PhysGrabber.instance) PhysGrabber.instance.ReleaseObject(view ? view.ViewID : -1);
            if (IsHost && ShouldComeOff()) TakeOff();
            if (wearer && wearer.isLocal) { Drive(); if (charmed) LoveScreen.Charmed(); }
        }

        /// <summary>Host: dead, gone, or knocked over (a tumble the wearer didn't choose: a hit, a stun, a fall).</summary>
        bool ShouldComeOff()
        {
            if (wearer.deadSet || wearer.isDisabled || !wearer.gameObject.activeInHierarchy) return true;
            if (Time.time - woreAt < 1f) return false;
            return wearer.isTumbling && (!wearer.tumble || !wearer.tumble.isPlayerInputTriggered);
        }

        void FixedUpdate()
        {
            // Host: the valuable itself rides along with the wearer, so the extraction point (and the map) find it there.
            if (!wearer || !IsHost || !grab || !grab.rb) return;
            if (wearer.deadSet || wearer.isDisabled) return;
            lastFeet = wearer.transform.position;
            lastFacing = Flat(wearer.transform.forward);
            grab.OverrideKinematic(0.2f);
            grab.rb.MovePosition(wearer.transform.position + Vector3.up * 0.1f);
            grab.rb.MoveRotation(Quaternion.LookRotation(lastFacing));
        }

        Vector3 lastFeet, lastFacing = Vector3.forward;

        /// <summary>Host: off the wearer, and dropped (with a little hop) where they last stood.</summary>
        void TakeOff()
        {
            if (!wearer) return;
            Vector3 at = lastFeet != Vector3.zero ? lastFeet : wearer.transform.position;
            Send(nameof(TakeOffRPC));
            if (!grab || !grab.rb) return;
            grab.OverrideKinematic(0f);
            grab.rb.isKinematic = false;
            grab.Teleport(at + Vector3.up * 0.5f + lastFacing * 0.3f, Quaternion.LookRotation(lastFacing));
            grab.rb.linearVelocity = Vector3.up * 1.5f + lastFacing;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        /// <summary>Host: a player holding them asked to put them on.</summary>
        [PunRPC]
        public void PutOnRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (!IsHost || wearer) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (p && !p.isDisabled && !p.deadSet && !p.isTumbling && p.photonView && !Shod(p)) Send(nameof(WearRPC), playerViewID);
        }

        [PunRPC]
        public void WearRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!p || wearer || Shod(p)) return;
            wearer = p; worn = true; woreAt = Time.time; lastFeet = Vector3.zero;
            Parts();
            foreach (var c in colliders) if (c) c.enabled = false;
            foreach (var r in pairRenderers) if (r) r.enabled = false;
            if (p.isLocal)
            {
                if (PhysGrabber.instance && grab && grab.grabbedLocal) PhysGrabber.instance.ReleaseObject(view ? view.ViewID : -1);
                Say(FirstLine);
                lineIn = 4f;
                pathIn = 0f; pickIn = 0f; target = null; enemy = null; charmed = false;
            }
            Plugin.Log.LogDebug($"Pink Shoes: {p.playerName} put them on.");
            ClearLooks();
            Fit(p, SemiFunc.CosmeticType.FootRight, 1f);
            Fit(p, SemiFunc.CosmeticType.FootLeft, -1f);
            Eyes(p);
            Ribbon(p);
        }

        [PunRPC]
        public void TakeOffRPC(PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            if (!wearer) return;
            Plugin.Log.LogDebug($"Pink Shoes: they came off {wearer.playerName}.");
            if (wearer.isLocal) LetGo();
            wearer = null; worn = false;
            ClearLooks();
            Parts();
            foreach (var c in colliders) if (c) c.enabled = true;
            foreach (var r in pairRenderers) if (r) r.enabled = true;
            if (IsHost && grab) grab.OverrideKinematic(0f);
        }

        /// <summary>Everyone: the wearer left the game with them on. They show again, solid, where the wearer last stood.</summary>
        void Abandoned()
        {
            worn = false;
            ClearLooks();
            Parts();
            foreach (var c in colliders) if (c) c.enabled = true;
            foreach (var r in pairRenderers) if (r) r.enabled = true;
            if (!IsHost || !grab || !grab.rb) return;
            grab.OverrideKinematic(0f);
            grab.rb.isKinematic = false;
            if (lastFeet != Vector3.zero) grab.Teleport(lastFeet + Vector3.up * 0.5f, Quaternion.LookRotation(lastFacing));
        }

        /// <summary>Its colliders and the pair's renderers, found now if an RPC came before Start.</summary>
        void Parts()
        {
            if (colliders == null) colliders = GetComponentsInChildren<Collider>(true);
            if (pairRenderers == null) { var model = transform.Find("Pink Shoes Model"); pairRenderers = model ? model.GetComponentsInChildren<Renderer>(true) : new Renderer[0]; }
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (wearer && wearer.isLocal) LetGo();
            ClearLooks();
        }

        // ------------------------------------------------------------------ entranced (the wearer's own game)

        // Who they've fallen for: a player if there's one nearby, otherwise a monster nearby; with neither, nobody yet,
        // and until then the wearer has their legs to themselves.
        PlayerAvatar target;
        Enemy enemy;
        EnemyParent enemyParent;
        string enemyName;
        bool charmed;
        float pickIn, pathIn, lineIn, stuckFor, sidestepFor;
        float sidestep = 1f;
        readonly List<Vector3> corners = new List<Vector3>();
        int corner;
        NavMeshPath path;

        void LetGo()
        {
            Entranced.Release();
            if (CameraAim.Instance) CameraAim.Instance.AimTargetSoftReset(gameObject);
        }

        static float NextLine() => Random.Range(Plugin.PinkLineMin.Value, Mathf.Max(Plugin.PinkLineMin.Value, Plugin.PinkLineMax.Value));

        /// <summary>Out loud, through the game's chat and its text-to-speech, in the Love Potion's pink.</summary>
        static void Say(string text)
        {
            var chat = ChatManager.instance;
            if (!chat) return;
            chat.PossessChatScheduleStart(10);
            chat.PossessChat(ChatManager.PossessChatID.LovePotion, text, 1f, Pink, 0f, false, 0, null, "en-US");
            chat.PossessChatScheduleEnd();
        }

        static bool Alive(PlayerAvatar p) => p && !p.isDisabled && !p.deadSet && p.gameObject.activeInHierarchy;

        static bool Alive(EnemyParent ep) => ep && ep.Spawned && ep.Enemy && ep.Enemy.gameObject.activeInHierarchy
            && !(ep.Enemy.HasHealth && ep.Enemy.Health && ep.Enemy.Health.dead);

        static Vector3 Where(Enemy e) => e.CenterTransform ? e.CenterTransform.position : e.transform.position;

        bool HasTarget => target || enemy;

        /// <summary>Once a second: the nearest living player within range; if none, the nearest monster within range.
        /// A sweetheart already chosen is kept while alive, even out of range, unless a player turns up for a monster.</summary>
        void Pick(PlayerAvatar me)
        {
            float range = Plugin.PinkCharmRange.Value;
            Vector3 at = me.transform.position;
            PlayerAvatar best = null; float bestD = range * range;
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!Alive(p) || p == me) continue;
                float d = (p.transform.position - at).sqrMagnitude;
                if (d <= bestD) { bestD = d; best = p; }
            }
            if (target && !Alive(target)) target = null;
            if (enemy && !Alive(enemyParent)) enemy = null;
            if (best && (!target || best != target) && (!target || (best.transform.position - at).sqrMagnitude < (target.transform.position - at).sqrMagnitude))
            { target = best; enemy = null; pathIn = 0f; }
            if (!target && !enemy && EnemyDirector.instance && EnemyDirector.instance.enemiesSpawned != null)
            {
                EnemyParent bestE = null; float bestED = range * range;
                foreach (var ep in EnemyDirector.instance.enemiesSpawned)
                {
                    if (!Alive(ep)) continue;
                    float d = (Where(ep.Enemy) - at).sqrMagnitude;
                    if (d <= bestED) { bestED = d; bestE = ep; }
                }
                if (bestE) { enemy = bestE.Enemy; enemyParent = bestE; enemyName = bestE.enemyName; pathIn = 0f; }
            }
            bool now = HasTarget;
            if (now && !charmed)
            {
                Plugin.Log.LogDebug($"Pink Shoes: {me.playerName} fell for {(target ? target.playerName : enemyName)}.");
                lineIn = 1.5f;
            }
            if (!now && charmed) LetGo();
            charmed = now;
        }

        void Drive()
        {
            var me = wearer;
            var pc = PlayerController.instance;
            if (!pc || me.isDisabled || me.deadSet || me.isTumbling) { Entranced.Release(); return; }

            if ((pickIn -= Time.deltaTime) <= 0f) { pickIn = 1f; Pick(me); }
            if (target && !Alive(target)) target = null;
            if (enemy && !Alive(enemyParent)) enemy = null;
            if (!HasTarget) { if (charmed) { LetGo(); charmed = false; } return; }     // nobody to fall for yet

            Vector3 at = me.transform.position;
            Vector3 dest = target ? target.transform.position : Where(enemy);
            float hugAt = target ? HugDistance : HugDistance + 0.5f;          // monsters are bigger round the middle

            if ((pathIn -= Time.deltaTime) <= 0f) { pathIn = 0.5f; Path(at, dest); }
            while (corner < corners.Count - 1 && FlatDist(at, corners[corner]) < 0.5f) corner++;
            Vector3 steer = corner < corners.Count ? corners[corner] : dest;

            float dist = FlatDist(at, dest);
            bool level = Mathf.Abs(dest.y - at.y) < (target ? 1.2f : 2f);
            if (dist < 3f && level) steer = dest;                                  // near: straight to them
            Vector3 dir = Flat(steer - at);
            bool hugging = dist < hugAt && level;
            float amount = 1f;
            if (hugging)
            {
                // Pressed up against them, rubbing from side to side.
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                dir = (dir * 0.6f + side * Mathf.Sin(Time.time * 7f) * 0.8f).normalized;
                amount = 0.6f;
            }
            else
            {
                // Stuck on something: step aside for a moment and look for the way again.
                float speed = pc.rb ? new Vector3(pc.rb.linearVelocity.x, 0f, pc.rb.linearVelocity.z).magnitude : 1f;
                if (sidestepFor > 0f) { sidestepFor -= Time.deltaTime; dir = (dir + Vector3.Cross(Vector3.up, dir) * sidestep).normalized; }
                else if (speed < 0.25f && (stuckFor += Time.deltaTime) > 1.5f) { stuckFor = 0f; sidestepFor = 0.8f; sidestep = Random.value < 0.5f ? -1f : 1f; pathIn = 0f; }
                else if (speed >= 0.25f) stuckFor = 0f;
            }

            var local = pc.transform.InverseTransformDirection(dir);
            Entranced.MoveX = local.x * amount; Entranced.MoveY = local.z * amount;
            Entranced.Sprint = !hugging && Plugin.PinkRunDistance.Value > 0f && dist > Plugin.PinkRunDistance.Value;
            Entranced.Keep();
            pc.MoveMult(Plugin.PinkWalkSpeed.Value, 0.2f);
            ToggleSprint(pc) = false; ToggleCrouch(pc) = false;     // a sprint or crouch left switched on stays off

            // Their eyes stay on their sweetheart (or on the way to them).
            if (CameraAim.Instance)
            {
                Vector3 look;
                if (dist > 3f) look = new Vector3(steer.x, at.y + 1.4f, steer.z) + dir * 2f;
                else if (target && target.PlayerVisionTarget && target.PlayerVisionTarget.VisionTransform) look = target.PlayerVisionTarget.VisionTransform.position;
                else look = dest + Vector3.up * 0.3f;
                CameraAim.Instance.AimTargetSoftSet(look, 0.25f, 3f, 3f, gameObject, 50);
            }

            if ((lineIn -= Time.deltaTime) <= 0f)
            {
                lineIn = NextLine();
                string name = target ? target.playerName : enemyName;
                Say(Lines[Random.Range(0, Lines.Length)].Replace("{name}", string.IsNullOrEmpty(name) ? "you" : name));
            }
        }

        static readonly HarmonyLib.AccessTools.FieldRef<PlayerController, bool> ToggleSprint = HarmonyLib.AccessTools.FieldRefAccess<PlayerController, bool>("toggleSprint");
        static readonly HarmonyLib.AccessTools.FieldRef<PlayerController, bool> ToggleCrouch = HarmonyLib.AccessTools.FieldRefAccess<PlayerController, bool>("toggleCrouch");

        static float FlatDist(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

        /// <summary>The way there along the level's navmesh, the one monsters walk; straight there if there isn't one.</summary>
        void Path(Vector3 from, Vector3 to)
        {
            corners.Clear(); corner = 0;
            if (path == null) path = new NavMeshPath();
            if (NavMesh.SamplePosition(from, out var a, 2.5f, NavMesh.AllAreas) && NavMesh.SamplePosition(to, out var b, 2.5f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status != NavMeshPathStatus.PathInvalid)
            {
                corners.AddRange(path.corners);
                if (corners.Count > 1) corner = 1;
            }
            corners.Add(to);
        }

        // ------------------------------------------------------------------ looks (every player's game)

        class Foot
        {
            public GameObject shoe;
            public Transform anchor;
            public Renderer reference;
            public Vector3 local;
        }

        readonly List<Foot> feet = new List<Foot>();
        readonly List<GameObject> extras = new List<GameObject>();          // swirls and the ribbon
        readonly List<(GameObject go, Renderer reference)> follow = new List<(GameObject, Renderer)>();
        readonly List<(Renderer r, Material[] mats)> tinted = new List<(Renderer, Material[])>();
        readonly List<Transform> swirls = new List<Transform>();

        void ClearLooks()
        {
            foreach (var f in feet) if (f.shoe) Destroy(f.shoe);
            feet.Clear();
            foreach (var g in extras) if (g) Destroy(g);
            extras.Clear(); follow.Clear(); swirls.Clear();
            foreach (var (r, mats) in tinted)
                if (r)
                {
                    foreach (var m in r.sharedMaterials) if (m && m.name.EndsWith("(Pink Shoes)")) Destroy(m);
                    r.sharedMaterials = mats;
                }
            tinted.Clear();
        }

        static List<Renderer> SlotMeshes(PlayerCosmetics cos, params SemiFunc.CosmeticType[] slots)
        {
            var meshes = new List<Renderer>();
            if (!cos || cos.cosmeticParents == null) return meshes;
            foreach (var slot in slots)
            {
                var cp = cos.cosmeticParents.Find(x => x.cosmeticType == slot);
                if (cp?.baseMeshes != null) foreach (var t in cp.baseMeshes) if (t) meshes.AddRange(t.GetComponentsInChildren<Renderer>(true));
            }
            meshes.RemoveAll(r => !(r is MeshRenderer || r is SkinnedMeshRenderer));
            return meshes;
        }

        /// <summary>The corners of the renderers' meshes, in the world.</summary>
        static IEnumerable<Vector3> Corners(List<Renderer> meshes)
        {
            foreach (var r in meshes)
            {
                Mesh m = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!m) continue;
                var b = m.bounds;
                for (int i = 0; i < 8; i++)
                    yield return r.transform.TransformPoint(new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z));
            }
        }

        /// <summary>A shoe on a foot (as the Red Shoes in LobCorpItems): hung on the game's foot attachment point,
        /// heel under where the leg goes in, standing on the floor.</summary>
        void Fit(PlayerAvatar p, SemiFunc.CosmeticType type, float side)
        {
            var cos = p.playerCosmetics;
            var parent = cos && cos.cosmeticParents != null ? cos.cosmeticParents.Find(x => x.cosmeticType == type) : null;
            Transform anchor = parent != null ? parent.parent : null;
            if (!anchor) { Plugin.Log.LogWarning($"Pink Shoes: {p.name} has no {type} attachment point."); return; }
            bool rightSide = type == SemiFunc.CosmeticType.FootRight;
            var meshes = rightSide
                ? SlotMeshes(cos, SemiFunc.CosmeticType.LegRightMesh, SemiFunc.CosmeticType.LegRight)
                : SlotMeshes(cos, SemiFunc.CosmeticType.LegLeftMesh, SemiFunc.CosmeticType.LegLeft);

            var body = p.playerAvatarVisuals ? p.playerAvatarVisuals.transform : p.transform;
            Vector3 fwd = Flat(body.forward), right = Vector3.Cross(Vector3.up, fwd);
            float relR = 0.07f * (rightSide ? 1f : -1f);
            if (meshes.Count > 0)
            {
                float minR = float.MaxValue, maxR = float.MinValue;
                foreach (var c in Corners(meshes)) { float rr = Vector3.Dot(c - p.transform.position, right); minR = Mathf.Min(minR, rr); maxR = Mathf.Max(maxR, rr); }
                float mid = (minR + maxR) / 2f;
                if (Mathf.Abs(mid) < 0.2f) relR = mid;
            }
            float relF = Vector3.Dot(anchor.position - p.transform.position, fwd) + HeelToLeg;
            if (Mathf.Abs(relF) > 0.3f) relF = HeelToLeg;
            Vector3 centre = p.transform.position + right * relR + fwd * relF;

            var shoe = Shoe(null, side);
            shoe.name = "Pink Shoe (worn) " + type;
            shoe.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(fwd));
            shoe.transform.SetParent(anchor, true);
            var foot = new Foot { shoe = shoe, anchor = anchor, reference = meshes.Count > 0 ? meshes[0] : null, local = shoe.transform.localPosition };
            feet.Add(foot);
            Show(foot.shoe, foot.reference, anchor);
        }

        /// <summary>The eyes: the pupils turn pink, and a pink swirl turns slowly over each.</summary>
        void Eyes(PlayerAvatar p)
        {
            var eyes = p.playerAvatarVisuals ? p.playerAvatarVisuals.playerEyes : null;
            if (!eyes) { Plugin.Log.LogWarning($"Pink Shoes: {p.name} has no eyes to swirl."); return; }
            foreach (var (pupil, eye) in new[] { (eyes.pupilLeft, eyes.eyeLeft), (eyes.pupilRight, eyes.eyeRight) })
            {
                if (!pupil) continue;
                var rs = new List<Renderer>(pupil.GetComponentsInChildren<Renderer>(true));
                rs.RemoveAll(r => !(r is MeshRenderer || r is SkinnedMeshRenderer));
                if (rs.Count == 0) { Plugin.Log.LogWarning($"Pink Shoes: {p.name}'s pupil \"{pupil.name}\" has no model."); continue; }
                Bounds b = rs[0].bounds;
                foreach (var r in rs)
                {
                    b.Encapsulate(r.bounds);
                    var mats = r.sharedMaterials;
                    tinted.Add((r, mats));
                    var copies = new Material[mats.Length];
                    for (int i = 0; i < mats.Length; i++) copies[i] = mats[i] ? Tint(mats[i]) : null;
                    r.sharedMaterials = copies;
                }
                // The swirl: a little disc just in front of the pupil, facing out of the eye.
                Vector3 outward = eye ? pupil.position - eye.position : Vector3.zero;
                if (outward.sqrMagnitude < 1e-8f) outward = p.playerAvatarVisuals.transform.forward;
                outward.Normalize();
                float reach = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(outward.x), Mathf.Abs(outward.y), Mathf.Abs(outward.z))));
                float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 1.15f;
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Pink Shoes Swirl";
                var col = quad.GetComponent<Collider>(); if (col) Destroy(col);
                quad.GetComponent<MeshRenderer>().sharedMaterial = Fx.Mat("pinkshoes_swirl");
                quad.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                quad.transform.SetPositionAndRotation(b.center + outward * (reach + 0.002f), Quaternion.LookRotation(-outward));
                quad.transform.localScale = Vector3.one * Mathf.Clamp(size, 0.01f, 0.2f);
                quad.transform.SetParent(pupil, true);
                extras.Add(quad); swirls.Add(quad.transform); follow.Add((quad, rs[0]));
                Plugin.Log.LogDebug($"Pink Shoes: swirled {p.name}'s pupil \"{pupil.name}\" ({rs.Count} renderers, shader {(rs[0].sharedMaterial ? rs[0].sharedMaterial.shader.name : "none")}, size {size:F3} m).");
            }
        }

        static Material Tint(Material m)
        {
            var t = new Material(m) { name = m.name + " (Pink Shoes)" };
            var sh = t.shader;
            for (int i = 0; i < sh.GetPropertyCount(); i++)
            {
                string n = sh.GetPropertyName(i);
                var type = sh.GetPropertyType(i);
                if (type == UnityEngine.Rendering.ShaderPropertyType.Color && !n.Contains("Emission") && !n.Contains("Fresnel")) t.SetColor(n, Pink);
                if (type == UnityEngine.Rendering.ShaderPropertyType.Texture && (n == "_BaseTexture" || n == "_MainTex" || n == "_AlbedoTexture" || n == "_BaseMap")) t.SetTexture(n, Texture2D.whiteTexture);
            }
            if (t.HasProperty("_EmissionColor")) { t.SetColor("_EmissionColor", Pink * 0.6f); t.EnableKeyword("_EMISSION"); }
            if (t.HasProperty("_EmissionTexture")) t.SetTexture("_EmissionTexture", Texture2D.whiteTexture);
            return t;
        }

        /// <summary>The ribbon: a pink band winding round and round the body, from the hips up to the shoulders.</summary>
        void Ribbon(PlayerAvatar p)
        {
            var cos = p.playerCosmetics;
            var parent = cos && cos.cosmeticParents != null ? cos.cosmeticParents.Find(x => x.cosmeticType == SemiFunc.CosmeticType.BodyTop) : null;
            Transform anchor = parent != null ? parent.parent : null;
            if (!anchor) { Plugin.Log.LogWarning($"Pink Shoes: {p.name} has no body attachment point."); return; }
            var meshes = SlotMeshes(cos, SemiFunc.CosmeticType.BodyTopMesh, SemiFunc.CosmeticType.BodyBottomMesh);
            var body = p.playerAvatarVisuals ? p.playerAvatarVisuals.transform : p.transform;
            Vector3 fwd = Flat(body.forward), right = Vector3.Cross(Vector3.up, fwd);

            // The body's size, in the frame of the body you see.
            Vector3 centre = anchor.position; float rf = 0.17f, rr = 0.2f, y0 = anchor.position.y - 0.3f, y1 = anchor.position.y + 0.2f;
            if (meshes.Count > 0)
            {
                float minF = float.MaxValue, maxF = float.MinValue, minR = float.MaxValue, maxR = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                foreach (var c in Corners(meshes))
                {
                    float f = Vector3.Dot(c, fwd), r = Vector3.Dot(c, right);
                    minF = Mathf.Min(minF, f); maxF = Mathf.Max(maxF, f); minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r);
                    minY = Mathf.Min(minY, c.y); maxY = Mathf.Max(maxY, c.y);
                }
                centre = fwd * ((minF + maxF) / 2f) + right * ((minR + maxR) / 2f);
                rf = (maxF - minF) / 2f; rr = (maxR - minR) / 2f; y0 = minY; y1 = maxY;
            }
            float h = y1 - y0;
            if (h < 0.1f || h > 1.5f || rf < 0.03f || rf > 0.6f || rr < 0.03f || rr > 0.6f)
            {
                Plugin.Log.LogWarning($"Pink Shoes: {p.name}'s body measured oddly ({rr * 2:F2} x {rf * 2:F2} x {h:F2} m), using a semibot's size.");
                centre = anchor.position; rf = 0.17f; rr = 0.2f; y0 = anchor.position.y - 0.3f; y1 = anchor.position.y + 0.2f; h = y1 - y0;
            }
            rf *= 1.1f; rr *= 1.1f;
            float bottom = y0 + h * 0.12f, top = y1 - h * 0.12f;

            // A helix: 3 turns, a 6 cm band, its edges a little ruffled.
            const int N = 220; const float Turns = 3f, Width = 0.06f;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int>();
            // Which winding faces out (Unity: a triangle a, b, c faces along Cross(b - a, c - a)): try the first one.
            Vector3 Edge(float a) => right * Mathf.Cos(a) * rr + fwd * Mathf.Sin(a) * rf;
            float a1 = Turns * Mathf.PI * 2f / N;
            Vector3 p0 = Edge(0f), p1 = p0 + Vector3.up * Width, p2 = Edge(a1) + Vector3.up * ((top - bottom) / N);
            bool flip = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), right) < 0f;
            for (int side = 0; side < 2; side++)                   // outside, then the inside facing in
            {
                int baseIndex = verts.Count;
                for (int i = 0; i <= N; i++)
                {
                    float u = i / (float)N, a = u * Turns * Mathf.PI * 2f;
                    float y = Mathf.Lerp(bottom, top, u);
                    float wob = 1f + 0.04f * Mathf.Sin(a * 3f);
                    Vector3 radial = right * Mathf.Cos(a) * rr * wob + fwd * Mathf.Sin(a) * rf * wob;
                    Vector3 axis = new Vector3(centre.x, y, centre.z);
                    Vector3 n = (right * Mathf.Cos(a) / rr + fwd * Mathf.Sin(a) / rf).normalized;
                    Vector3 lift = Vector3.up * (Width / 2f);
                    Vector3 lo = axis + radial - lift, hi = axis + radial + lift;
                    verts.Add(anchor.InverseTransformPoint(lo)); verts.Add(anchor.InverseTransformPoint(hi));
                    Vector3 ln = anchor.InverseTransformDirection(side == 0 ? n : -n);
                    norms.Add(ln); norms.Add(ln);
                }
                for (int i = 0; i < N; i++)
                {
                    int k = baseIndex + i * 2;
                    if ((side == 0) != flip) { tris.Add(k); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 1); tris.Add(k + 3); tris.Add(k + 2); }
                    else { tris.Add(k); tris.Add(k + 2); tris.Add(k + 1); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 3); }
                }
            }
            var mesh = new Mesh { name = "Pink Shoes Ribbon" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetTriangles(tris, 0);
            var uv = new Vector2[verts.Count]; for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(0.5f, 0.5f);
            mesh.uv = uv;
            mesh.RecalculateBounds();
            var ribbon = new GameObject("Pink Shoes Ribbon");
            ribbon.transform.SetParent(anchor, false);
            ribbon.AddComponent<MeshFilter>().sharedMesh = mesh;
            ribbon.AddComponent<MeshRenderer>().sharedMaterial = ribbonMaterial;
            extras.Add(ribbon);
            follow.Add((ribbon, meshes.Count > 0 ? meshes[0] : null));
            Show(ribbon, meshes.Count > 0 ? meshes[0] : null, anchor);
            Plugin.Log.LogDebug($"Pink Shoes: ribbon round {p.name}: body {rr * 2:F2} x {rf * 2:F2} m, {bottom - p.transform.position.y:F2} to {top - p.transform.position.y:F2} m up, on \"{anchor.name}\".");
        }

        void LateUpdate()
        {
            if (!wearer) return;
            foreach (var f in feet)
            {
                if (!f.shoe) continue;
                var t = f.shoe.transform;
                t.localPosition = f.local;
                float floor = wearer.transform.position.y;          // the leg swings: never sink into the floor
                if (t.position.y < floor) t.position += Vector3.up * (floor - t.position.y);
                Show(f.shoe, f.reference, f.anchor);
            }
            foreach (var (go, reference) in follow) Show(go, reference, go ? go.transform.parent : null);
            foreach (var s in swirls) if (s) s.Rotate(0f, 0f, -200f * Time.deltaTime, Space.Self);
        }

        /// <summary>Seen as the body part it's on is: hidden when the game hides it, shadow-only when that part is (your own
        /// body in first person), on its layer.</summary>
        static void Show(GameObject go, Renderer reference, Transform anchor)
        {
            if (!go) return;
            bool show = anchor && (reference ? reference.enabled && reference.gameObject.activeInHierarchy : anchor.gameObject.activeInHierarchy);
            if (go.activeSelf != show) go.SetActive(show);
            if (!show || !reference) return;
            go.layer = reference.gameObject.layer;
            var r = go.GetComponent<MeshRenderer>();
            if (r && go.name != "Pink Shoes Swirl" && r.shadowCastingMode != reference.shadowCastingMode) r.shadowCastingMode = reference.shadowCastingMode;
            if (r && go.name == "Pink Shoes Swirl" && reference.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) r.enabled = false;
            else if (r && go.name == "Pink Shoes Swirl") r.enabled = true;
        }
    }
}
