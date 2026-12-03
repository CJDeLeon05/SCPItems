using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Knows when monster code is running. Some shared "nearest player" helpers are also used by carts,
    /// valuables and the shopkeeper, so a cap wearer is only hidden from them while a monster is asking.
    /// </summary>
    internal static class EnemyScope
    {
        [ThreadStatic] static int depth;

        internal static bool Active => depth > 0;

        /// <summary>Monster scripts that aren't named Enemy* but still pick players.</summary>
        static readonly string[] Extra = { "Larva", "LarvaPimpleSpawner", "FloaterAttackLogic", "SlowWalkerAttack" };
        static readonly string[] Methods = { "Update", "FixedUpdate", "LateUpdate" };

        internal static void PatchEnemyUpdates(Harmony harmony)
        {
            var prefix = new HarmonyMethod(typeof(EnemyScope), nameof(Enter));
            var finalizer = new HarmonyMethod(typeof(EnemyScope), nameof(Exit));
            int count = 0;
            foreach (var type in typeof(Enemy).Assembly.GetTypes())
            {
                if (!typeof(MonoBehaviour).IsAssignableFrom(type)) continue;
                if (!(type.Name.StartsWith("Enemy") || Extra.Contains(type.Name))) continue;
                foreach (var name in Methods)
                {
                    var m = type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                    if (m == null || m.IsAbstract || m.ContainsGenericParameters) continue;
                    try { harmony.Patch(m, prefix: prefix, finalizer: finalizer); count++; }
                    catch (Exception e) { Plugin.Log.LogDebug($"Skipped {type.Name}.{name}: {e.Message}"); }
                }
            }
            Plugin.Log.LogDebug($"Watching {count} monster update methods.");
        }

        static void Enter() => depth++;

        static Exception Exit(Exception __exception)
        {
            if (depth > 0) depth--;
            return __exception;
        }
    }
}
