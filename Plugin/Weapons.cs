using System.Linq;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SL's weapons on REPO's own: the 3-X Particle Disruptor on the handgun, the Jailbird on the stun baton and the
    /// Micro H.I.D. on the photon blaster. Each keeps its base's handling, battery and networking; the looks, sounds,
    /// muzzle and grab boxes are SL's, and the numbers are pushed up. Shop prices are a multiple of the base's own.
    /// </summary>
    internal static class Weapons
    {
        // ------------------------------------------------------------------ shared

        /// <summary>The vanilla base, its shop price range (dollars) and its item type.</summary>
        static (int min, int max, SemiFunc.itemType type) BaseInfo(string path, float mult, int fallbackMin, int fallbackMax)
        {
            var prefab = Resources.Load<GameObject>(path);
            var item = prefab ? prefab.GetComponent<ItemAttributes>()?.item : null;
            if (!item) throw new System.Exception($"Base item \"{path}\" not found. The game may have been updated.");
            int min = fallbackMin, max = fallbackMax;
            if (item.value && item.value.valueMax > 0f)
            {
                min = Mathf.RoundToInt(item.value.valueMin * 4f * mult / 1000f) * 1000;
                max = Mathf.RoundToInt(item.value.valueMax * 4f * mult / 1000f) * 1000;
                Plugin.Log.LogInfo($"{path}: vanilla ${item.value.valueMin * 4f:0}-{item.value.valueMax * 4f:0}, x{mult} -> ${min}-{max}");
            }
            return (min, Mathf.Max(min, max), item.itemType);
        }

        /// <summary>Hide every mesh under <paramref name="visuals"/> and put the SL parts there instead.</summary>
        static GameObject Dress(GameObject root, Transform visuals, string[] parts, Vector3 bottomCentre, out Material baseMat, float scale = 1f)
        {
            baseMat = null;
            foreach (var r in visuals.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!baseMat) baseMat = r.sharedMaterial;
                r.enabled = false;
            }
            if (!Build.ItemMaterial) Build.ItemMaterial = baseMat;
            var holder = new GameObject("SL Weapon") { layer = root.layer };
            holder.transform.SetParent(root.transform, false);
            holder.transform.localPosition = bottomCentre;
            Build.Model(holder.transform, baseMat, parts, scale: scale);
            return holder;
        }

        /// <summary>The first plain grab box becomes the model's bounds; any others are switched off.</summary>
        static void FitBox(GameObject root, Bounds local)
        {
            var boxes = root.GetComponentsInChildren<BoxCollider>(true).Where(b => !b.isTrigger && b.name.StartsWith("Semi Box Collider")).ToArray();
            for (int i = 0; i < boxes.Length; i++)
            {
                if (i > 0) { boxes[i].enabled = false; continue; }
                var t = boxes[i].transform;
                boxes[i].center = Vector3.zero; boxes[i].size = Vector3.one;
                t.position = root.transform.TransformPoint(local.center);
                t.rotation = root.transform.rotation;
                Vector3 ps = t.parent ? t.parent.lossyScale : Vector3.one;
                t.localScale = new Vector3(local.size.x / ps.x, local.size.y / ps.y, local.size.z / ps.z);
            }
        }

        static void Icon(GameObject root, Bounds local)
        {
            Build.FrameIcon(root, local);
        }

        static void SetSound(Sound s, string clip, float volume = -1f)
        {
            if (s == null) return;
            s.Sounds = new[] { SlAssets.LoadSound(clip) };
            if (volume >= 0f) s.Volume = volume;
        }

        /// <summary>
        /// Stop REPO's own effects on a weapon from drawing (it keeps working: hurt colliders, timers and sounds are untouched),
        /// so only the SL effects show. Particles, beams, trails and lights always; every renderer too when allRenderers.
        /// </summary>
        internal static int MuteRepoFx(Transform root, bool allRenderers = false)
        {
            if (!root) return 0;
            int n = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (InSl(r.transform, root)) continue;
                if (allRenderers || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer)
                {
                    r.forceRenderingOff = true;
                    // forceRenderingOff isn't saved with the prefab, so copies in the level lost it: particles get switched
                    // off outright as well (nothing in the game turns a particle renderer back on).
                    if (r is ParticleSystemRenderer) r.enabled = false;
                    n++;
                }
            }
            foreach (var l in root.GetComponentsInChildren<Light>(true)) { l.cullingMask = 0; l.shadows = LightShadows.None; n++; }
            return n;
        }

        /// <summary>Part of our own SL model or effects (anything under an "SL ..." object)?</summary>
        static bool InSl(Transform t, Transform root)
        {
            for (; t; t = t.parent) { if (t.name.StartsWith("SL ")) return true; if (t == root) break; }
            return false;
        }

        /// <summary>A copy of the gun's muzzle flash that draws nothing (the SL effects make their own).</summary>
        static void MuteMuzzleFlash(ItemGun gun, string name)
        {
            if (!gun || !gun.muzzleFlashPrefab) return;
            var flash = Object.Instantiate(gun.muzzleFlashPrefab, Build.Holder(name).transform);
            flash.name = name;
            MuteRepoFx(flash.transform);
            gun.muzzleFlashPrefab = flash;
        }

        static void Tint(Component c, Color color, float intensity = 1f)
        {
            foreach (var lr in c.GetComponentsInChildren<LineRenderer>(true))
            {
                lr.startColor = color; lr.endColor = color;
                if (lr.sharedMaterial)
                {
                    var m = new Material(lr.sharedMaterial);
                    foreach (var p in new[] { "_Color", "_TintColor", "_BaseColor" }) if (m.HasProperty(p)) m.SetColor(p, color);
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * intensity);
                    lr.sharedMaterial = m;
                }
            }
            foreach (var l in c.GetComponentsInChildren<Light>(true)) l.color = color;
            foreach (var ps in c.GetComponentsInChildren<ParticleSystem>(true)) { var main = ps.main; main.startColor = color; }
        }

        /// <summary>Recolour REPO's own particles and lights on a weapon (saved with the prefab, so every copy in the level gets it).
        /// The colour goes on the particles; fades over their life keep their alpha but lose their own tint.</summary>
        static void TintRepoFx(Transform root, Color color)
        {
            var mats = new System.Collections.Generic.Dictionary<Material, Material>();
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (InSl(ps.transform, root)) continue;
                var main = ps.main; main.startColor = color;
                var col = ps.colorOverLifetime;
                if (col.enabled)
                {
                    var g = col.color.gradient;
                    if (g != null) { var w = new Gradient(); w.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, g.alphaKeys); col.color = w; }
                }
                var r = ps.GetComponent<ParticleSystemRenderer>();
                if (!r) continue;
                var shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    var m = shared[i]; if (!m) continue;
                    if (!mats.TryGetValue(m, out var copy))
                    {
                        copy = new Material(m) { name = m.name + " (SL blue)" };
                        foreach (var p in new[] { "_Color", "_BaseColor" }) if (copy.HasProperty(p)) copy.SetColor(p, Color.white);
                        if (copy.HasProperty("_TintColor")) copy.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
                        if (copy.HasProperty("_EmissionColor")) copy.SetColor("_EmissionColor", color);
                        mats[m] = copy;
                    }
                    shared[i] = copy;
                }
                r.sharedMaterials = shared;
            }
            foreach (var l in root.GetComponentsInChildren<Light>(true)) if (!InSl(l.transform, root)) l.color = color;
        }

        static GameObject Shop(string prefabName, string label, string desc, string basePath, (int min, int max, SemiFunc.itemType type) info) =>
            Build.ShopItem(prefabName, label, desc, info.type, info.min, info.max, null, basePath);

        // ------------------------------------------------------------------ 3-X Particle Disruptor

        internal static void BuildDisruptor()
        {
            const string basePath = "Items/Item Gun Handgun";
            var info = BaseInfo(basePath, Plugin.DisruptorPriceMult.Value, 30000, 40000);
            var go = Shop("Item 3-X Particle Disruptor", "3-X Particle Disruptor",
                "An experimental particle weapon. Each shot takes a moment to charge, then hits like a truck. Five shots a charge.", basePath, info);
            var gun = go.GetComponent<ItemGun>();
            if (!gun) throw new System.Exception("The handgun has no ItemGun. The game may have been updated.");

            var parts = new[] { "x3_back", "x3_front", "x3_parts" };
            const float scale = 1.4f;                               // SL's is 0.98 m, about 54% of a person; the same share of a semibot
            var size = Build.Bounds(parts).size * scale;            // 0.15 x 0.27 x 0.87
            var bottom = new Vector3(0f, -0.13f, 0.15f);            // grip where the handgun's was
            Dress(go, go.transform.Find("Mesh"), parts, bottom, out _, scale);
            var local = new Bounds(bottom + new Vector3(0f, size.y / 2f, 0f), size);
            FitBox(go, local);
            Icon(go, local);
            if (gun.gunMuzzle) gun.gunMuzzle.localPosition = new Vector3(0f, bottom.y + size.y * 0.76f, bottom.z + size.z / 2f + 0.01f);

            gun.numberOfBullets = 1;
            gun.gunRandomSpread = 0f;
            gun.gunRange = 60f;
            gun.shootCooldown = 1.1f;
            gun.batteryDrain = 20f;               // five shots a full charge (the battery runs 0-100)
            var cell = go.GetComponent<ItemBattery>();
            if (cell) cell.batteryBars = 5;       // one bar per shot
            gun.batteryDrainFullBar = false;
            gun.gunRecoilForce *= 2.2f;
            gun.cameraShakeMultiplier *= 1.6f;
            gun.misfirePercentageChange = 0f;
            SetSound(gun.soundShoot, "x3_shot", 0.7f);
            SetSound(gun.soundShootGlobal, "x3_shot", 0.4f);
            SetSound(gun.soundNoAmmoClick, "x3_click");

            // Its own bullet: much more damage, SL's blue streak and burst (DisruptorFx).
            if (gun.bulletPrefab)
            {
                var bullet = Object.Instantiate(gun.bulletPrefab, Build.Holder("3-X Bullet").transform);
                bullet.name = "3-X Bullet";
                var hurt = bullet.GetComponentInChildren<HurtCollider>(true);
                if (hurt)
                {
                    hurt.enemyDamage = Plugin.DisruptorEnemyDamage.Value;
                    hurt.playerDamage = Plugin.DisruptorPlayerDamage.Value;
                    hurt.enemyHitForce *= 3f; hurt.playerTumbleForce *= 2f;
                }
                MuteRepoFx(bullet.transform, true);      // no handgun tracer, puffs or hit light: SL's streak and burst only
                bullet.AddComponent<DisruptorFx>();
                gun.bulletPrefab = bullet;
            }
            MuteRepoFx(go.transform);
            MuteMuzzleFlash(gun, "3-X Muzzle Flash");
            go.AddComponent<DisruptorSounds>();
            Build.Register(go, "3-X Particle Disruptor");
        }

        // ------------------------------------------------------------------ easter eggs: A7 and COM-45 (from SCP-914 only)

        /// <summary>The registered items, for SCP-914 to hand out.</summary>
        internal static Item A7Item, Com45Item;

        /// <summary>Never stocked in the shop: you only get one by refining a gun in SCP-914.</summary>
        static void SecretItem(GameObject go)
        {
            var item = go.GetComponent<ItemAttributes>().item;
            item.maxAmountInShop = 0;
        }

        static GameObject CloneBullet(ItemGun gun, string name, float damageMult, float playerMult, Color tint)
        {
            if (!gun.bulletPrefab) return null;
            var bullet = Object.Instantiate(gun.bulletPrefab, Build.Holder(name).transform);
            bullet.name = name;
            var hurt = bullet.GetComponentInChildren<HurtCollider>(true);
            if (hurt)
            {
                int e0 = hurt.enemyDamage, p0 = hurt.playerDamage;
                hurt.enemyDamage = Mathf.RoundToInt(hurt.enemyDamage * damageMult);
                hurt.playerDamage = Mathf.RoundToInt(hurt.playerDamage * playerMult);   // teammates: its own setting, so it isn't a one-shot
                Plugin.Log.LogInfo($"{name}: monster damage {e0} -> {hurt.enemyDamage}, player damage {p0} -> {hurt.playerDamage} (cooldown {hurt.playerDamageCooldown:0.##}s)");
            }
            Tint(bullet.transform, tint, 2f);
            gun.bulletPrefab = bullet;
            return bullet;
        }

        /// <summary>Local bounds of the vanilla gun's own meshes (before they're hidden).</summary>
        static Bounds VisualBounds(GameObject root)
        {
            var b = new Bounds(); bool first = true;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (!r || !r.enabled || !mf.sharedMesh) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1));
                    var p = root.transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        internal static void BuildA7()
        {
            const string basePath = "Items/Item Gun Handgun";
            var info = BaseInfo(basePath, 1.5f, 20000, 30000);
            var go = Shop("Item A7", "A7",
                "A Chaos Insurgency rifle, somehow out of SCP-914. Fires fast and hits hard.", basePath, info);
            var gun = go.GetComponent<ItemGun>();
            if (!gun) throw new System.Exception("The handgun has no ItemGun. The game may have been updated.");
            var parts = new[] { "a7" };
            var size = Build.Bounds(parts).size;                    // 0.06 x 0.39 x 0.6, magazine hanging under
            var bottom = new Vector3(0f, -0.2f, 0.06f);
            Dress(go, go.transform.Find("Mesh") ?? go.transform, parts, bottom, out _);
            var local = new Bounds(bottom + new Vector3(0f, size.y / 2f, 0f), size);
            FitBox(go, local);
            Icon(go, local);
            if (gun.gunMuzzle) gun.gunMuzzle.localPosition = new Vector3(0f, bottom.y + size.y * 0.8f, bottom.z + size.z / 2f + 0.01f);

            gun.shootCooldown *= Plugin.A7CooldownMult.Value;
            gun.batteryDrain *= 0.6f;
            gun.gunRandomSpread += 1.5f;
            gun.gunRecoilForce *= 1.3f;
            SetSound(gun.soundShoot, "a7_fire", 0.6f);
            SetSound(gun.soundShootGlobal, "a7_fire", 0.35f);
            CloneBullet(gun, "A7 Bullet", Plugin.A7DamageMult.Value, Plugin.A7PlayerDamageMult.Value, new Color(1f, 0.8f, 0.5f));
            SecretItem(go);
            Build.Register(go, "A7");
            A7Item = go.GetComponent<ItemAttributes>().item;
        }

        internal static void BuildCom45()
        {
            const string basePath = "Items/Item Gun Shotgun";
            var info = BaseInfo(basePath, 1.5f, 30000, 45000);
            var go = Shop("Item COM-45", "COM-45",
                "A three-barrelled pistol, somehow out of SCP-914. Fires three-round bursts.", basePath, info);
            var gun = go.GetComponent<ItemGun>();
            if (!gun) throw new System.Exception("The shotgun has no ItemGun. The game may have been updated.");
            const float scale = 1.3f;
            var parts = new[] { "com45" };
            var size = Build.Bounds(parts).size * scale;            // 0.23 x 0.31 x 0.47 scaled
            var vb = VisualBounds(go);
            var bottom = new Vector3(vb.center.x, vb.center.y - size.y / 2f, vb.center.z);
            Dress(go, go.transform, parts, bottom, out _, scale);
            var local = new Bounds(bottom + new Vector3(0f, size.y / 2f, 0f), size);
            FitBox(go, local);
            Icon(go, local);
            if (gun.gunMuzzle) gun.gunMuzzle.localPosition = new Vector3(0f, bottom.y + size.y * 0.78f, bottom.z + size.z / 2f + 0.01f);

            // Like SL's: a three-round burst a pull, single bullets instead of the shotgun's pellets. A burst costs what a
            // shotgun blast did and, all three hitting, does about the same damage.
            int pellets = Mathf.Max(1, gun.numberOfBullets);
            gun.numberOfBullets = 1;
            gun.gunRandomSpread = 1.5f;
            gun.batteryDrain /= Com45Burst.Shots;
            gun.gunRecoilForce *= 0.6f;
            SetSound(gun.soundShoot, "com45_fire", 0.8f);
            SetSound(gun.soundShootGlobal, "com45_fire", 0.45f);
            if (gun.soundShoot != null) gun.soundShoot.Pitch = 0.75f;
            if (gun.soundShootGlobal != null) gun.soundShootGlobal.Pitch = 0.75f;
            float perShot = pellets / (float)Com45Burst.Shots;
            CloneBullet(gun, "COM-45 Round", Plugin.Com45DamageMult.Value * perShot, Plugin.Com45PlayerDamageMult.Value * perShot, new Color(0.7f, 0.85f, 1f));
            go.AddComponent<Com45Burst>();
            go.AddComponent<GunEquipSound>().clip = "com45_pump";
            SecretItem(go);
            Build.Register(go, "COM-45");
            Com45Item = go.GetComponent<ItemAttributes>().item;
        }

        // ------------------------------------------------------------------ Jailbird

        internal static void BuildJailbird()
        {
            const string basePath = "Items/Item Melee Stun Baton";
            var info = BaseInfo(basePath, Plugin.JailbirdPriceMult.Value, 20000, 28000);
            var go = Shop("Item Jailbird", "Jailbird",
                "A charged melee weapon. Swing it as a stun baton, or press use to charge it: you lunge, and the next hit lands with everything it has.",
                basePath, info);
            if (!go.GetComponent<ItemMelee>()) throw new System.Exception("The stun baton has no ItemMelee. The game may have been updated.");

            var parts = new[] { "jailbird" };
            const float scale = 1.15f;                              // sized to the semibot: about two-thirds of its height
            var size = Build.Bounds(parts).size * scale;            // 0.25 x 1.09 x 0.17, head at the top
            float bottomY = -0.52f, headY = bottomY + size.y - 0.08f;
            Material baseMat = null;
            // ItemMelee shows "Mesh Healthy" or "Mesh Broken": the Jailbird goes inside both.
            foreach (var n in new[] { "Mesh Healthy", "Mesh Broken" })
            {
                var t = go.transform.Find(n);
                if (!t) continue;
                var mf = t.GetComponent<MeshFilter>(); var mr = t.GetComponent<MeshRenderer>();
                if (mr && !baseMat) baseMat = mr.sharedMaterial;
                if (mf) mf.sharedMesh = null;
                var holder = new GameObject("SL Weapon") { layer = go.layer };
                holder.transform.SetParent(t, false);
                holder.transform.position = go.transform.TransformPoint(new Vector3(0f, bottomY, 0f));
                Build.Model(holder.transform, baseMat, parts, scale: scale);
                if (n == "Mesh Broken")
                    foreach (var r in holder.GetComponentsInChildren<Renderer>()) { var m = new Material(r.sharedMaterial); if (m.HasProperty("_Color")) m.color = new Color(0.45f, 0.45f, 0.45f); r.sharedMaterial = m; }
            }
            var equip = go.transform.Find("ItemEquipCube");
            if (equip) { equip.localPosition = new Vector3(0f, bottomY + size.y / 2f, 0f); equip.localScale = new Vector3(0.09f, size.y, 0.09f); }
            // Grab boxes: the shaft, the battery pack and the head.
            void Box(string name, Vector3 c, Vector3 s)
            {
                var b = go.transform.Find(name);
                if (b) { b.localPosition = c; b.localRotation = Quaternion.identity; b.localScale = s; }
            }
            Box("Semi Box Collider (2)", new Vector3(0f, bottomY + size.y * 0.42f, 0f), new Vector3(0.05f, size.y * 0.84f, 0.05f));
            Box("Semi Box Collider (3)", new Vector3(0f, bottomY + size.y * 0.72f, -0.03f), new Vector3(0.09f, 0.16f, 0.09f));
            Box("Semi Box Collider (4)", new Vector3(0f, headY, 0f), new Vector3(0.16f, 0.16f, 0.16f));
            // The business end: hurt box, swing point and sparks at the head.
            var hurtRot = go.transform.Find("Hurt Collider Rotation");
            var hurt = hurtRot ? hurtRot.Find("Hurt Collider") : null;
            if (hurt) hurt.position = go.transform.TransformPoint(new Vector3(hurt.position.x - go.transform.position.x, headY, hurt.position.z - go.transform.position.z));
            var swing = hurt ? hurt.GetComponent<HurtCollider>() : null;
            if (swing)
            {
                int e0 = swing.enemyDamage;
                swing.enemyDamage = Mathf.RoundToInt(swing.enemyDamage * Plugin.JailbirdSwingMult.Value);   // a heavy steel bat, not a baton tap
                // The baton only shoves players; this hurts them. (The hurt box skips players unless it has a player cooldown.)
                int p0 = swing.playerDamage;
                swing.playerLogic = true;
                swing.playerDamage = Plugin.JailbirdSwingPlayerDamage.Value;
                swing.playerDamageCooldown = Mathf.Max(swing.playerDamageCooldown, 0.25f);
                Plugin.Log.LogInfo($"Jailbird: swing monster damage {e0} -> {swing.enemyDamage}, player damage {p0} -> {swing.playerDamage}");
            }
            foreach (var n in new[] { "Swing Point", "Extra Particles", "Particle Swing", "Block Dink", "Particles Ground Hit" })
            {
                var t = go.transform.Find(n);
                if (t) t.localPosition = new Vector3(t.localPosition.x, headY, t.localPosition.z);
            }
            Icon(go, new Bounds(new Vector3(0f, bottomY + size.y / 2f, 0f), size));

            var melee = go.GetComponent<ItemMelee>();
            SetSound(melee.soundSwing, "jb_swing", 0.6f);
            // Melee weapons have no use toggle of their own: give it one, so [E] starts a charge.
            var toggle = go.GetComponent<ItemToggle>();
            if (!toggle) toggle = go.AddComponent<ItemToggle>();
            if (toggle.onToggle == null) toggle.onToggle = new UnityEngine.Events.UnityEvent();
            toggle.disabled = false;
            go.AddComponent<Jailbird>();
            TintRepoFx(go.transform, SlFx.DisruptorBlue);   // the stun baton's swing and hit sparks, in SL's electric blue
            Build.Register(go, "Jailbird");
        }

        // ------------------------------------------------------------------ SCP-1509

        internal static void BuildBlade1509()
        {
            const string basePath = "Items/Item Melee Stun Baton";
            var info = BaseInfo(basePath, Plugin.BladePriceMult.Value, 15000, 22000);
            var go = Shop("Item SCP-1509", "SCP-1509",
                "A machete with a carved bird on its sheath. It cuts deep, and whatever it kills, someone comes back for.",
                basePath, info);
            if (!go.GetComponent<ItemMelee>()) throw new System.Exception("The stun baton has no ItemMelee. The game may have been updated.");

            var parts = new[] { "scp1509" };
            // SL's blade is 0.8 m; the game's own sword is 1.08 m long (its mesh runs y -0.47 to 0.61), so match it.
            const float K = 1.35f;
            var size = Build.Bounds(parts).size * K;                // 0.08 x 1.08 x 0.23, point at the top
            float bottomY = -0.47f, headY = bottomY + size.y - 0.2f;
            Material baseMat = null;
            foreach (var n in new[] { "Mesh Healthy", "Mesh Broken" })
            {
                var t = go.transform.Find(n);
                if (!t) continue;
                var mf = t.GetComponent<MeshFilter>(); var mr = t.GetComponent<MeshRenderer>();
                if (mr && !baseMat) baseMat = mr.sharedMaterial;
                if (mf) mf.sharedMesh = null;
                var holder = new GameObject("SL Weapon") { layer = go.layer };
                holder.transform.SetParent(t, false);
                holder.transform.position = go.transform.TransformPoint(new Vector3(0f, bottomY, 0f));
                Build.Model(holder.transform, baseMat, parts, scale: K);
                if (n == "Mesh Broken")   // worn out: SL's bloodied blade
                    foreach (var r in holder.GetComponentsInChildren<Renderer>())
                    {
                        var m = new Material(r.sharedMaterial);
                        var blood = SlAssets.LoadTexture("scp1509_blood_albedo");
                        if (blood) foreach (var prop in new[] { "_BaseTexture", "_MainTex", "_BaseMap", "_AlbedoTexture" }) if (m.HasProperty(prop)) m.SetTexture(prop, blood);
                        r.sharedMaterial = m;
                    }
            }
            var equip = go.transform.Find("ItemEquipCube");
            if (equip) { equip.localPosition = new Vector3(0f, bottomY + size.y / 2f, 0f); equip.localScale = new Vector3(0.1f, size.y, 0.1f); }
            void Box(string name, Vector3 c, Vector3 s)
            {
                var b = go.transform.Find(name);
                if (b) { b.localPosition = c; b.localRotation = Quaternion.identity; b.localScale = s; }
            }
            Box("Semi Box Collider (2)", new Vector3(0f, bottomY + 0.08f, 0f), new Vector3(0.06f, 0.22f, 0.06f));         // the grip
            Box("Semi Box Collider (3)", new Vector3(0f, bottomY + size.y * 0.5f, 0f), new Vector3(0.04f, size.y * 0.5f, 0.16f));
            Box("Semi Box Collider (4)", new Vector3(0f, headY, 0f), new Vector3(0.04f, 0.34f, 0.19f));
            var hurtRot = go.transform.Find("Hurt Collider Rotation");
            var hurt = hurtRot ? hurtRot.Find("Hurt Collider") : null;
            if (hurt) hurt.position = go.transform.TransformPoint(new Vector3(hurt.position.x - go.transform.position.x, headY, hurt.position.z - go.transform.position.z));
            var swing = hurt ? hurt.GetComponent<HurtCollider>() : null;
            if (swing)
            {
                int e0 = swing.enemyDamage;
                swing.enemyDamage = Mathf.RoundToInt(swing.enemyDamage * Plugin.BladeSwingMult.Value);
                swing.playerLogic = true;
                swing.playerDamage = Plugin.BladePlayerDamage.Value;
                swing.playerDamageCooldown = Mathf.Max(swing.playerDamageCooldown, 0.25f);
                Plugin.Log.LogInfo($"SCP-1509: swing monster damage {e0} -> {swing.enemyDamage}");
            }
            foreach (var n in new[] { "Swing Point", "Extra Particles", "Particle Swing", "Block Dink", "Particles Ground Hit" })
            {
                var t = go.transform.Find(n);
                if (t) t.localPosition = new Vector3(t.localPosition.x, headY, t.localPosition.z);
            }
            Icon(go, new Bounds(new Vector3(0f, bottomY + size.y / 2f, 0f), size));
            MuteRepoFx(go.transform, false);   // no electric sparks: it's a blade
            // The stun baton zaps when it hits (the stun gun's shot): a blade gets the game's own sword sounds instead.
            var sword = Resources.Load<GameObject>("Items/Item Melee Sword")?.GetComponent<ItemMelee>();
            var blade = go.GetComponent<ItemMelee>();
            if (sword) { blade.soundSwing = sword.soundSwing; blade.soundSwingLoop = sword.soundSwingLoop; blade.soundHit = sword.soundHit; blade.soundDink = sword.soundDink; }
            else Plugin.Log.LogWarning("SCP-1509: no vanilla sword found; it keeps the stun baton's sounds.");
            go.AddComponent<Blade1509>();
            Build.Register(go, "SCP-1509");
        }

        // ------------------------------------------------------------------ Micro H.I.D.

        internal static void BuildMicroHid()
        {
            const string basePath = "Items/Item Gun Laser";
            var info = BaseInfo(basePath, Plugin.HidPriceMult.Value, 50000, 65000);
            var go = Shop("Item Micro HID", "Micro H.I.D.",
                "A portable high-voltage weapon. It takes a moment to spin up, then pours lightning down a line for as long as the charge lasts.",
                basePath, info);
            var gun = go.GetComponent<ItemGun>();
            var laser = go.GetComponent<ItemGunLaser>();
            if (!gun || !laser) throw new System.Exception("The photon blaster has no ItemGun/ItemGunLaser. The game may have been updated.");

            var parts = new[] { "microhid_teslas", "microhid_mecha", "microhid_body" };
            const float scale = 1.35f;                              // the photon blaster is a metre long; so is this
            var size = Build.Bounds(parts).size * scale;            // about 0.5 x 0.54 x 1.0, emitters at +z
            var bottom = new Vector3(0f, -0.24f, 0.48f);
            Dress(go, go.transform.Find("Mesh"), parts, bottom, out _, scale);
            var local = new Bounds(bottom + new Vector3(0f, size.y / 2f, 0f), size);
            FitBox(go, local);
            Icon(go, local);
            Vector3 muzzle = new Vector3(0f, bottom.y + size.y * 0.42f, bottom.z + size.z / 2f + 0.03f);
            if (gun.gunMuzzle) gun.gunMuzzle.localPosition = muzzle;
            if (laser.muzzleTransform && laser.muzzleTransform != go.transform) laser.muzzleTransform.localPosition = muzzle;
            var battery = go.transform.Find("Item Battery");
            if (battery) battery.localPosition = new Vector3(0f, bottom.y + size.y + 0.08f, bottom.z);

            gun.buildUpTime = Plugin.HidWindUp.Value;
            gun.shootTime = Plugin.HidBeamSeconds.Value;
            gun.gunRange = Mathf.Max(gun.gunRange, 30f);
            if (laser.semiLaser)
            {
                var hurt = laser.semiLaser.GetComponentInChildren<HurtCollider>(true);
                if (hurt)
                {
                    hurt.enemyDamage = Mathf.RoundToInt(Mathf.Max(hurt.enemyDamage, 10) * Plugin.HidDamageMult.Value);
                    hurt.playerDamage = Mathf.RoundToInt(Mathf.Max(hurt.playerDamage, 10) * Plugin.HidDamageMult.Value);
                }
                laser.semiLaser.beamThickness *= 1.3f;
                MuteRepoFx(laser.semiLaser.transform, laser.semiLaser.transform != go.transform);   // the photon beam, its glow and hit blob: SL's lightning only
                SetSound(laser.semiLaser.soundLaserLoop, "hid_fire", 0.7f);
            }
            if (laser.soundBuildup != null) laser.soundBuildup.Volume = 0f;   // its own wind-up instead (MicroHidSounds)
            SetSound(laser.soundReload, "hid_winddown", 0.6f);
            MuteRepoFx(go.transform);                // build-up sparks, overheat steam, muzzle particles and lights
            MuteMuzzleFlash(gun, "H.I.D. Muzzle Flash");
            go.AddComponent<MicroHidSounds>();
            go.AddComponent<HidFx>();
            Build.Register(go, "Micro H.I.D.");
        }
    }

    /// <summary>
    /// 3-X: the draw sound when you first take hold of it, and SL's charge-up: pull the trigger and it whines,
    /// drawing blue sparks into the muzzle, then fires (wherever it's pointing by then).
    /// </summary>
    internal class DisruptorSounds : MonoBehaviour
    {
        PhysGrabObject pgo;
        ItemGun gun;
        PhotonView photonView;
        bool wasHeld;
        float chargeLeft = -1f;          // host: seconds until the shot, -1 when not charging
        AudioSource whine;
        ParticleSystem inward, bolts;
        static bool firing;              // the charged shot going through the game's own Shoot

        void Awake()
        {
            pgo = GetComponent<PhysGrabObject>(); gun = GetComponent<ItemGun>(); photonView = GetComponent<PhotonView>();
            var muzzle = gun && gun.gunMuzzle ? gun.gunMuzzle : transform;
            inward = SlFx.Make(muzzle, "3-X charge", SlFx.Inward(SlFx.DisruptorBlue, 0.12f));
            bolts = SlFx.Make(muzzle, "3-X charge lightning", SlFx.Lightning(SlFx.DisruptorBlue, 0.08f, 10f, 0.04f));
            SlFx.Set(inward, false); SlFx.Set(bolts, false);
        }

        void Update()
        {
            bool held = pgo && pgo.grabbed;
            if (held && !wasHeld) SlAssets.Play(SlAssets.LoadSoundCached("x3_draw"), transform.position, transform, 0.5f, 8f);
            wasHeld = held;

            if (chargeLeft < 0f || !SemiFunc.IsMasterClientOrSingleplayer() || !gun) return;
            if ((gun.itemEquippable && gun.itemEquippable.isEquipped) || !pgo || pgo.playerGrabbing.Count == 0)
            { chargeLeft = -1f; Send(false); return; }   // put away, dropped or thrown: no shot
            if ((chargeLeft -= Time.deltaTime) > 0f) return;
            chargeLeft = -1f;
            Send(false);
            firing = true;
            try { gun.Shoot(); } finally { firing = false; }
        }

        void Send(bool on)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(ChargeRPC), RpcTarget.All, on);
            else ChargeRPC(on);
        }

        [PunRPC]
        public void ChargeRPC(bool on, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SlFx.Set(inward, on); SlFx.Set(bolts, on);
            if (whine) { Destroy(whine.gameObject); whine = null; }
            if (!on) return;
            var clip = SlAssets.LoadSoundCached("x3_charge");
            if (!clip) return;
            whine = SlAssets.Loop(clip, transform, 0.8f, 20f);
            whine.loop = false;
            // A shorter charge starts the whine part-way in, so its rise still lands on the shot.
            whine.time = Mathf.Clamp(clip.length - Plugin.DisruptorChargeSeconds.Value, 0f, clip.length - 0.05f);
            Destroy(whine.gameObject, clip.length + 0.5f);
        }

        /// <summary>Host: a trigger pull on the 3-X starts the charge instead of firing at once.</summary>
        [HarmonyPatch(typeof(ItemGun), nameof(ItemGun.Shoot))]
        internal static class ChargePatch
        {
            [HarmonyPrefix]
            static bool Before(ItemGun __instance, ref bool __result)
            {
                if (firing || Plugin.DisruptorChargeSeconds.Value <= 0f) return true;
                var d = __instance.GetComponent<DisruptorSounds>();
                if (!d) return true;
                if (d.chargeLeft >= 0f) { __result = true; return false; }                                   // already charging
                if (!__instance.itemBattery || __instance.itemBattery.batteryLifeInt <= 0) return true;    // the game's empty click
                d.chargeLeft = Plugin.DisruptorChargeSeconds.Value;
                d.Send(true);
                __result = true;
                return false;
            }
        }
    }

    /// <summary>Micro H.I.D.: SL's wind-up when it starts building up.</summary>
    internal class MicroHidSounds : MonoBehaviour
    {
        ItemGun gun;
        ItemGun.State last;
        AudioSource windup;
        void Awake() { gun = GetComponent<ItemGun>(); }
        void Update()
        {
            if (!gun) return;
            var s = gun.stateCurrent;
            if (s != last)
            {
                if (s == ItemGun.State.Buildup)
                {
                    var clip = SlAssets.LoadSoundCached("hid_windup");
                    if (windup) Destroy(windup.gameObject);
                    windup = SlAssets.Loop(clip, transform, 0.8f, 20f);
                    windup.loop = false;
                    windup.pitch = clip ? Mathf.Clamp(clip.length / Mathf.Max(0.3f, gun.buildUpTime), 0.8f, 2.5f) : 1f;
                }
                else if (windup) { Destroy(windup.gameObject, 0.2f); windup = null; }
                last = s;
            }
        }
    }

    /// <summary>
    /// Jailbird: press use to charge (about a second), then you lunge forward and for a couple of seconds the next hit
    /// is a charged one: far more damage, a long stun and a big knock. Each charge costs a battery bar.
    /// Ordinary swings are the stun baton's own.
    /// </summary>
    internal class Jailbird : MonoBehaviour
    {
        PhotonView photonView;
        ItemToggle toggle;
        ItemBattery battery;
        PhysGrabObject pgo;
        HurtCollider hurt;
        Light glow;
        AudioSource run;
        ParticleSystem inward, chargeBolts, chargeOrb, heldBall, heldBolts;
        Transform head;

        // Host.
        float charging = -1f, chargedLeft;
        bool hitThisCharge;

        // Everyone.
        int phase;   // 0 idle, 1 charging, 2 charged
        float lungeLeft;   // the holder's own game: seconds of charge run left

        void Awake()
        {
            photonView = GetComponent<PhotonView>();
            toggle = GetComponent<ItemToggle>();
            battery = GetComponent<ItemBattery>();
            pgo = GetComponent<PhysGrabObject>();
        }

        void Start()
        {
            hurt = GetComponentInChildren<HurtCollider>(true);
            if (hurt) { hurt.onImpactEnemy.AddListener(HitEnemy); hurt.onImpactPlayer.AddListener(HitPlayer); }
            head = transform.Find("Swing Point") ?? transform;
            // SL's charge effect (blue stars drawn in, lightning, a shock ball), then crackling while charged.
            var c = SlFx.HidBlue;
            inward = SlFx.Make(head, "charge inward", SlFx.Inward(c, 0.3f));
            chargeBolts = SlFx.Make(head, "charge lightning", SlFx.Lightning(c, 0.3f, 14f, 0.1f));
            chargeOrb = SlFx.Make(head, "charge orb", SlFx.ShockBall(new Color(0.58f, 0.66f, 1f), 0.35f, 12f));
            heldBall = SlFx.Make(head, "charged ball", SlFx.ShockBall(c, 0.4f, 14f));
            heldBolts = SlFx.Make(head, "charged lightning", SlFx.Lightning(new Color(0.74f, 0.85f, 1f), 0.3f, 16f, 0.1f));
            foreach (var ps in new[] { inward, chargeBolts, chargeOrb, heldBall, heldBolts }) SlFx.Set(ps, false);
            glow = new GameObject("Jailbird Glow").AddComponent<Light>();
            glow.transform.SetParent(head, false);
            glow.type = LightType.Point; glow.range = 2.5f; glow.color = new Color(0.45f, 0.7f, 1f); glow.intensity = 0f;
        }

        float Bar => battery ? 100f / Mathf.Max(1, battery.batteryBars) : 0f;

        void Update()
        {
            if (glow) glow.intensity = Mathf.MoveTowards(glow.intensity, phase == 2 ? 3f : phase == 1 ? 1.2f : 0f, Time.deltaTime * 8f);
            SlFx.Set(inward, phase == 1); SlFx.Set(chargeBolts, phase == 1); SlFx.Set(chargeOrb, phase == 1);
            SlFx.Set(heldBall, phase == 2); SlFx.Set(heldBolts, phase == 2);
            Lunge();
            if (!SemiFunc.IsMasterClientOrSingleplayer()) return;

            if (toggle && toggle.toggleState)
            {
                var p = SemiFunc.PlayerAvatarGetFromPhotonID(toggle.playerTogglePhotonID);
                toggle.ToggleItem(false);
                if (p && phase == 0)
                {
                    if (battery && battery.batteryLife < Bar - 0.5f) Phase(3, p.photonView.ViewID);   // "no charge" click
                    else { charging = Plugin.JailbirdChargeTime.Value; Phase(1, p.photonView.ViewID); }
                }
            }
            if (phase == 1 && (charging -= Time.deltaTime) <= 0f)
            {
                chargedLeft = 2.2f; hitThisCharge = false;
                if (battery) battery.batteryLife = Mathf.Max(0f, battery.batteryLife - Bar);
                var holder = pgo && pgo.playerGrabbing.Count > 0 ? pgo.playerGrabbing[0].playerAvatar : null;
                Phase(2, holder ? holder.photonView.ViewID : -1);
            }
            if (phase == 2 && ((chargedLeft -= Time.deltaTime) <= 0f || hitThisCharge)) Phase(0, -1);
        }

        void Phase(int p, int playerViewId)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(PhaseRPC), RpcTarget.All, p, playerViewId);
            else PhaseRPC(p, playerViewId);
        }

        [PunRPC]
        public void PhaseRPC(int p, int playerViewId, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (p == 3) { SlAssets.Play(SlAssets.LoadSoundCached("jb_nocharge"), transform.position, transform, 0.7f, 10f); return; }
            if (run && p != 2) { Destroy(run.gameObject); run = null; }
            if (p == 1) SlAssets.Play(SlAssets.LoadSoundCached("jb_charge_start"), transform.position, transform, 0.9f, 15f);
            if (p == 2)
            {
                run = SlAssets.Loop(SlAssets.LoadSoundCached("jb_charge_run"), transform, 0.8f, 15f);
                // The one holding it charges forward (see Lunge).
                var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewId);
                if (player && player.isLocal) lungeLeft = Plugin.JailbirdLungeSeconds.Value;
            }
            if (p == 2) localHit = false;
            else lungeLeft = 0f;
            if (p == 0 && phase == 2 && !hitLanded) SlAssets.Play(SlAssets.LoadSoundCached("jb_discard"), transform.position, transform, 0.6f, 12f);
            hitLanded = false;
            phase = p;
        }

        bool hitLanded;

        /// <summary>The holder's own game: a sustained charge run, steered by where you look. It ends the moment the hit
        /// lands, you let go or you're knocked over.</summary>
        void Lunge()
        {
            if (lungeLeft <= 0f) { if (running == this) running = null; return; }
            lungeLeft -= Time.deltaTime;
            var pc = PlayerController.instance;
            var me = pc ? pc.playerAvatarScript : null;
            if (!pc || !me || me.isDisabled || me.isTumbling || !pgo || !pgo.grabbedLocal) { lungeLeft = 0f; running = null; return; }
            Vector3 dir = (Camera.main ? Camera.main.transform : me.transform).forward; dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) runDir = dir.normalized;
            running = this;
        }

        static Jailbird running;   // the local player's charge in progress
        static Vector3 runDir;

        /// <summary>
        /// The game's movement pulls your velocity back toward walking speed every physics step, so a push of its own
        /// (MoveForce) goes a different distance depending on what else is going on (far in the shop, barely at all in
        /// levels). So the charge sets the velocity itself, after the game's movement has run.
        /// </summary>
        [HarmonyPatch(typeof(PlayerController), "FixedUpdate")]
        internal static class LungePatch
        {
            [HarmonyPostfix]
            static void After(PlayerController __instance)
            {
                if (!running || running.lungeLeft <= 0f || __instance != PlayerController.instance || !__instance.rb || __instance.rb.isKinematic) return;
                var rb = __instance.rb;
                Vector3 v = runDir * Plugin.JailbirdLunge.Value;
                rb.linearVelocity = new Vector3(v.x, Mathf.Min(rb.linearVelocity.y, 2f), v.z);
            }
        }

        void HitEnemy()
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || phase != 2 || hitThisCharge || !hurt) return;
            var e = hurt.onImpactEnemyEnemy;
            if (!e) return;
            hitThisCharge = true;
            Vector3 dir = (e.transform.position - transform.position); dir.y = 0f; dir = dir.normalized;
            if (e.HasHealth && e.Health) e.Health.Hurt(Plugin.JailbirdEnemyDamage.Value, dir);
            if (e.HasStateStunned && e.StateStunned) e.StateStunned.Set(Plugin.JailbirdStun.Value);
            if (e.Rigidbody && e.Rigidbody.rb) e.Rigidbody.rb.AddForce((dir + Vector3.up * 0.4f) * 25f, ForceMode.Impulse);
            Landed();
        }

        bool localHit;   // this game's player already took this charge's hit

        /// <summary>
        /// The game only reports a player hit on that player's own game, so the charged hit is applied there,
        /// then the host is told the charge is spent.
        /// </summary>
        void HitPlayer()
        {
            if (phase != 2 || localHit || !hurt) return;
            var p = hurt.onImpactPlayerAvatar;
            if (!p || !p.isLocal || p.isDisabled || !p.playerHealth) return;
            localHit = true;
            p.playerHealth.Hurt(Plugin.JailbirdPlayerDamage.Value, false);
            if (p.tumble)
            {
                Vector3 dir = p.transform.position - transform.position; dir.y = 0f;
                p.tumble.TumbleRequest(true, false);
                p.tumble.TumbleOverrideTime(2f);
                p.tumble.TumbleForce((dir.normalized + Vector3.up * 0.5f) * 40f);
            }
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(PlayerHitRPC), RpcTarget.MasterClient);
            else PlayerHitRPC();
        }

        [PunRPC]
        public void PlayerHitRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || phase != 2 || hitThisCharge) return;
            hitThisCharge = true;
            Landed();
        }

        /// <summary>The game resets a melee weapon's player damage every swing (0 in levels): set the Jailbird's after it.</summary>
        [HarmonyPatch(typeof(ItemMelee), "StateSwinging")]
        internal static class SwingPatch
        {
            [HarmonyPostfix]
            static void After(ItemMelee __instance)
            {
                if (__instance.hurtCollider && __instance.GetComponent<Jailbird>())
                    __instance.hurtCollider.playerDamage = Plugin.JailbirdSwingPlayerDamage.Value;
            }
        }

        void Landed()
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(LandedRPC), RpcTarget.All);
            else LandedRPC();
        }

        [PunRPC]
        public void LandedRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            hitLanded = true;
            lungeLeft = 0f;   // the hit stops the charge
            SlAssets.Play(SlAssets.LoadSoundCached("jb_charge_swing"), transform.position, null, 1f, 20f);
            // SL's "Shock burst", "Glow burst" and "burst sparks" where it hit.
            var at = head ? head.position : transform.position;
            var ball = SlFx.ShockBall(new Color(0.58f, 0.66f, 1f), 0.9f, 0f); ball.burst = 3;
            var bolts = SlFx.Lightning(SlFx.HidBlue, 0.6f, 0f, 0.25f); bolts.burst = 5;
            SlFx.Burst(at, Quaternion.identity, 2f, ("ball", ball), ("bolts", bolts), ("sparks", SlFx.Sparks(SlFx.HidBlue, 25, 7f)), ("flash", SlFx.Flash(new Color(0.6f, 0.75f, 1f), 1f)));
            if (GameDirector.instance) GameDirector.instance.CameraImpact.ShakeDistance(6f, 3f, 10f, transform.position, 0.2f);
        }
    }
}

