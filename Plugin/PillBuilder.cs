using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Builds SCP-500 on a clone of REPO's small health pack (a pill is the same flow as a
    /// health pack: hold it, press use, it's gone). Its healing script is removed and SL's pill goes in.
    /// </summary>
    internal static class PillBuilder
    {
        const string BaseResourcePath = "Items/Item Health Pack Small";
        public const string PrefabName = "Item SCP 500";

        static Mesh mesh;
        internal static Mesh Mesh => mesh ? mesh : (mesh = SlAssets.LoadMesh("scp500"));
        static AudioClip use;
        internal static AudioClip UseSound => use ? use : (use = SlAssets.LoadSound("scp500_use"));

        public static void BuildAndRegister()
        {
            var basePrefab = Resources.Load<GameObject>(BaseResourcePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{BaseResourcePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception("The small health pack has no Item asset.");

            var holder = new GameObject("SCPItems Prefabs 500");
            holder.SetActive(false);
            holder.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(holder);

            var pill = Object.Instantiate(basePrefab, holder.transform);
            pill.name = PrefabName;
            int layer = pill.layer;

            var heal = pill.GetComponent<ItemHealthPack>();
            Material baseMat = null;
            if (heal)
            {
                if (heal.mesh) baseMat = heal.mesh.sharedMaterial;
                if (heal.propLight && heal.propLight.lightComponent) heal.propLight.lightComponent.enabled = false;
                Object.DestroyImmediate(heal);
            }
            foreach (var r in pill.GetComponentsInChildren<Renderer>(true))
            {
                if (!baseMat && r is MeshRenderer) baseMat = r.sharedMaterial;
                r.enabled = false;
            }
            foreach (var l in pill.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var p in pill.GetComponentsInChildren<ParticleSystem>(true)) { var main = p.main; main.playOnAwake = false; }

            // The pill lies on the prefab's origin (the floor).
            var b = Mesh.bounds;
            var model = new GameObject("SCP-500 Model") { layer = layer };
            model.transform.SetParent(pill.transform, false);
            model.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            model.AddComponent<MeshFilter>().sharedMesh = Mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial =
                SlAssets.MakeMaterial(baseMat, "SCP-500", SlAssets.LoadTexture("scp500_albedo"), SlAssets.LoadTexture("scp500_normal", linear: true));

            var box = pill.transform.Find("Semi Box Collider");
            if (box)
            {
                box.localPosition = new Vector3(0f, b.size.y * 0.5f, 0f);
                box.localScale = new Vector3(b.size.x, b.size.y, b.size.z);
            }
            Build.FrameIcon(pill, new Bounds(new Vector3(0f, b.size.y * 0.5f, 0f), b.size));

            pill.AddComponent<PillItem>();

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = "SCP-500";
            item.itemNameLocalized = null;
            item.description = "Panacea. One pill: full health, and whatever was ailing you is gone.";
            item.itemType = SemiFunc.itemType.healthPack;
            var value = ScriptableObject.CreateInstance<Value>();
            value.name = "Value - SCP-500";
            value.valueMin = Plugin.PillPriceMin.Value / 4f;   // the shop shows four times the stored value
            value.valueMax = Mathf.Max(Plugin.PillPriceMin.Value, Plugin.PillPriceMax.Value) / 4f;
            item.value = value;
            Object.DontDestroyOnLoad(item);
            Object.DontDestroyOnLoad(value);
            pill.GetComponent<ItemAttributes>().item = item;

            // Panacea stays on the health packs' shelf: it is one.
            Build.DropSound(pill, "SCP-500");
            var registered = REPOLib.Modules.Items.RegisterItem(pill.GetComponent<ItemAttributes>());
            if (registered == null) throw new System.Exception("REPOLib refused to register SCP-500 (see REPOLib errors above).");
            Plugin.Log.LogInfo("Registered SCP-500.");
        }
    }
}
