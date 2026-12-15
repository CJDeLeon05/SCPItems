using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Builds SCP-207 on a clone of REPO's small health pack (a drink is the same flow as a
    /// health pack: hold it, press use). Its healing script is removed and SL's bottle goes in.
    /// </summary>
    internal static class ColaBuilder
    {
        const string BaseResourcePath = "Items/Item Health Pack Small";
        public const string PrefabName = "Item SCP 207";

        static Mesh mesh;
        internal static Mesh Mesh => mesh ? mesh : (mesh = SlAssets.LoadMesh("scp207"));
        static AudioClip drink;
        internal static AudioClip DrinkSound => drink ? drink : (drink = SlAssets.LoadSound("scp207_use"));

        public static void BuildAndRegister()
        {
            var basePrefab = Resources.Load<GameObject>(BaseResourcePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{BaseResourcePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception("The small health pack has no Item asset.");

            var holder = new GameObject("SCPItems Prefabs 207");
            holder.SetActive(false);
            holder.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(holder);

            var cola = Object.Instantiate(basePrefab, holder.transform);
            cola.name = PrefabName;
            int layer = cola.layer;

            var heal = cola.GetComponent<ItemHealthPack>();
            Material baseMat = null;
            if (heal)
            {
                if (heal.mesh) baseMat = heal.mesh.sharedMaterial;
                if (heal.propLight && heal.propLight.lightComponent) heal.propLight.lightComponent.enabled = false;
                Object.DestroyImmediate(heal);
            }
            foreach (var r in cola.GetComponentsInChildren<Renderer>(true))
            {
                if (!baseMat && r is MeshRenderer) baseMat = r.sharedMaterial;
                r.enabled = false;
            }
            foreach (var l in cola.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var p in cola.GetComponentsInChildren<ParticleSystem>(true)) { var main = p.main; main.playOnAwake = false; }

            // The bottle stands on the prefab's origin (the floor).
            var b = Mesh.bounds;
            var model = new GameObject("SCP-207 Model") { layer = layer };
            model.transform.SetParent(cola.transform, false);
            model.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            model.AddComponent<MeshFilter>().sharedMesh = Mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial =
                SlAssets.MakeMaterial(baseMat, "SCP-207", SlAssets.LoadTexture("scp207_albedo"), SlAssets.LoadTexture("scp207_normal", linear: true));

            var box = cola.transform.Find("Semi Box Collider");
            if (box)
            {
                box.localPosition = new Vector3(0f, b.size.y * 0.5f, 0f);
                box.localScale = new Vector3(b.size.x * 0.9f, b.size.y, b.size.z * 0.9f);
            }
            Build.FrameIcon(cola, new Bounds(new Vector3(0f, b.size.y * 0.5f, 0f), b.size));

            // Uses left, shown as REPO's battery bars that can't be recharged: one bar per drink.
            BatteryGraft.Add(cola, b.size.y, "SCP-207", bars: Mathf.Clamp(Plugin.ColaDrinksPerBottle.Value, 1, 10), chargeable: false);
            cola.AddComponent<ColaItem>();

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = "SCP-207";
            item.itemNameLocalized = null;
            item.description = "Cola. Faster legs, endless stamina, and it eats away at your health. Stacks. Several drinks per bottle.";
            item.itemType = SemiFunc.itemType.healthPack;   // a drink, shelved with the other drinks and pills
            var value = ScriptableObject.CreateInstance<Value>();
            value.name = "Value - SCP-207";
            value.valueMin = Plugin.ColaPriceMin.Value / 4f;   // the shop shows four times the stored value
            value.valueMax = Mathf.Max(Plugin.ColaPriceMin.Value, Plugin.ColaPriceMax.Value) / 4f;
            item.value = value;
            Object.DontDestroyOnLoad(item);
            Object.DontDestroyOnLoad(value);
            cola.GetComponent<ItemAttributes>().item = item;

            Build.OffHealthShelf(cola, "SCP-207");
            Build.DropSound(cola, "SCP-207");
            var registered = REPOLib.Modules.Items.RegisterItem(cola.GetComponent<ItemAttributes>());
            if (registered == null) throw new System.Exception("REPOLib refused to register SCP-207 (see REPOLib errors above).");
            Plugin.Log.LogInfo("Registered SCP-207.");
        }
    }
}
