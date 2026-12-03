using System.Collections.Generic;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-244, the ancient vase that breathes freezing fog. Two of them:
    ///  - SCP-244-A is loot: smash it (or sell it at extraction) and the fog pours out where it was.
    ///  - SCP-244-B is sold: press use and it opens, fogging wherever it's carried until it's spent and cracks.
    /// In the fog players and monsters are slowed to a crawl.
    /// </summary>
    internal static class Vase
    {
        internal const string ShopPrefabName = "Item SCP 244";
        internal static readonly string[] LootParts = { "scp244a_jar", "scp244a_orn" };
        internal static readonly string[] ShopParts = { "scp244b_jar", "scp244b_orn" };
        internal static AudioClip Emit, Pressure;

        internal static void BuildAndRegister()
        {
            Emit = SlAssets.LoadSound("scp244_emit"); Pressure = SlAssets.LoadSound("scp244_pressure");

            var loot = Build.Loot("Valuable SCP-244-A", Build.MediumLoot, LootParts, ValuableVolume.Type.Medium,
                Plugin.VaseValueMin.Value, Plugin.VaseValueMax.Value);
            Build.Feel(loot, "Medium", "Weak++", "Ceramic Medium");     // an old ceramic jar
            loot.AddComponent<VaseLoot>();
            Build.RegisterLoot(loot, Plugin.VaseInLevels.Value);

            var shop = Build.ShopItem(ShopPrefabName, "SCP-244-B", "An ancient vase. Open it and it breathes freezing fog: anything inside it, monsters too, can barely move.",
                SemiFunc.itemType.grenade, Plugin.VasePriceMin.Value, Plugin.VasePriceMax.Value, ShopParts);
            shop.AddComponent<VaseShop>();
            Build.Register(shop, "SCP-244-B");
        }
    }

    /// <summary>The loot vase: when it breaks, or is sold at extraction, the fog comes out.</summary>
    internal class VaseLoot : MonoBehaviour
    {
        PhysGrabObject held;

        void Start()
        {
            held = GetComponent<PhysGrabObject>();
            var impact = GetComponent<PhysGrabObjectImpactDetector>();
            if (impact) impact.onDestroy.AddListener(Broke);
        }

        // Its name while held, like the game's own items (nothing to use, so no key).
        void Update()
        {
            if (held && held.grabbedLocal && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "SCP-244-A");
        }

        bool fogged;

        // Sold at extraction: the game removes it without breaking it, so catch that here. The fog comes out anyway.
        void OnDestroy()
        {
            if (fogged || !gameObject.scene.isLoaded || !SemiFunc.RunIsLevel()) return;   // not when the level itself unloads
            var room = GetComponentInChildren<RoomVolumeCheck>();
            if (!room || !room.inExtractionPoint) return;
            fogged = true;
            Plugin.Log.LogInfo("SCP-244-A extracted: the fog comes out.");
            FogCloud.Spawn(held ? held.centerPoint : transform.position, null, Plugin.VaseFogSeconds.Value);
        }

        void Broke()
        {
            if (fogged) return;
            fogged = true;
            var pgo = GetComponent<PhysGrabObject>();
            Plugin.Log.LogInfo("SCP-244-A broke: the fog comes out.");
            FogCloud.Spawn(pgo ? pgo.centerPoint : transform.position, null, Plugin.VaseFogSeconds.Value);
        }
    }

    /// <summary>The shop vase: press use and it opens. The fog follows it until it's spent.</summary>
    internal class VaseShop : UseItem
    {
        FogCloud cloud;
        bool opened, cracked;
        protected override string Label => "SCP-244-B";
        protected override bool Reusable => true;   // it stays while it fogs, then cracks (below)

        protected override bool HostUse(PlayerAvatar player, out int data) { data = 0; return !opened; }

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            opened = true;
            if (IsHost && StatsManager.instance && itemAttributes) StatsManager.instance.ItemRemove(itemAttributes.instanceName);   // spent now, even if the level ends mid-fog
            SlAssets.Play(Vase.Pressure, transform.position, transform, 0.9f);
            cloud = FogCloud.Spawn(transform.position, transform, Plugin.VaseFogSeconds.Value);
        }

        protected override void Update()
        {
            base.Update();
            if (!opened || cracked || cloud && !cloud.Spent) return;
            // The fog is spent: the vase cracks and is gone.
            cracked = true;
            if (!IsHost) return;
            var impact = GetComponent<PhysGrabObjectImpactDetector>();
            if (impact) impact.DestroyObject(true, true);
            else if (physGrabObject) physGrabObject.DestroyPhysGrabObject();
        }

        void OnDestroy() { if (cloud) cloud.Detach(); }
    }

    /// <summary>
    /// A freezing fog cloud on every game. The local player inside it is slowed and frosted over; on the host,
    /// monsters inside it are slowed too.
    /// </summary>
    internal class FogCloud : MonoBehaviour
    {
        static readonly List<FogCloud> live = new List<FogCloud>();
        static Texture2D frost, puff;
        static Material puffMat;

        Transform follow;
        ParticleSystem ps;
        AudioSource hiss;
        float left, radius;

        internal static FogCloud Spawn(Vector3 at, Transform follow, float seconds)
        {
            var go = new GameObject("SCPItems SCP-244 Fog");
            go.transform.position = at;
            var c = go.AddComponent<FogCloud>();
            c.follow = follow;
            c.left = seconds;
            c.radius = Plugin.VaseFogRadius.Value;
            c.ps = c.MakeParticles();
            c.hiss = SlAssets.Loop(Vase.Emit, go.transform, 0.6f, 14f);
            live.Add(c);
            return c;
        }

        internal void Detach() { follow = null; }
        internal bool Spent => left <= 0f;

        internal static bool Inside(Vector3 p)
        {
            foreach (var c in live) if (c && c.left > 0f && (p - c.transform.position).sqrMagnitude < c.radius * c.radius) return true;
            return false;
        }

        ParticleSystem MakeParticles()
        {
            var ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f; main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startColor = new Color(0.82f, 0.9f, 1f, 0.35f);
            main.gravityModifier = 0.02f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var em = ps.emission; em.rateOverTime = 45f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.4f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.7f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var r = GetComponent<ParticleSystemRenderer>();
            var m = PuffMaterial();
            if (m) r.sharedMaterial = m;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingFudge = 10f;
            ps.Play();
            return ps;
        }

        static Material PuffMaterial()
        {
            if (puffMat) return puffMat;
            // Sprites/Default: plain alpha blending that takes the particle colour. (REPO's grenade smoke is a sprite sheet
            // and Unity's Particles/Standard Unlit starts out opaque: both drew each puff as a big solid square.)
            if (!puff) { puff = Radial(128, 0f, 1f, Color.white, true); puff.filterMode = FilterMode.Bilinear; }
            Shader shader = null;
            foreach (var n in new[] { "Sprites/Default", "Legacy Shaders/Particles/Alpha Blended", "UI/Default" })
                if (!shader) shader = Shader.Find(n);
            if (!shader) return null;
            puffMat = new Material(shader) { name = "SCP-244 Fog", mainTexture = puff, renderQueue = 3000 };
            return puffMat;
        }

        /// <summary>A soft round blob (fog puff) or a ring (frost at the screen's edges).</summary>
        internal static Texture2D Radial(int n, float inner, float outer, Color c, bool blob)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = blob ? Mathf.Clamp01(1f - d) : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, outer, d / 1.414f));
                    px[y * n + x] = new Color(c.r, c.g, c.b, blob ? a * a : a);
                }
            t.SetPixels(px); t.Apply();
            return t;
        }

        void Update()
        {
            if (follow) transform.position = follow.position + Vector3.up * 0.25f;
            if (left > 0f)
            {
                left -= Time.deltaTime;
                if (left <= 0f)
                {
                    var em = ps.emission; em.enabled = false;
                    if (hiss) Destroy(hiss.gameObject);
                    Destroy(gameObject, 5f);
                }
            }
            if (left <= 0f) return;

            var pc = PlayerController.instance;
            if (pc && pc.playerAvatarScript && !pc.playerAvatarScript.isDisabled &&
                (pc.playerAvatarScript.transform.position - transform.position).sqrMagnitude < radius * radius)
            {
                pc.OverrideSpeed(Plugin.VaseSlow.Value, 0.2f);
                FrostOverlay.Touch();
            }
        }

        void LateUpdate() { if (left > 0f && SemiFunc.IsMasterClientOrSingleplayer()) SlowMonsters(); }

        void SlowMonsters()
        {
            var dir = EnemyDirector.instance;
            if (!dir || dir.enemiesSpawned == null) return;
            float r2 = radius * radius;
            foreach (var parent in dir.enemiesSpawned)
            {
                var e = parent ? parent.Enemy : null;
                if (!e || !e.HasNavMeshAgent || !e.NavMeshAgent) continue;
                if ((e.transform.position - transform.position).sqrMagnitude > r2) continue;
                var agent = e.NavMeshAgent;
                float slow = agent.DefaultSpeed * Plugin.VaseSlow.Value;
                if (agent.Agent && agent.Agent.speed > slow) agent.OverrideAgent(slow, agent.DefaultAcceleration * Plugin.VaseSlow.Value, 0.3f);
            }
        }

        void OnDestroy() { live.Remove(this); }
    }

    /// <summary>Frost creeping in at the edges of the screen while you're in the fog.</summary>
    internal class FrostOverlay : MonoBehaviour
    {
        static FrostOverlay instance;
        static Texture2D tex;
        float amount, touched;

        internal static void Touch()
        {
            if (!instance)
            {
                var go = new GameObject("SCPItems Frost");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<FrostOverlay>();
            }
            instance.touched = 0.25f;
        }

        void Update()
        {
            touched -= Time.deltaTime;
            amount = Mathf.MoveTowards(amount, touched > 0f ? 1f : 0f, Time.deltaTime * (touched > 0f ? 0.8f : 1.5f));
        }

        void OnGUI()
        {
            if (Build.MenuOpen) return;   // the game's menus (pause, settings, chat pop-ups) draw over the top of everything
            if (amount <= 0.01f || Event.current.type != EventType.Repaint) return;
            if (!tex) tex = FogCloud.Radial(128, 0.3f, 1f, new Color(0.85f, 0.93f, 1f), false);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.75f * amount);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), tex, ScaleMode.StretchToFill);
            GUI.color = old;
        }
    }
}
