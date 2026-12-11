using System.Collections.Generic;
using UnityEngine;

namespace LimbusCompanyItems
{
    /// <summary>Loot built on a clone of a vanilla valuable (value, durability, physics, audio and networking come along),
    /// with its own behaviour and looks stripped and ours put in.</summary>
    internal static class Loot
    {
        internal static readonly string[] Small = { "Valuables/02 Small/Valuable Wizard Love Potion", "Valuables/02 Small/Valuable Museum Car" };
        internal static readonly string[] Big = { "Valuables/04 Big/Valuable Manor Television", "Valuables/04 Big/Valuable Museum Boombox" };

        /// <summary>Point a shop item's icon camera at its model (its bounds in the item's own space), tipped down by `pitch`
        /// degrees so a flat thing is seen from above, near enough to fill the icon.</summary>
        internal static void FrameIcon(GameObject root, Bounds local, float pitch = 0f, float margin = 1.15f)
        {
            var icon = root.transform.Find("SemiIcon Maker");
            if (!icon) return;
            var maker = icon.GetComponent<SemiIconMaker>();
            var cam = maker && maker.iconCamera ? maker.iconCamera : icon.GetComponentInChildren<Camera>(true);
            var ct = cam ? cam.transform : icon;
            if (pitch != 0f) icon.rotation = Quaternion.AngleAxis(pitch, ct.right) * icon.rotation;
            float tanV = Mathf.Tan((cam ? cam.fieldOfView : 30f) * 0.5f * Mathf.Deg2Rad);
            float aspect = maker && maker.renderTexture ? (float)maker.renderTexture.width / maker.renderTexture.height : 1f;
            float tanH = tanV * aspect;
            var rt = root.transform;
            Vector3 f = rt.InverseTransformDirection(ct.forward), r = rt.InverseTransformDirection(ct.right), u = rt.InverseTransformDirection(ct.up);
            float dist = 0f, nearest = 0f;
            for (int i = 0; i < 8; i++)
            {
                var rel = Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                float x = Vector3.Dot(rel, r), y = Vector3.Dot(rel, u), z = Vector3.Dot(rel, f);
                dist = Mathf.Max(dist, margin * Mathf.Abs(x) / tanH - z, margin * Mathf.Abs(y) / tanV - z);
                nearest = Mathf.Max(nearest, -z);
            }
            if (cam) dist = Mathf.Max(dist, nearest + cam.nearClipPlane + 0.02f);
            Vector3 want = rt.TransformPoint(local.center - f * dist);
            icon.position += want - ct.position;
        }

        internal static GameObject Holder(string name)
        {
            var holder = new GameObject("LimbusCompanyItems Prefabs " + name);
            holder.SetActive(false);
            holder.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(holder);
            return holder;
        }

        static readonly System.Collections.Generic.HashSet<string> Keep = new System.Collections.Generic.HashSet<string> {
            "PhotonView", "PhotonTransformView", "PhotonRigidbodyView", "ValuableObject", "PhysGrabObject", "PhysGrabObjectImpactDetector",
            "RoomVolumeCheck", "PhysGrabObjectBoxCollider", "PhysGrabObjectCollider", "PhysGrabObjectMeshCollider", "NotValuableObject",
        };

