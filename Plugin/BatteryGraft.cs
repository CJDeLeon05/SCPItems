using UnityEngine;

namespace SCPItems
{
    internal static class BatteryGraft
    {
        /// <summary>
        /// Adds REPO's own battery, grafted from the Rubber Duck: its bar display child plus an ItemBattery set up
        /// like the duck's. bars = 0 keeps the duck's bar count; chargeable = false makes the bars a count of uses.
        /// </summary>
        internal static ItemBattery Add(GameObject cap, float capHeight, string label, int bars = 0, bool chargeable = true)
        {
            var duck = Resources.Load<GameObject>("Items/Item Rubber Duck");
            var duckBattery = duck ? duck.GetComponent<ItemBattery>() : null;
            var duckVisual = duck ? duck.transform.Find("Item Battery (1)") : null;
            if (!duckBattery || !duckVisual)
            {
                Plugin.Log.LogWarning($"Couldn't borrow the Rubber Duck's battery; {label} will have no battery.");
                return null;
            }
            var visual = Object.Instantiate(duckVisual.gameObject, cap.transform, false);
            visual.name = duckVisual.name;

            var battery = cap.AddComponent<ItemBattery>();
            foreach (var f in typeof(ItemBattery).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
            {
                if (f.IsLiteral || f.IsInitOnly) continue;
                object v = f.GetValue(duckBattery);
                if (v is Object uo && uo)
                {
                    // Re-point references into the duck's battery display at our copy of it; drop anything else on the duck.
                    Transform t = uo is Component c ? c.transform : (uo as GameObject)?.transform;
                    if (!t) { f.SetValue(battery, v); continue; }      // assets (materials, sounds): share them
                    string path = PathUnder(t, duckVisual);
                    if (path == null) { f.SetValue(battery, null); continue; }
                    var mine = path.Length == 0 ? visual.transform : visual.transform.Find(path);
                    object mapped = null;
                    if (mine) mapped = uo is GameObject ? (object)mine.gameObject : uo is Transform ? mine : (object)mine.GetComponent(uo.GetType());
                    f.SetValue(battery, mapped);
                }
                else if (f.FieldType.IsValueType || f.FieldType == typeof(string)) f.SetValue(battery, v);
                // other reference types (the charger list) keep the new component's own instance
            }
            battery.autoDrain = false;
            battery.batteryActive = false;
            battery.onlyShowWhenItemToggleIsOn = false;
            battery.isUnchargable = !chargeable;
            if (bars > 0) battery.batteryBars = bars;
            battery.batteryLife = 100f;
            battery.upOffset = Mathf.Max(battery.upOffset, capHeight + 0.15f);
            if (!battery.batteryTransform) battery.batteryTransform = visual.transform;
            return battery;
        }

        /// <summary>Path of t relative to root ("" for root itself), or null when t isn't under root.</summary>
        static string PathUnder(Transform t, Transform root)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (var x = t; x; x = x.parent)
            {
                if (x == root) { parts.Reverse(); return string.Join("/", parts); }
                parts.Add(x.name);
            }
            return null;
        }
    }
}
