using System.Collections.Generic;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Shared building blocks for the items added after the first five: a shop item cloned from a vanilla one,
    /// or a piece of loot cloned from a vanilla valuable, either way with its own looks swapped in.
    /// A "part" is an embedded model: &lt;part&gt;.mesh and &lt;part&gt;_albedo.png, plus &lt;part&gt;_normal.png if there is one.
    /// Parts of one model share one origin (base on the floor), as the packing tools write them.
    /// </summary>
    internal static class Build
    {
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        /// <summary>A REPO item material (the first one met while building), for things that aren't items.</summary>
        internal static Material ItemMaterial;

        internal static Mesh Mesh(string part)
        {
            if (!meshes.TryGetValue(part, out var m) || !m) meshes[part] = m = SlAssets.LoadMesh(part);
            return m;
        }

        internal static Bounds Bounds(string[] parts)
        {
            var b = Mesh(parts[0]).bounds;
            for (int i = 1; i < parts.Length; i++) b.Encapsulate(Mesh(parts[i]).bounds);
            return b;
        }

        /// <summary>"Name [E]": the game's own label for a thing you can use, with whatever key the player has bound.</summary>
        internal static string UseTag(string name) => name + " <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        static bool Has(string asset) => typeof(Build).Assembly.GetManifestResourceInfo("SCPItems." + asset) != null;

        internal static Material Material(Material baseMat, string part)
        {
            bool palette = !Has(part + "_normal.png");   // the made-from-primitives props: flat colours, keep them crisp
            var albedo = palette ? SlAssets.LoadPalette(part + "_albedo") : SlAssets.LoadTexture(part + "_albedo");
            var normal = palette ? null : SlAssets.LoadTexture(part + "_normal", linear: true);
            return SlAssets.MakeMaterial(baseMat, part, albedo, normal);
        }

        /// <summary>Cloth, fur, stoneware: no shine and no mirror-like reflections.</summary>
        internal static void Matte(GameObject go, float smoothness = 0.08f)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = r.sharedMaterial; if (!m) continue;
                foreach (var k in new[] { "_Smoothness", "_Glossiness" }) if (m.HasProperty(k)) m.SetFloat(k, smoothness);
                foreach (var k in new[] { "_GlossyReflections", "_SpecularHighlights" }) if (m.HasProperty(k)) m.SetFloat(k, 0f);
                m.EnableKeyword("_GLOSSYREFLECTIONS_OFF"); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
        }

        /// <summary>
        /// Place the inventory icon's camera so the whole item fits in the picture with a little room round it. Uses the
        /// camera's own angle and field of view; pitch tips it to look further down (for flat things like a book).
        /// local: the item's bounds in its own space.
        /// </summary>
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

        /// <summary>The model, as a child named "SL Model" whose base sits on the parent's origin (or centred, if asked).</summary>
        internal static GameObject Model(Transform parent, Material baseMat, string[] parts, bool centred = false, float scale = 1f)
        {
            var b = Bounds(parts);
            var root = new GameObject("SL Model") { layer = parent.gameObject.layer };
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;
            root.transform.localPosition = new Vector3(-b.center.x, centred ? -b.center.y : -b.min.y, -b.center.z) * scale;
            foreach (var part in parts)
            {
                var m = new GameObject(part) { layer = parent.gameObject.layer };
                m.transform.SetParent(root.transform, false);
                m.AddComponent<MeshFilter>().sharedMesh = Mesh(part);
                m.AddComponent<MeshRenderer>().sharedMaterial = Material(baseMat, part);
            }
            return root;
        }

        internal static GameObject Holder(string name)
        {
            var holder = new GameObject("SCPItems Prefabs " + name);
            holder.SetActive(false);
            holder.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(holder);
            return holder;
        }

        /// <summary>
        /// A shop item on a vanilla base (by default the small health pack: hold it, press use). The base's own behaviour
        /// (components whose type names are given) is removed, its looks are hidden, and the parts go in.
        /// With no parts, the base keeps its own looks and behaviour (only renamed and re-priced).
        /// Not registered yet: add the behaviour, then call <see cref="Register"/>.
        /// </summary>
        internal static GameObject ShopItem(string prefabName, string displayName, string description, SemiFunc.itemType type,
            int priceMin, int priceMax, string[] parts, string basePath = "Items/Item Health Pack Small", float scale = 1f,
            params string[] strip)
        {
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{basePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");

            var go = Object.Instantiate(basePrefab, Holder(prefabName).transform);
            go.name = prefabName;

            if (parts != null)
            {
                Material baseMat = null;
                var heal = go.GetComponent<ItemHealthPack>();
                if (heal)
                {
                    if (heal.mesh) baseMat = heal.mesh.sharedMaterial;
                    if (heal.propLight && heal.propLight.lightComponent) heal.propLight.lightComponent.enabled = false;
                    Object.DestroyImmediate(heal);
                }
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb && System.Array.IndexOf(strip, mb.GetType().Name) >= 0) Object.DestroyImmediate(mb);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (!baseMat && r is MeshRenderer) baseMat = r.sharedMaterial;
                    r.enabled = false;
                }
                foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
                foreach (var p in go.GetComponentsInChildren<ParticleSystem>(true)) { var main = p.main; main.playOnAwake = false; }

                if (!ItemMaterial) ItemMaterial = baseMat;
                Model(go.transform, baseMat, parts, scale: scale);
                var b = Bounds(parts);
                Vector3 size = b.size * scale;
                var box = go.transform.Find("Semi Box Collider");
                if (box)
                {
                    box.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
                    box.localRotation = Quaternion.identity;
                    box.localScale = Vector3.Max(size, Vector3.one * 0.05f);
                }
                FrameIcon(go, new Bounds(new Vector3(0f, size.y * 0.5f, 0f), size));
            }

            var item = Object.Instantiate(baseItem);
            item.name = prefabName;
            item.itemName = displayName;
            item.itemNameLocalized = null;
            item.description = description;
            item.itemType = type;
            var value = ScriptableObject.CreateInstance<Value>();
            value.name = "Value - " + displayName;
            value.valueMin = priceMin / 4f;   // the shop shows four times the stored value
            value.valueMax = Mathf.Max(priceMin, priceMax) / 4f;
            item.value = value;
            Object.DontDestroyOnLoad(item);
            Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            return go;
        }

        /// <summary>
        /// Shelve a shop item in a bigger slot than the health pack it is built on (and the truck slot to match). Slots are
        /// fixed boxes anchored at their centre: REPO's "large" one is a 0.94 m cube. The item's slot point is raised half
        /// the slot's height above its base, so it stands on the slot floor instead of sticking through the shelf above.
        /// </summary>
        internal static void ShopSlot(GameObject go, SemiFunc.itemVolume slot, float slotHeight = 0.94f)
        {
            var item = go.GetComponent<ItemAttributes>().item;
            item.itemVolume = slot;
            var volume = go.GetComponentInChildren<ItemVolume>(true);
            if (volume)
            {
                volume.itemVolume = slot;
                volume.transform.localPosition = new Vector3(0f, slotHeight * 0.5f - 0.02f, 0f);
            }
        }

        /// <summary>
        /// Keep off the health packs' shelf. Items built on the small health pack inherit its "healthPack" slot, so they
        /// crowded the real health packs out of the shop. Each goes to a small or medium slot instead, by its size.
        /// </summary>
        internal static void OffHealthShelf(GameObject go, string label)
        {
            var item = go.GetComponent<ItemAttributes>()?.item;
            if (!item || item.itemVolume != SemiFunc.itemVolume.healthPack) return;
            var size = LocalSize(go);
            var slot = Mathf.Max(size.x, size.z) <= 0.25f && size.y <= 0.3f ? SemiFunc.itemVolume.small : SemiFunc.itemVolume.medium;
            item.itemVolume = slot;
            var volume = go.GetComponentInChildren<ItemVolume>(true);
            if (volume) volume.itemVolume = slot;
            Plugin.Log.LogInfo($"{label}: shelved in a {slot} slot ({size.x:0.00} x {size.y:0.00} x {size.z:0.00} m).");
        }

        /// <summary>The size of everything the item shows, in its own space (works on inactive prefabs).</summary>
        static Vector3 LocalSize(GameObject go)
        {
            var root = go.transform.worldToLocalMatrix;
            bool any = false; var b = new Bounds();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                var m = root * r.transform.localToWorldMatrix; var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(c, Vector3.zero); any = true; } else b.Encapsulate(c);
                }
            }
            return any ? b.size : Vector3.one * 0.2f;
        }

        internal static void Register(GameObject shopItem, string label)
        {
            OffHealthShelf(shopItem, label);
            DropSound(shopItem, label);
            Shelve(shopItem, label);
        }

        /// <summary>Hand a finished shop item to the game, at the price set for it; one that's turned off is never stocked.</summary>
        internal static void Shelve(GameObject shopItem, string label)
        {
            var attributes = shopItem.GetComponent<ItemAttributes>();
            var item = attributes.item;
            if (item.maxAmountInShop > 0)
            {
                int min = UnityEngine.Mathf.RoundToInt(item.value.valueMin * 4f), max = UnityEngine.Mathf.RoundToInt(item.value.valueMax * 4f);   // the shop shows four times the stored value
                Settings.Price(label, ref min, ref max);
                item.value.valueMin = min / 4f;
                item.value.valueMax = UnityEngine.Mathf.Max(min, max) / 4f;
            }
            if (Settings.Off(label)) item.maxAmountInShop = 0;
            if (REPOLib.Modules.Items.RegisterItem(attributes) == null) throw new System.Exception($"REPOLib refused to register {label} (see REPOLib errors above).");
            Plugin.Log.LogInfo("Registered " + label + (item.maxAmountInShop > 0 ? "." : " (not sold)."));
        }

        /// <summary>This mod's loot, in levels or not (the machines aside).</summary>
        internal static readonly List<PrefabRef> OwnLoot = new List<PrefabRef>();
        static readonly string[] MachineNames = { "SCP-914", "SCP-294", "SCP-1162", "SCP-142", "SCP-261" };
        static class Machines { internal static bool Contains(string n) { foreach (var m in MachineNames) if (n.Contains(m)) return true; return false; } }

        internal static readonly string[] SmallLoot = { "Valuables/02 Small/Valuable Wizard Love Potion" };
        internal static readonly string[] MediumLoot = { "Valuables/03 Medium/Valuable Manor Trophy", "Valuables/03 Medium/Valuable Manor Kettle" };
        internal static readonly string[] BigLoot = { "Valuables/04 Big/Valuable Manor Television", "Valuables/04 Big/Valuable Museum Boombox" };

        /// <summary>A menu is up (pause, settings, a pop-up): screen overlays stay out of its way. Closed pages are destroyed, so a
        /// destroyed page reads as none.</summary>
        internal static bool MenuOpen => MenuManager.instance && MenuManager.instance.currentMenuPage;

        static Dictionary<string, Object> presets;

        /// <summary>One of the game's own presets by name; "A|B" takes B if there's no A.</summary>
        static T Preset<T>(string type, string names, string who) where T : Object
        {
            if (presets == null)
            {
                presets = new Dictionary<string, Object>();
                Resources.LoadAll<GameObject>("Valuables"); Resources.LoadAll<GameObject>("Items");   // brings every preset the vanilla loot and items use into memory
                foreach (var o in Resources.FindObjectsOfTypeAll<PhysAttribute>()) presets["PhysAttribute " + o.name.Replace("PhysAttribute ", "")] = o;
                foreach (var o in Resources.FindObjectsOfTypeAll<Durability>()) presets["Durability " + o.name.Replace("Durability ", "").Trim()] = o;
                foreach (var o in Resources.FindObjectsOfTypeAll<PhysAudio>()) presets["PhysAudio " + o.name.Replace("PhysAudio - ", "")] = o;
            }
            foreach (var n in names.Split('|'))
                if (presets.TryGetValue(type + " " + n, out var o) && o is T t) return t;
            Plugin.Log.LogWarning($"{who}: no vanilla preset \"{type} {names}\" (kept its base's).");
            return null;
        }

        // What the shop items sound like when they hit something. Built on the health pack, they'd all clank like a metal box.
        static readonly Dictionary<string, string> ItemSounds = new Dictionary<string, string>
        {
            ["SCP-207"] = "Glass Small", ["SCP-500"] = "Pill bottle|Plastic Medium", ["SCP-268"] = "Leather Medium", ["SCP-1853"] = "Glass Small",
            ["SCP-261 Soda"] = "Metal Hollow Small", ["SCP-261 Crisps"] = "Paper|Cardboard", ["SCP-261 Onigiri"] = "Leather Medium",
            ["SCP-403"] = "Metal Hollow Small", ["SCP-662"] = "Metal Hollow Small", ["SCP-768"] = "Metal Hollow Small",
            ["SCP-244-B"] = "Ceramic Medium", ["SCP-178"] = "Cardboard", ["SCP-1499"] = "Leather Medium", ["SCP-1025"] = "Paper|Cardboard",
            ["SCP-294 cup"] = "Cardboard", ["SCP-714"] = "Ceramic Small", ["Jailbird"] = "Metal Hollow Medium", ["SCP-1509"] = "Metal Hollow Medium",
        };

        internal static void DropSound(GameObject go, string label)
        {
            var nv = go.GetComponent<NotValuableObject>();
            if (!nv || !ItemSounds.TryGetValue(label, out var sound)) return;
            var a = Preset<PhysAudio>("PhysAudio", sound, label);
            if (a) nv.audioPreset = a;
        }

        static GameObject healthPack;
        /// <summary>Every game: the small health pack's own burst, ring and sound, for things eaten or drunk. good: false plays its "no" burst.</summary>
        internal static void HealFx(Vector3 at, bool good = true)
        {
            if (!healthPack) healthPack = Resources.Load<GameObject>("Items/Item Health Pack Small");
            var heal = healthPack ? healthPack.GetComponent<ItemHealthPack>() : null;
            if (!heal) return;
            var root = new GameObject("SCPItems Heal FX");
            root.transform.position = at;
            foreach (var p in good ? heal.particles : heal.rejectParticles)
            {
                if (!p) continue;
                var c = Object.Instantiate(p, root.transform);
                c.transform.localPosition = Vector3.zero; c.transform.localRotation = p.transform.localRotation;
                c.Play(true);
            }
            Object.Destroy(root, 4f);
            (good ? heal.soundUse : heal.soundReject)?.Play(at);
            if (GameDirector.instance) GameDirector.instance.CameraImpact.ShakeDistance(good ? 5f : 3f, 1f, 6f, at, 0.2f);
        }

        /// <summary>
        /// Weigh, toughen and voice a piece of loot with the game's own presets, by name (as the vanilla valuables use them):
        /// mass "Light" 0.5 .. "Medium" 1 .. "Heavy" 4 .. "Very Heavy" 8; durability "Weak" .. "Default" .. "Strong+";
        /// sound e.g. "Glass Small", "Metal Hollow Big". Null keeps what the base valuable had.
        /// </summary>
        internal static void Feel(GameObject go, string mass, string durability, string sound)
        {
            var v = go.GetComponent<ValuableObject>();
            if (!v) return;
            if (mass != null) { var m = Preset<PhysAttribute>("PhysAttribute", mass, go.name); if (m) v.physAttributePreset = m; }
            if (durability != null) { var d = Preset<Durability>("Durability", durability, go.name); if (d) v.durabilityPreset = d; }
            if (sound != null) { var a = Preset<PhysAudio>("PhysAudio", sound, go.name); if (a) v.audioPreset = a; }
        }

        /// <summary>The grab box of the loot built last (for adding more boxes shaped like it).</summary>
        internal static BoxCollider LastBox;

        /// <summary>A piece of loot on a vanilla valuable, with the parts as its looks and a grab box around them.</summary>
        internal static GameObject Loot(string name, string[] bases, string[] parts, ValuableVolume.Type volume, int valueMin, int valueMax,
            float boxGrow = 1.1f, float scale = 1f)
        {
            var go = CandyValuables.CloneValuable(bases, name, Holder(name).transform, out var baseMat, out var box);
            LastBox = box;
            if (go.transform.localScale != Vector3.one) Plugin.Log.LogWarning($"{name}: its base valuable is scaled {go.transform.localScale} (the model will be too).");
            Model(go.transform, baseMat, parts, scale: scale);
            var b = Bounds(parts);
            var fit = new Bounds(new Vector3(0f, b.size.y * scale * 0.5f, 0f), Vector3.Max(b.size * scale * boxGrow, Vector3.one * 0.06f));
            CandyValuables.FitBox(box, fit, 1f);
            CandyValuables.SetValue(go, volume, valueMin, valueMax, name);
            return go;
        }

        /// <summary>Loot that levels place (in every level's generic pool), or spawn-only if not.</summary>
        internal static PrefabRef RegisterLoot(GameObject loot, bool inLevels)
        {
            inLevels &= !Settings.Off(loot.name);
            if (inLevels) LootSpot.AddTo(loot);
            var r = inLevels ? REPOLib.Modules.Valuables.RegisterValuable(loot)
                             : REPOLib.Modules.NetworkPrefabs.RegisterNetworkPrefab("Valuables/" + loot.name, loot);
            if (r == null) throw new System.Exception($"REPOLib refused to register {loot.name}.");
            if (!loot.name.Contains("Slice") && !Machines.Contains(loot.name)) OwnLoot.Add(r);
            Plugin.Log.LogInfo("Registered " + loot.name + (inLevels ? " (level loot)." : " (spawned only)."));
            return r;
        }

        /// <summary>Spawn a registered prefab: networked in multiplayer, plain in singleplayer.</summary>
        internal static GameObject Spawn(PrefabRef prefab, Vector3 at, Quaternion rot) =>
            REPOLib.Modules.Valuables.SpawnValuable(prefab, at, rot);
    }
}