namespace SCPItems
{
    /// <summary>A sound when the gun is first picked up (a rack of the slide, say).</summary>
    internal class GunEquipSound : UnityEngine.MonoBehaviour
    {
        public string clip;
        PhysGrabObject pgo;
        bool was;

        void Awake() => pgo = GetComponent<PhysGrabObject>();

        void Update()
        {
            bool held = pgo && pgo.grabbed;
            if (held && !was) SlAssets.Play(SlAssets.LoadSoundCached(clip), transform.position, transform, 0.6f, 10f);
            was = held;
        }
    }

    /// <summary>
    /// COM-45: each pull of the trigger fires a burst of three. The game fires the first shot; the host follows it with
    /// two more, a moment apart, through the game's own shot (so everyone sees and hears each one).
    /// </summary>
    internal class Com45Burst : MonoBehaviour
    {
        internal const int Shots = 3;
        const float Gap = 0.08f;
        ItemGun gun; PhotonView view; ItemBattery battery;
        bool following;

        void Awake() { gun = GetComponent<ItemGun>(); view = GetComponent<PhotonView>(); battery = GetComponent<ItemBattery>(); }

        System.Collections.IEnumerator Burst()
        {
            for (int i = 1; i < Shots; i++)
            {
                yield return new WaitForSeconds(Gap);
                if (!gun || (battery && battery.batteryLife <= 0f)) yield break;
                following = true;
                if (SemiFunc.IsMultiplayer()) view.RPC("ShootRPC", RpcTarget.All);
                else gun.ShootRPC();
                following = false;
            }
        }

        [HarmonyLib.HarmonyPatch(typeof(ItemGun), nameof(ItemGun.ShootRPC))]
        internal static class Patch
        {
            [HarmonyLib.HarmonyPostfix]
            static void After(ItemGun __instance)
            {
                if (!SemiFunc.IsMasterClientOrSingleplayer()) return;
                var b = __instance.GetComponent<Com45Burst>();
                if (b && !b.following) b.StartCoroutine(b.Burst());
            }
        }
    }
}
