using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Builds SCP-268 on a clone of REPO's small health pack, which brings grabbing, the inventory slot,
    /// the "use" key (ItemToggle) and networking. Its healing script is removed and its model hidden.
    /// </summary>
    internal static class CapBuilder
    {
        const string BaseResourcePath = "Items/Item Health Pack Small";
        public const string PrefabName = "Item SCP 268";
        public const string ModelName = "SCP-268 Model";
        /// <summary>REPO heads are big (the head top is about 0.51 m across): the cap is 0.55 m wide.</summary>
        public const float Width = 0.55f;
        internal static float Scale => Width / Mathf.Max(0.01f, CapModel.Mesh.bounds.size.x);

        public static void BuildAndRegister()
        {
            var basePrefab = Resources.Load<GameObject>(BaseResourcePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{BaseResourcePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception("The small health pack has no Item asset.");

            var holder = new GameObject("SCPItems Prefabs");
            holder.SetActive(false);
            holder.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(holder);

            var cap = Object.Instantiate(basePrefab, holder.transform);
            cap.name = PrefabName;
            int layer = cap.layer;

            var heal = cap.GetComponent<ItemHealthPack>();
            Material baseMat = null;
            if (heal)
            {
                if (heal.mesh) baseMat = heal.mesh.sharedMaterial;
                if (heal.propLight && heal.propLight.lightComponent) heal.propLight.lightComponent.enabled = false;
                Object.DestroyImmediate(heal);
            }
            foreach (var r in cap.GetComponentsInChildren<Renderer>(true))
            {
                if (!baseMat && r is MeshRenderer) baseMat = r.sharedMaterial;
                r.enabled = false;                                       // hide the health pack, keep its objects
            }
            foreach (var l in cap.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var p in cap.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = p.main; main.playOnAwake = false;
            }

            var mat = CapModel.MakeMaterial(baseMat);
            CapItem.HeadMaterial = mat;

            // The prefab's origin is on the floor: the cap's base sits there.
            float k = Scale;
            var b = CapModel.Mesh.bounds;
            var model = new GameObject(ModelName) { layer = layer };
            model.transform.SetParent(cap.transform, false);
            model.transform.localPosition = new Vector3(-b.center.x * k, -b.min.y * k, -b.center.z * k);
            model.transform.localScale = Vector3.one * k;

            // Grab box: the health pack's single scaled BoxCollider, resized to the cap.
            var box = cap.transform.Find("Semi Box Collider");
            if (box)
            {
                box.localPosition = new Vector3(0f, b.size.y * k * 0.5f, 0f);
                box.localScale = new Vector3(b.size.x * k * 0.95f, b.size.y * k, b.size.z * k * 0.9f);
            }
            else Plugin.Log.LogWarning("Health pack has no \"Semi Box Collider\"; the cap keeps the health pack's grab box.");
            Build.FrameIcon(cap, new Bounds(new Vector3(0f, b.size.y * k * 0.5f, 0f), b.size * k));
            model.AddComponent<MeshFilter>().sharedMesh = CapModel.Mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial = mat;

            // One bar per wear, so the bars show how many wears are left (the duck's own bar count didn't match).
            BatteryGraft.Add(cap, b.size.y * k, "SCP-268", bars: Mathf.Clamp(Plugin.CapWearsPerCharge.Value, 1, 20));
            cap.AddComponent<CapItem>();

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = "SCP-268";
            item.itemNameLocalized = null;
            item.description = "Cap of Neglect. Put it on and monsters stop noticing you. Talking or touching one breaks it.";
            item.itemType = SemiFunc.itemType.tool;
            item.itemVolume = SemiFunc.itemVolume.medium;   // too big for the small shelves now
            var value = ScriptableObject.CreateInstance<Value>();
            value.name = "Value - SCP-268";
            value.valueMin = Plugin.CapPriceMin.Value / 4f;   // the shop shows four times the stored value
            value.valueMax = Mathf.Max(Plugin.CapPriceMin.Value, Plugin.CapPriceMax.Value) / 4f;
            item.value = value;
            Object.DontDestroyOnLoad(item);
            Object.DontDestroyOnLoad(value);
            cap.GetComponent<ItemAttributes>().item = item;

            Build.OffHealthShelf(cap, "SCP-268");
            Build.DropSound(cap, "SCP-268");
            var registered = REPOLib.Modules.Items.RegisterItem(cap.GetComponent<ItemAttributes>());
            if (registered == null) throw new System.Exception("REPOLib refused to register SCP-268 (see REPOLib errors above).");
            Plugin.Log.LogInfo("Registered SCP-268.");
        }
    }
}
