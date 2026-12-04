using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Builds SCP-018 on a clone of REPO's anti-gravity orb, which brings a round collider,
    /// the "use" key and networking. The orb's scripts and visuals are removed; SL's ball goes in.
    /// </summary>
    internal static class BallBuilder
    {
        const string BaseResourcePath = "Items/Item Orb Zero Gravity";
        public const string PrefabName = "Item SCP 018";
        public const string ModelName = "SCP-018 Model";

        static Mesh mesh;
        internal static Mesh Mesh => mesh ? mesh : (mesh = SlAssets.LoadMesh("scp018"));
        internal static readonly AudioClip[][] Bounces = new AudioClip[3][];   // low, medium, high

        public static void BuildAndRegister()
        {
            var basePrefab = Resources.Load<GameObject>(BaseResourcePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{BaseResourcePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception("The anti-gravity orb has no Item asset.");

            string[] levels = { "low", "med", "high" };
            for (int l = 0; l < 3; l++)
            {
                Bounces[l] = new AudioClip[5];
                for (int i = 0; i < 5; i++) Bounces[l][i] = SlAssets.LoadSound($"scp018_{levels[l]}{i + 1}");
            }

            var holder = new GameObject("SCPItems Prefabs 018");
            holder.SetActive(false);
            holder.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(holder);

            var ball = Object.Instantiate(basePrefab, holder.transform);
            ball.name = PrefabName;
            int layer = ball.layer;

            // Orb behaviour out (the zero-gravity part depends on the orb part, so it goes first).
            foreach (var z in ball.GetComponents<ItemOrbZeroGravity>()) Object.DestroyImmediate(z);
            foreach (var o in ball.GetComponents<ItemOrb>()) Object.DestroyImmediate(o);

            Material baseMat = null;
            foreach (var r in ball.GetComponentsInChildren<Renderer>(true))
            {
                if (!baseMat && r is MeshRenderer && r.transform.parent && r.transform.parent.name == "Top") baseMat = r.sharedMaterial;
                r.enabled = false;
            }
            foreach (var name in new[] { "sphere effect" })
            {
                var t = ball.transform.Find(name);
                if (t) Object.DestroyImmediate(t.gameObject);
            }
            foreach (var l in ball.GetComponentsInChildren<Light>(true)) l.enabled = false;

            // Collider: the orb's sphere, sized to SL's ball.
            float diameter = Mesh.bounds.size.x;
            var col = ball.GetComponentInChildren<SphereCollider>(true);
            if (col)
            {
                col.transform.localPosition = Vector3.zero;
                col.transform.localScale = Vector3.one * diameter / (col.radius * 2f);
            }
            else Plugin.Log.LogWarning("The orb has no sphere collider; SCP-018 keeps the orb's shape.");

            var model = new GameObject(ModelName) { layer = layer };
            model.transform.SetParent(ball.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = Mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial =
                SlAssets.MakeMaterial(baseMat, "SCP-018", SlAssets.LoadTexture("scp018_albedo"), SlAssets.LoadTexture("scp018_normal", linear: true));

            // No battery: it's a meme item, throw it as often as you dare.
            foreach (var bat in ball.GetComponents<ItemBattery>()) Object.DestroyImmediate(bat);
            foreach (var vis in ball.GetComponentsInChildren<BatteryVisualLogic>(true))
                if (vis) Object.DestroyImmediate(vis.transform.parent && vis.transform.parent != ball.transform ? vis.transform.parent.gameObject : vis.gameObject);

            ball.AddComponent<BallItem>();
            ball.AddComponent<BallTrail>().width = diameter * 1.1f;

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = "SCP-018";
            item.itemNameLocalized = null;
            item.description = "Super Ball. Throw it hard and every bounce is faster than the last. Hurts whatever it hits, you included.";
            item.itemType = SemiFunc.itemType.tool;
            item.itemVolume = SemiFunc.itemVolume.small;
            var value = ScriptableObject.CreateInstance<Value>();
            value.name = "Value - SCP-018";
            value.valueMin = Plugin.BallPriceMin.Value / 4f;   // the shop shows four times the stored value
            value.valueMax = Mathf.Max(Plugin.BallPriceMin.Value, Plugin.BallPriceMax.Value) / 4f;
            item.value = value;
            Object.DontDestroyOnLoad(item);
            Object.DontDestroyOnLoad(value);
            ball.GetComponent<ItemAttributes>().item = item;

            Build.OffHealthShelf(ball, "SCP-018");
            var registered = REPOLib.Modules.Items.RegisterItem(ball.GetComponent<ItemAttributes>());
            if (registered == null) throw new System.Exception("REPOLib refused to register SCP-018 (see REPOLib errors above).");
            Plugin.Log.LogInfo("Registered SCP-018.");
        }
    }
}