        internal static GameObject CloneValuable(string[] bases, string name, out Material baseMat, out BoxCollider box)
        {
            GameObject source = null;
            foreach (var path in bases)
            {
                source = Resources.Load<GameObject>(path);
                if (source && source.GetComponent<ValuableObject>() && source.GetComponentInChildren<BoxCollider>(true)) break;
                source = null;
            }
            if (!source) throw new System.Exception("No vanilla valuable to build on (looked for " + string.Join(", ", bases) + ").");
            var go = Object.Instantiate(source, Holder(name).transform);
            go.name = name;

            // Keep only what makes it a grabbable valuable: the base's own behaviour (the TV's TrapTV, its screen
            // and timer) would otherwise still run, and make its noises, inside our item.
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb && !Keep.Contains(mb.GetType().Name)) Object.DestroyImmediate(mb);
            foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(a);
            baseMat = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!baseMat && r is MeshRenderer) baseMat = r.sharedMaterial;
                r.enabled = false;
            }
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;

            box = null;
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                if (!box && c is BoxCollider b) { box = b; continue; }
                c.enabled = false;
            }
            if (!box) throw new System.Exception($"\"{source.name}\" has no box collider to reuse.");
            // Lift the collider onto its own child of the root, so sizes and positions are in the model's space.
            if (box.gameObject == go)
            {
                var child = new GameObject("Valuable Box Collider") { layer = go.layer, tag = go.tag };
                child.transform.SetParent(go.transform, false);
                var nb = child.AddComponent<BoxCollider>();
                nb.sharedMaterial = box.sharedMaterial;
                box.enabled = false;
                box = nb;
            }
            else box.transform.SetParent(go.transform, false);
            // The kept box must be a solid collider on the item's own layer: a base whose first box is a trigger or sits
            // on another layer (the Museum Car's) left the item with nothing that hits the floor.
            Plugin.Log.LogDebug($"{name}: collider from \"{source.name}\" was on layer {LayerMask.LayerToName(box.gameObject.layer)}, trigger {box.isTrigger}; now on {LayerMask.LayerToName(go.layer)}, solid.");
            box.isTrigger = false; box.enabled = true; box.gameObject.layer = go.layer; box.gameObject.tag = go.tag;
            // REPO's grabber reads the hit collider's PhysGrabObjectCollider (the Museum Car's first box had none).
            if (!box.GetComponent<PhysGrabObjectCollider>()) box.gameObject.AddComponent<PhysGrabObjectCollider>();
            return go;
        }

        /// <summary>The potion is glass: small loot keeps its body (collider, physics) but takes the look and the knocks
        /// of a solid small valuable instead.</summary>
        internal const string SolidSmall = "Valuables/02 Small/Valuable Museum Car";
        internal static void LookLike(GameObject go, string path, ref Material baseMat)
        {
            var src = Resources.Load<GameObject>(path);
            if (!src) { Plugin.Log.LogWarning($"{go.name}: no \"{path}\" to borrow a look from."); return; }
            foreach (var r in src.GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterial && r.sharedMaterial.renderQueue < 2500) { baseMat = r.sharedMaterial; break; }
            var from = src.GetComponent<ValuableObject>(); var to = go.GetComponent<ValuableObject>();
            if (from && to && from.audioPreset) to.audioPreset = from.audioPreset;
        }

        internal static void FitBox(BoxCollider box, Bounds b)
        {
            var t = box.transform;
            t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
            box.center = b.center;
            box.size = b.size;
        }

        /// <summary>Another box like the first (for a shape one box can't follow).</summary>
        internal static BoxCollider AddBox(BoxCollider like, Bounds b)
        {
            var copy = Object.Instantiate(like.gameObject, like.transform.parent, false);
            copy.name = like.gameObject.name + " (extra)";
            var c = copy.GetComponent<BoxCollider>();
            FitBox(c, b);
            return c;
        }

        internal static void SetValue(GameObject go, ValuableVolume.Type volume, int min, int max, string label)
        {
            var vo = go.GetComponent<ValuableObject>();
            vo.volumeType = volume;
            var value = ScriptableObject.CreateInstance<Value>();
            value.name = "Value - " + label;
            value.valueMin = min;
            value.valueMax = Mathf.Max(min, max);
            Object.DontDestroyOnLoad(value);
            vo.valuePreset = value;
            // CJ: our loot shows its name while held, like REPO's items do (those with a key prompt show that instead)
            if (!go.GetComponent<NameTag>()) go.AddComponent<NameTag>().Label = label;
        }

        static Dictionary<string, Object> presets;

        /// <summary>Weight, toughness and impact sounds from the game's own presets, by name: mass "Light" .. "Medium" ..
        /// "Heavy" .. "Very Heavy"; durability "Weak" .. "Default" .. "Strong+"; null keeps the base valuable's.</summary>
        internal static void Feel(GameObject go, string mass, string durability, string sound)
        {
            var v = go.GetComponent<ValuableObject>();
            if (!v) return;
            if (presets == null)
            {
                presets = new Dictionary<string, Object>();
                Resources.LoadAll<GameObject>("Valuables");
                foreach (var o in Resources.FindObjectsOfTypeAll<PhysAttribute>()) presets["PhysAttribute " + o.name.Replace("PhysAttribute ", "")] = o;
                foreach (var o in Resources.FindObjectsOfTypeAll<Durability>()) presets["Durability " + o.name.Replace("Durability ", "").Trim()] = o;
                foreach (var o in Resources.FindObjectsOfTypeAll<PhysAudio>()) presets["PhysAudio " + o.name.Replace("PhysAudio - ", "")] = o;
            }
            T Find<T>(string key) where T : Object
            {
                if (presets.TryGetValue(key, out var o) && o is T t) return t;
                Plugin.Log.LogWarning($"{go.name}: no vanilla preset \"{key}\" (kept the base valuable's).");
                return null;
            }
            if (mass != null) { var m = Find<PhysAttribute>("PhysAttribute " + mass); if (m) v.physAttributePreset = m; }
            if (durability != null) { var d = Find<Durability>("Durability " + durability); if (d) v.durabilityPreset = d; }
            if (sound != null) { var a = Find<PhysAudio>("PhysAudio " + sound); if (a) v.audioPreset = a; }
        }

        /// <summary>An exact weight, for one between the game's presets (REPO: about 7 and up can't be lifted alone).</summary>
        internal static void Mass(GameObject go, float mass)
        {
            var v = go.GetComponent<ValuableObject>();
            if (!v) return;
            var a = ScriptableObject.CreateInstance<PhysAttribute>();
            a.name = "PhysAttribute " + go.name; a.mass = mass;
            Object.DontDestroyOnLoad(a);
            v.physAttributePreset = a;
        }

        internal static PrefabRef Register(GameObject loot, bool inLevels)
        {
            // nothing of ours may slip through the floor: no paper-thin boxes, and continuous collision checks
            foreach (var b in loot.GetComponentsInChildren<BoxCollider>(true))
                if (b.enabled && !b.isTrigger) b.size = Vector3.Max(b.size, Vector3.one * 0.04f);
            var rb = loot.GetComponent<Rigidbody>();
            if (rb) rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var r = inLevels ? REPOLib.Modules.Valuables.RegisterValuable(loot)
                             : REPOLib.Modules.NetworkPrefabs.RegisterNetworkPrefab("Valuables/" + loot.name, loot);
            if (r == null) throw new System.Exception($"REPOLib refused to register {loot.name}.");
            Plugin.Log.LogInfo("Registered " + loot.name + (inLevels ? " (level loot)." : " (spawned only)."));
            return r;
        }

        /// <summary>Every frame while held: each holder's grip aims to keep it standing upright, its front toward them,
        /// however they look up or down (as REPO's guns hold their aim). Turning it by hand still works.</summary>
        internal static void HoldUpright(PhysGrabObject pgo, float torque = 6f, float massWhileHeld = -1f)
        {
            if (!pgo || !pgo.grabbed) return;
            bool turning = false;
            foreach (var g in pgo.playerGrabbing)
            {
                if (!g || !g.playerAvatar || !g.playerAvatar.localCamera) continue;
                if (g.isRotating) { turning = true; continue; }
                var cam = g.playerAvatar.localCamera.GetOverrideTransform();
                if (!cam) continue;
                Vector3 f = cam.forward; f.y = 0f;
                if (f.sqrMagnitude < 0.001f) f = cam.up;
                f.y = 0f; f = -f.normalized;
                // the grip's target is in the holder's camera space, after their own turning of it
                var back = Quaternion.Inverse(g.physRotation);
                g.cameraRelativeGrabbedForward = back * cam.InverseTransformDirection(f);
                g.cameraRelativeGrabbedUp = back * cam.InverseTransformDirection(Vector3.up);
            }
            pgo.OverrideTorqueStrength(turning ? 2f : torque);
            pgo.OverrideAngularDrag(20f);
            if (massWhileHeld > 0f) pgo.OverrideMass(massWhileHeld);
        }
    }

    /// <summary>While our own player holds it, the item text box shows its name, as REPO does for its items.</summary>
    internal class NameTag : MonoBehaviour
    {
        internal string Label;
        PhysGrabObject grab;
        bool ownPrompt;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            // these show their own name or prompt with their key
            ownPrompt = GetComponent<PinkShoes>() || GetComponent<ChanceAndChoice>() || GetComponent<SurgeryStall>();
        }

        void Update()
        {
            if (ownPrompt || !grab || !grab.grabbedLocal || string.IsNullOrEmpty(Label) || !ItemInfoUI.instance || Tell.ShowingNow != null) return;
            ItemInfoUI.instance.ItemInfoText(null, Label);
        }
    }
}
