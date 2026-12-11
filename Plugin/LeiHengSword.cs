using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace LimbusCompanyItems
{
    /// <summary>
    /// Lei Heng's sword (Limbus Company, Canto VIII): a red dao with six bullet chambers standing in its spine and a
    /// revolver cylinder at the hilt. A shop item built on REPO's own sword, so it swings and hits like it.
    /// Hold it and press [E]: the bullets in the blade's six chambers go off, each chamber flashes, throws sparks and
    /// smoke out of its open top, and the blast pushes the blade at every chamber, edge first. No animation: REPO's own
    /// physics swings the sword from that push, and REPO's own melee hit (it hits when the blade moves fast enough)
    /// makes it a slash. Sound: Lei Heng's own attack sound from Limbus Company (eomcapo_1_1-0).
    /// The host moves the sword (it simulates held items) and deals the hits; everyone sees and hears the shots.
    /// </summary>
    [DefaultExecutionOrder(200)]        // after ItemMelee, so the slackened hold during the blast wins each physics step
    internal class LeiHengSword : MonoBehaviour
    {
        internal const string PrefabName = "Item Tanglecleaver";
        internal const string DisplayName = "Tanglecleaver";
        const string Mesh = "leiheng", IgniteSound = "leiheng_ignite";

        // The model's own axes (Blender -> Unity: x across the blade, y up from the spine, z along the blade from its
        // base) turned so the blade points up the sword's y like REPO's, its spine to -z and its edge to +z. Held, REPO
        // tilts a sword's top 45 degrees forward, which puts +z forward and down: the edge faces down, the chambers up.
        static readonly Quaternion Turn = Quaternion.LookRotation(Vector3.up, Vector3.back);
        static readonly Vector3 GripInMesh = new Vector3(0f, -0.022f, -0.364f);    // the handle's middle
        // The open tops of the six blade chambers, in the model's own space (printed by tools/blender_leiheng.py).
        static readonly Vector3[] ChamberTops = {
            new Vector3(0f, 0.0122f, 0.0800f), new Vector3(0f, 0.0075f, 0.1880f), new Vector3(0f, 0.0048f, 0.2976f),
            new Vector3(0f, 0.0073f, 0.4056f), new Vector3(0f, 0.0181f, 0.5240f), new Vector3(0f, 0.0425f, 0.6424f) };

        static Vector3 meshOffset;                 // where the model sits in the sword's space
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
            var mesh = Assets.LoadMesh(Mesh);
            mesh.RecalculateTangents();
            var albedo = Assets.LoadTexture(Mesh + "_albedo"); albedo.anisoLevel = 4;
            var mat = Assets.MakeMaterial(baseMat, DisplayName, albedo, 0.5f);
            Metal(mat);
            var dim = new Material(mat) { name = DisplayName + " (broken)" };
            foreach (var c in new[] { "_BaseColor", "_Color", "_AlbedoColor" }) if (dim.HasProperty(c)) dim.SetColor(c, new Color(0.45f, 0.45f, 0.45f));

            var grip = go.transform.Find("Force Grab Point");
            Vector3 at = grip ? grip.localPosition : new Vector3(0f, -0.41f, 0f);
            meshOffset = at - Turn * (GripInMesh * Size);   // the grip stays where the hand holds it
            foreach (var (t, m) in new[] { (healthy, mat), (broken, dim) })
            {
                if (!t) continue;
                t.localPosition = meshOffset; t.localRotation = Turn; t.localScale = Vector3.one * Size;
                t.GetComponent<MeshFilter>().sharedMesh = mesh;
                t.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
            // its body, in the sword's space
            var mb = mesh.bounds;
            var b = new Bounds(ToItem(mb.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(ToItem(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            var bladeBox = go.transform.Find("Semi Box Collider");
            if (bladeBox) { bladeBox.localPosition = b.center; bladeBox.localScale = new Vector3(b.size.x * 0.8f, b.size.y, Mathf.Max(0.05f, b.size.z * 0.8f)); }
            var cube = go.transform.Find("ItemEquipCube");
            if (cube) { cube.localPosition = b.center; cube.localScale = new Vector3(b.size.x * 0.8f, b.size.y, 0.06f); }
            float stretch = b.max.y / 0.63f;              // REPO's sword blade ends about 0.63 up
            var hurt = go.transform.Find("Hurt Collider Rotation/Hurt Collider");
            if (hurt) { hurt.localScale = Vector3.Scale(hurt.localScale, new Vector3(1.2f, stretch, 1.1f)); hurt.localPosition = Vector3.Scale(hurt.localPosition, new Vector3(1f, stretch, 1f)); }
            var swing = go.transform.Find("Swing Point");
            if (swing) swing.localPosition = new Vector3(0f, b.max.y * 0.85f, 0f);
            Loot.FrameIcon(go, b);

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            if (!Plugin.LeiHengEnabled.Value) item.maxAmountInShop = 0;   // always registered (so a client whose config differs still has it); just never stocked
            item.description = "A red dao with six chambers loaded in its spine. Set them off and the blade cuts by itself.";
            item.maxAmountInShop = 1;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.LeiHengPrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.LeiHengPrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            // Held edge-down always: REPO's sword turns itself to face whichever way it is moving (and either side may
            // lead); this one keeps the pose above, so the chambers stay on top and the blast drives the edge down.
            var melee = go.GetComponent<ItemMelee>();
            if (melee) { melee.turnWeapon = false; melee.customRotation = Quaternion.identity; melee.orientationOffset = Vector3.zero; }
            go.AddComponent<LeiHengSword>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {value.valueMin:0}-{value.valueMax:0} (the sword's x{Plugin.LeiHengPrice.Value}).");
        }

        /// <summary>The gold and brass shine: the metal map baked with the model (only the metal parts are metal).</summary>
        static void Metal(Material mat)
        {
            var metal = Assets.LoadTexture(Mesh + "_metal");
            var smooth = Assets.LoadTexture(Mesh + "_smooth");
            if (mat.HasProperty("_MetallicTexture")) { mat.SetTexture("_MetallicTexture", metal); if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f); }
            if (mat.HasProperty("_SmoothnessTexture")) { mat.SetTexture("_SmoothnessTexture", smooth); foreach (var p in new[] { "_Smoothness", "_Glossiness" }) if (mat.HasProperty(p)) mat.SetFloat(p, 1f); }
            if (mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", metal); mat.EnableKeyword("_METALLICGLOSSMAP");
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
                if (mat.HasProperty("_GlossMapScale")) mat.SetFloat("_GlossMapScale", 1f);
            }
            Plugin.Log.LogDebug($"{DisplayName}: shader {mat.shader.name}; metal map on " +
                (mat.HasProperty("_MetallicTexture") ? "_MetallicTexture" : mat.HasProperty("_MetallicGlossMap") ? "_MetallicGlossMap" : "nothing (no metal property)"));
        }

        PhysGrabObject grab;
        ItemMelee melee;
        float looseUntil;          // host: the hold is slack until then, so the blast can throw the blade
        PhotonView view;
        Rigidbody rb;
        HurtCollider[] hurts;
        int[] baseDamage;
        float cooldownUntil;       // when it can go off again (set by every game when it goes off)
        float pressedAt = -9f;     // my last press, so one press asks once
        int pushSteps;             // host: physics steps of push left
        float damageUntil;         // host: the slash's damage is on until then

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();
        const int PushSteps = 3;

        static string hint;
        static string Hint => hint ??= DisplayName + " - Ignite <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            melee = GetComponent<ItemMelee>();
            view = GetComponent<PhotonView>();
            rb = GetComponent<Rigidbody>();
            hurts = GetComponentsInChildren<HurtCollider>(true);
            baseDamage = new int[hurts.Length];
            for (int i = 0; i < hurts.Length; i++) baseDamage[i] = hurts[i].enemyDamage;
        }

        void Update()
        {
            Tell.Tick();
            if (IsHost && damageUntil > 0f && Time.time > damageUntil) { damageUntil = 0f; SetDamage(false); }
            if (!grab || !grab.grabbedLocal) return;
            if (ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
            if (!SemiFunc.InputDown(InputKey.Interact) || !SemiFunc.RunIsLevel() && !SemiFunc.RunIsShop() && !SemiFunc.RunIsArena()) return;
            if (Time.time < cooldownUntil || Time.time < pressedAt + 0.25f) return;
            pressedAt = Time.time;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(AskRPC), RpcTarget.MasterClient);
            else AskRPC();
        }

        /// <summary>Host: the holder pressed [E].</summary>
        [PunRPC]
        public void AskRPC()
        {
            if (!IsHost || Time.time < cooldownUntil) return;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(IgniteRPC), RpcTarget.All);
            else IgniteRPC();
        }

        /// <summary>Everyone: the six shots. The host also pushes the blade and turns the slash's damage on.</summary>
        [PunRPC]
        public void IgniteRPC(PhotonMessageInfo info = default)
        {
            if (info.Sender != null && !SemiFunc.MasterOnlyRPC(info)) return;
            cooldownUntil = Time.time + Mathf.Max(0.3f, Plugin.LeiHengCooldown.Value);
            Assets.Play(Assets.LoadSound(IgniteSound), transform, Plugin.LeiHengVolume.Value, 25f);
            var shake = GameDirector.instance ? GameDirector.instance.CameraImpact : null;
            if (shake) shake.ShakeDistance(3f, 2f, 10f, transform.position, 0.25f);
            foreach (var top in ChamberTops) Shot.Fire(transform, ToItem(top), Turn * Vector3.up);
            if (!IsHost) return;
            pushSteps = PushSteps;
            damageUntil = Time.time + 0.6f;
            looseUntil = Time.time + Mathf.Max(0.1f, Plugin.LeiHengLoose.Value);
            SetDamage(true);
            // REPO's own slash: the sword goes into its swinging state, so its hitbox is on and its hits count
            if (melee) melee.ForceSwing(0.6f);
            Plugin.Log.LogDebug($"[Tanglecleaver] ignite: push {Plugin.LeiHengPush.Value} by the host, damage {Plugin.LeiHengDamage.Value}, " +
                $"swinging={(melee ? melee.IsSwinging().ToString() : "no melee")}, held={(grab && grab.grabbed)}");
        }

        /// <summary>Host: the blast, a few physics steps long, at every chamber, towards the edge.</summary>
        void FixedUpdate()
        {
            if (melee)
            {
                bool loose = looseUntil > 0f && Time.time < looseUntil;
                // REPO holds a sword at its pose with a turning force and keeps re-aiming it every step. Let go of the
                // aim for the blast, so the blade really swings through, then take it back.
                melee.usesForceRotation = !loose;
                if (loose && grab) grab.OverrideTorqueStrength(0.02f);
                if (!loose && looseUntil > 0f) { looseUntil = 0f; Plugin.Log.LogDebug("[Tanglecleaver] hold restored"); }
            }
            if (pushSteps <= 0 || !rb || rb.isKinematic) return;
            pushSteps--;
            float total = rb.mass * Mathf.Max(0f, Plugin.LeiHengPush.Value);       // a change in speed of about this, all told
            Vector3 edge = transform.TransformDirection(Turn * Vector3.down);         // out of the chambers' tops is up: the blade goes the other way
            float each = total / (ChamberTops.Length * PushSteps);
            foreach (var top in ChamberTops) rb.AddForceAtPosition(edge * each, transform.TransformPoint(ToItem(top)), ForceMode.Impulse);
            if (pushSteps == 0) Plugin.Log.LogDebug($"[Tanglecleaver] push done: spin {rb.angularVelocity.magnitude:0.0} rad/s, speed {rb.linearVelocity.magnitude:0.0} m/s");
        }

        void SetDamage(bool slash)
        {
            for (int i = 0; i < hurts.Length; i++)
                if (hurts[i]) hurts[i].enemyDamage = slash ? Mathf.Max(baseDamage[i], Plugin.LeiHengDamage.Value) : baseDamage[i];
        }

        // ------------------------------------------------------------------ one chamber going off (everyone)

        /// <summary>A muzzle flash, a spray of sparks and a puff of smoke out of a chamber's open top, and a flash of light.</summary>
        static class Shot
        {
            static Material flash, spark, smoke;

            internal static void Fire(Transform sword, Vector3 local, Vector3 upLocal)
            {
                var go = new GameObject("Lei Heng Shot");
                go.transform.SetPositionAndRotation(sword.TransformPoint(local), Quaternion.LookRotation(sword.TransformDirection(upLocal)));
                if (!flash) { flash = Fx.Mat("leiheng_flash"); spark = Fx.Mat("leiheng_spark"); smoke = Smoke(); }
                Burst(go.transform, "Flash", flash, 1, 0.07f, new Vector2(0.12f, 0.2f), 0f, 0f, 0f, ParticleSystemRenderMode.Billboard, Color.white);
                Burst(go.transform, "Sparks", spark, 14, 0.35f, new Vector2(0.012f, 0.02f), 5f, 10f, 22f, ParticleSystemRenderMode.Stretch, new Color(1f, 0.8f, 0.45f), gravity: 1.2f);
                Burst(go.transform, "Smoke", smoke, 5, 1.4f, new Vector2(0.06f, 0.12f), 0.4f, 1.2f, 15f, ParticleSystemRenderMode.Billboard, new Color(0.75f, 0.72f, 0.7f, 0.7f), grow: 3f, gravity: -0.05f);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point; light.color = new Color(1f, 0.65f, 0.3f); light.range = 2.5f; light.intensity = 3f; light.shadows = LightShadows.None;
                go.AddComponent<Fade>().light = light;
                Object.Destroy(go, 1.8f);
            }

            static void Burst(Transform parent, string name, Material mat, int count, float life, Vector2 size, float speedMin, float speedMax,
                              float cone, ParticleSystemRenderMode mode, Color colour, float grow = 1f, float gravity = 0f)
            {
                var g = new GameObject(name);
                g.transform.SetParent(parent, false);
                var ps = g.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.duration = 0.1f; main.loop = false; main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
                main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
                main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = colour;
                main.gravityModifier = gravity;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = count;
                var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
                var sh = ps.shape; sh.enabled = cone > 0f; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = cone; sh.radius = 0.004f;
                var col = ps.colorOverLifetime; col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
                col.color = grad;
                if (grow != 1f) { var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, grow)); }
                var r = g.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = mat; r.renderMode = mode;
                if (mode == ParticleSystemRenderMode.Stretch) { r.velocityScale = 0.03f; r.lengthScale = 2f; }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                ps.Play();
            }

            /// <summary>Smoke is grey and see-through, not glowing: an alpha-blended particle material.</summary>
            static Material Smoke()
            {
                var shader = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Sprites/Default");
                var m = new Material(shader) { name = "Lei Heng Smoke", mainTexture = Assets.LoadTexture("leiheng_smoke") };
                if (m.HasProperty("_Mode"))
                {
                    m.SetFloat("_Mode", 2f);     // fade
                    m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f);
                    m.EnableKeyword("_ALPHABLEND_ON");
                    m.SetOverrideTag("RenderType", "Transparent");
                }
                m.renderQueue = 3000;
                return m;
            }

            class Fade : MonoBehaviour
            {
                internal Light light; float t;
                void Update() { t += Time.deltaTime; if (light) light.intensity = Mathf.Max(0f, 3f * (1f - t / 0.12f)); }
            }
        }
    }
}
