using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-999, the tickle monster. Level loot: a warm orange blob. Hold it and it heals you, and anyone standing close.
    /// It can't help giggling (the holder says it out loud), which monsters hear. Left alone, it hops toward hurt players.
    /// </summary>
    internal class Scp999 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp999" };
        static readonly string[] Giggles = { "hehe", "haha", "hehehe", "ha ha ha", "hee hee" };
        static AudioClip squish;

        Transform model;
        float tick, giggleIn = 8f, hopIn = 3f, wobble;

        internal static void BuildAndRegister()
        {
            squish = SlAssets.LoadSound("scp330_grab");
            var go = Build.Loot("Valuable SCP-999", Build.SmallLoot, Parts, ValuableVolume.Type.Small,
                Plugin.JellyValueMin.Value, Plugin.JellyValueMax.Value, boxGrow: 1.0f);
            Build.Feel(go, "Light++", "Strong+", null);                 // a blob of jelly (its own squish sounds)
            // Made in Blender (tools/blender_999.py): wet slime, so a glossy finish for its baked ripples to catch the light.
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = r.sharedMaterial; if (!m) continue;
                foreach (var k in new[] { "_Smoothness", "_Glossiness" }) if (m.HasProperty(k)) m.SetFloat(k, 0.72f);
            }
            Squishy(go);
            go.AddComponent<Scp999>();
            Build.RegisterLoot(go, Plugin.JellyInLevels.Value);
        }

        /// <summary>
        /// Its bumps and drops go splat, not thump: its own impact sounds (real wet squishes, CC0) in place of the potion
        /// bottle it's cloned from. Soft hits are quiet and higher, hard ones fuller and lower.
        /// </summary>
        static void Squishy(GameObject go)
        {
            var v = go.GetComponent<ValuableObject>();
            if (!v) return;
            var clips = new AudioClip[5];
            for (int i = 0; i < 5; i++) clips[i] = SlAssets.LoadSound("scp999_squish" + (i + 1));
            Sound Make(float volume, float pitch)
            {
                var s = new Sound { Sounds = clips, Volume = volume, VolumeRandom = 0.1f, Pitch = pitch, PitchRandom = 0.12f, Type = AudioManager.AudioType.MaterialImpact };
                return s;
            }
            var a = ScriptableObject.CreateInstance<PhysAudio>();
            a.name = "SCP-999 Squish";
            a.impactLight = Make(0.25f, 1.25f);
            a.impactMedium = Make(0.4f, 1.05f);
            a.impactHeavy = Make(0.55f, 0.9f);
            var old = v.audioPreset;
            a.breakLight = old ? old.breakLight : a.impactLight;
            a.breakMedium = old ? old.breakMedium : a.impactMedium;
            a.breakHeavy = old ? old.breakHeavy : a.impactHeavy;
            a.destroy = old ? old.destroy : a.impactHeavy;
            Object.DontDestroyOnLoad(a); a.hideFlags = HideFlags.HideAndDontSave;
            v.audioPreset = a;
            v.audioPresetPitch = 1f;
        }

        readonly List<PlayerAvatar> nearHurt = new List<PlayerAvatar>();   // host: hurt players it can reach, from the last tick

        protected override void Awake()
        {
            base.Awake();
            model = transform.Find("SL Model");
        }

        protected override void Update()
        {
            base.Update();
            Jiggle();
            if (!IsHost || !SemiFunc.RunIsLevel() || !physGrabObject) return;

            var holders = new List<PlayerAvatar>();
            foreach (var g in physGrabObject.playerGrabbing) if (g && g.playerAvatar && !holders.Contains(g.playerAvatar)) holders.Add(g.playerAvatar);

            if ((tick -= Time.deltaTime) <= 0f)
            {
                tick = 1f;
                nearHurt.Clear();
                foreach (var p in SemiFunc.PlayerGetList())
                {
                    if (!p || p.isDisabled || p.deadSet || !p.playerHealth || p.playerHealth.health >= p.playerHealth.maxHealth) continue;
                    if (holders.Contains(p)) p.playerHealth.HealOther(Plugin.JellyHealHeld.Value, false);   // every second: no flash each time
                    else if (Vector3.Distance(p.transform.position, transform.position) < Plugin.JellyRange.Value && Sees(p))
                    {
                        p.playerHealth.HealOther(Plugin.JellyHealNear.Value, false);
                        nearHurt.Add(p);
                    }
                }
            }

            // Whoever it's tickling: anyone holding it, and anyone hurt close enough for it to heal (the latter
            // checked with the heals, once a second: it needs line-of-sight rays).
            var tickled = new List<PlayerAvatar>(holders);
            nearHurt.RemoveAll(p => !p || p.isDisabled || p.deadSet);
            foreach (var p in nearHurt) if (!tickled.Contains(p)) tickled.Add(p);
            if (holders.Count > 0) hopIn = 3f;
            if (tickled.Count > 0)
            {
                if ((giggleIn -= Time.deltaTime) > 0f) { if (holders.Count > 0) return; }
                else
                {
                giggleIn = Random.Range(Plugin.JellyGiggleSeconds.Value * 0.6f, Plugin.JellyGiggleSeconds.Value * 1.4f);
                var who = tickled[Random.Range(0, tickled.Count)];
                int line = Random.Range(0, Giggles.Length);
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(GiggleRPC), RpcTarget.All, who.photonView.ViewID, line);
                else GiggleRPC(who.photonView.ViewID, line);
                SemiFunc.EnemyInvestigate(transform.position, Plugin.JellyGiggleHeard.Value);
                if (holders.Count > 0) return;
                }
            }
            else giggleIn = Mathf.Max(giggleIn, 3f);
            if (holders.Count > 0) return;
            if ((hopIn -= Time.deltaTime) <= 0f) { hopIn = Random.Range(2f, 3.5f); Hop(); }
        }

        /// <summary>Host: nothing solid between it and the player's chest (a box it's shut in, a wall, a door).</summary>
        bool Sees(PlayerAvatar p)
        {
            Vector3 from = transform.position + Vector3.up * 0.1f, to = p.transform.position + Vector3.up * 0.9f;
            foreach (var hit in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), SemiFunc.LayerMaskGetVisionObstruct(), QueryTriggerInteraction.Ignore))
            {
                var c = hit.collider;
                if (c.transform.IsChildOf(transform)) continue;                                // itself
                // Players never block it, the one it's looking at included. The local player's body collider belongs
                // to PlayerController, not PlayerAvatar, so it needs its own check (missing it stopped the near-heal
                // for the host). Same as the game's own checks: tagged "Player", or under a PlayerController.
                if (c.CompareTag("Player") || c.GetComponentInParent<PlayerController>() || c.GetComponentInParent<PlayerAvatar>() || c.GetComponentInParent<PlayerTumble>()) continue;
                return false;
            }
            return true;
        }

        /// <summary>Host: a little hop toward the nearest hurt player, if one is near and it's resting.</summary>
        void Hop()
        {
            var rb = physGrabObject.rb;
            if (!rb || rb.isKinematic || rb.linearVelocity.sqrMagnitude > 0.05f) return;
            // Not out of a cart, the truck or an extraction point (like the other creatures).
            if (physGrabObject.impactDetector && physGrabObject.impactDetector.inCart) return;
            var room = physGrabObject.roomVolumeCheck;
            if (room && (room.inTruck || room.inExtractionPoint)) return;
            PlayerAvatar best = null; float bestD = Plugin.JellyHopRange.Value;
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p.isDisabled || p.deadSet || !p.playerHealth || p.playerHealth.health >= p.playerHealth.maxHealth) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d < bestD && d > 1.2f && Sees(p)) { bestD = d; best = p; }
            }
            if (!best) return;
            Vector3 flat = best.transform.position - transform.position; flat.y = 0f;
            physGrabObject.OverrideIndestructible(2f);
            rb.AddForce(flat.normalized * 1.4f + Vector3.up * 2.6f, ForceMode.VelocityChange);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(HopRPC), RpcTarget.All);
            else HopRPC();
        }

        [PunRPC]
        public void HopRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            wobble = 1f;
            SlAssets.Play(squish, transform.position, transform, 0.6f, 10f);
        }

        [PunRPC]
        public void GiggleRPC(int holder, int line, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            wobble = 1f;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(holder);
            if (p && p.isLocal) p.ChatMessageSend(Giggles[Mathf.Clamp(line, 0, Giggles.Length - 1)]);
        }

        // ---- Floppy jelly (every game, looks only: the grab box stays rigid) ----
        // Three invisible bones up its middle (base, belly, top), each on a soft spring. The game's skinning bends the
        // model with them (off the main thread), so it wobbles for next to nothing: it used to reshape every point
        // of the model by hand each frame.
        Transform meshT;
        readonly Transform[] bones = new Transform[3];
        readonly Vector3[] rest = new Vector3[3], bd = new Vector3[3], bv = new Vector3[3];
        SkinnedMeshRenderer skin;
        Mesh jellyMesh;
        Vector3 lastPos, lastVel;
        float size, height, phase;
        bool jellyReady;

        void SetupJelly()
        {
            jellyReady = true;
            if (!model) return;
            var filter = model.GetComponentInChildren<MeshFilter>();
            var mr = filter ? filter.GetComponent<MeshRenderer>() : null;
            if (!filter || !filter.sharedMesh || !mr) return;
            meshT = filter.transform;
            var src = filter.sharedMesh;
            var b = src.bounds;
            size = Mathf.Max(0.05f, b.size.magnitude * 0.5f);
            height = Mathf.Max(0.02f, b.size.y);

            // Bones at the bottom, middle and top of the blob.
            for (int i = 0; i < 3; i++)
            {
                rest[i] = new Vector3(b.center.x, b.min.y + height * 0.5f * i, b.center.z);
                var bone = new GameObject("Jelly Bone " + i).transform;
                bone.SetParent(meshT, false);
                bone.localPosition = rest[i];
                bones[i] = bone;
            }

            // Each point follows the bones by its height: the bottom with the base, the top with the top bone.
            jellyMesh = Instantiate(src);
            var verts = src.vertices;
            var weights = new BoneWeight[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                float h = Mathf.Clamp01((verts[i].y - b.min.y) / height) * 2f;   // 0 base .. 1 belly .. 2 top
                var w = new BoneWeight();
                if (h <= 1f) { w.boneIndex0 = 0; w.weight0 = 1f - Mathf.SmoothStep(0f, 1f, h); w.boneIndex1 = 1; w.weight1 = 1f - w.weight0; }
                else { w.boneIndex0 = 1; w.weight0 = 1f - Mathf.SmoothStep(0f, 1f, h - 1f); w.boneIndex1 = 2; w.weight1 = 1f - w.weight0; }
                weights[i] = w;
            }
            jellyMesh.boneWeights = weights;
            jellyMesh.bindposes = new[] { Matrix4x4.Translate(-rest[0]), Matrix4x4.Translate(-rest[1]), Matrix4x4.Translate(-rest[2]) };

            var go = new GameObject("Jelly Skin");
            go.layer = meshT.gameObject.layer;
            go.transform.SetParent(meshT, false);
            skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = jellyMesh;
            skin.sharedMaterials = mr.sharedMaterials;
            skin.shadowCastingMode = mr.shadowCastingMode;
            skin.receiveShadows = mr.receiveShadows;
            skin.bones = bones;
            skin.rootBone = bones[0];
            var lb = new Bounds(b.center - rest[0], b.size);   // in the base bone's space, with room to wobble
            lb.Expand(size);
            skin.localBounds = lb;
            mr.enabled = false;   // the skinned copy draws it now
            phase = Random.value * 10f;
            lastPos = transform.position;
        }

        void Jiggle()
        {
            if (!jellyReady) SetupJelly();
            if (!skin) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);

            // How the blob is being moved (from its position, so it works on every game, not just the host's).
            Vector3 vel = (transform.position - lastPos) / dt;
            Vector3 acc = Vector3.ClampMagnitude((vel - lastVel) / dt, 80f);
            lastPos = transform.position; lastVel = vel;
            Vector3 accL = meshT.InverseTransformVector(acc), gravL = meshT.InverseTransformVector(Physics.gravity);

            bool held = physGrabObject && physGrabObject.playerGrabbing.Count > 0;
            // What holds it still: the grab point while held, the floor (its base) otherwise.
            Vector3 anchor = rest[0];
            if (held)
                foreach (var g in physGrabObject.playerGrabbing)
                    if (g && g.physGrabPoint) { anchor = meshT.InverseTransformPoint(g.physGrabPoint.position); break; }

            // Soft: it lags, overshoots and sloshes. Held, it sags under its own weight.
            float k = held ? 28f : 45f, damp = held ? 2.2f : 2.8f;
            if (wobble > 0.5f) { var kick = Random.onUnitSphere * 1.2f * wobble * size; bv[1] += kick; bv[2] += kick * 1.6f; wobble = 0.45f; }   // a giggle or hop shakes it
            wobble = Mathf.MoveTowards(wobble, 0f, dt);
            phase += dt;

            for (int i = 0; i < 3; i++)
            {
                // The further a bone is from what holds it, the more it moves.
                float free = Mathf.Clamp01(Vector3.Distance(rest[i], anchor) / height);
                if (free < 0.02f) { bd[i] = Vector3.zero; bv[i] = Vector3.zero; bones[i].localPosition = rest[i]; continue; }
                Vector3 force = (-accL * 0.22f + (held ? gravL * 0.3f : Vector3.zero)) * free;
                float kk = k * (i == 2 ? 0.8f : 1f);
                bv[i] += (force - kk * bd[i] - damp * bv[i]) * dt;
                bd[i] = Vector3.ClampMagnitude(bd[i] + bv[i] * dt, size * 0.5f * free);
                // At rest it never quite stops: a slow, lazy wobble.
                Vector3 idle = held ? Vector3.zero : new Vector3(Mathf.Sin(phase * 1.7f) * 0.012f, Mathf.Sin(phase * 2.3f) * 0.03f, Mathf.Cos(phase * 1.3f) * 0.012f) * height * free;
                bones[i].localPosition = rest[i] + bd[i] + idle;
            }

            // Squash and stretch: when the top sinks, the belly bulges out (and thins when it stretches).
            float squash = Mathf.Clamp((rest[2].y - bones[2].localPosition.y) / height, -0.4f, 0.4f);
            float wide = 1f + squash * 0.9f;
            bones[1].localScale = new Vector3(wide, 1f, wide);
        }

        void OnDestroy() { if (jellyMesh) Destroy(jellyMesh); }   // its own skinned copy of the mesh
    }

    /// <summary>
    /// SCP-294, the coffee machine. An extra in some levels (big and heavy, like SCP-914). Say what you want in chat
    /// near it, then stand an empty SCP-294 cup on its drip tray (or hold it there). Ask for nothing and you get a surprise.
    /// </summary>
    internal class Scp294 : HeldLoot
    {
        internal static PrefabRef Prefab;
        /// <summary>Mod Test Kit's MISC tab: put one against the wall you face.</summary>
        internal static string SpawnForTest() => LevelExtras.PlaceForTest(Prefab, new Vector3(0.58f, 1.12f, 0.53f), "SCP-294");
        internal static readonly string[] Parts = { "scp294" };
        static readonly List<Scp294> live = new List<Scp294>();
        static AudioClip pour, beep;

        // The model is built at x -0.4..0.4, y 0..1.6 and exported U times bigger (about 1.12 x 2.24 m, under REPO's
        // narrowest doorway). Numbers below are in the build units, times U. Model space is centred on its bounds; the
        // tray sticks out of the front, so everything shifts back by 0.07.
        // The cup alcove is a real recess: x -0.04..0.28, y 0.47..0.77, z 0.03..0.23. The nozzle hangs from its ceiling.
        const float U = 1.4f;
        static readonly Vector3 Tray = new Vector3(0.12f, 0.4725f, 0.2f) * U;
        static readonly Vector3 Spout = new Vector3(0.12f, 0.6f, 0.14f) * U, SpoutHalf = new Vector3(0.15f, 0.13f, 0.12f) * U;
        static readonly Vector3 Nozzle = new Vector3(0.12f, 0.692f, 0.12f) * U;
        LineRenderer stream;
        float streamLeft;

        int order = -1;
        float orderAt, cupFor, scan, busy;

        internal static void BuildAndRegister()
        {
            pour = SlAssets.LoadSound("scp244_emit"); beep = SlAssets.LoadSound("scp1576_on");
            var go = Build.Loot("Valuable SCP-294", Build.BigLoot, Parts, ValuableVolume.Type.Big,
                Plugin.CoffeeValueMin.Value, Plugin.CoffeeValueMax.Value);
            Build.Feel(go, "Heavy++", "Strong+", "Metal Hollow Big"); // a vending machine
            var box = Build.LastBox;
            // Solid all round the alcove, open inside it, so a cup can be pushed in under the nozzle.
            CandyValuables.FitBox(box, new Bounds(new Vector3(0f, 0.235f, -0.07f) * U, new Vector3(0.8f, 0.47f, 0.6f) * U), 1f);
            Scp914.Wall(box, new Vector3(0f, 1.185f, -0.07f) * U, new Vector3(0.8f, 0.83f, 0.6f) * U);     // above
            Scp914.Wall(box, new Vector3(0f, 0.62f, -0.17f) * U, new Vector3(0.8f, 0.3f, 0.4f) * U);       // behind
            Scp914.Wall(box, new Vector3(-0.22f, 0.62f, 0.13f) * U, new Vector3(0.36f, 0.3f, 0.2f) * U);   // left
            Scp914.Wall(box, new Vector3(0.34f, 0.62f, 0.13f) * U, new Vector3(0.12f, 0.3f, 0.2f) * U);    // right
            Scp914.Wall(box, Tray, new Vector3(0.34f, 0.025f, 0.34f) * U);
            go.AddComponent<Scp294>();
            Prefab = Build.RegisterLoot(go, false);
        }

        void OnEnable() => live.Add(this);
        void OnDisable() => live.Remove(this);

        /// <summary>Host: someone said something in chat. The nearest machine within reach takes it as an order.</summary>
        internal static void Heard(PlayerAvatar who, string message)
        {
            if (!who || who.isDisabled || string.IsNullOrEmpty(message) || !SemiFunc.IsMasterClientOrSingleplayer()) return;
            Scp294 near = null; float best = Plugin.CoffeeOrderRange.Value;
            foreach (var m in live)
            {
                if (!m) continue;
                float d = Vector3.Distance(m.transform.position, who.transform.position);
                if (d < best) { best = d; near = m; }
            }
            if (!near) return;
            int drink = Drinks.Parse(message);
            if (drink < 0)
            {
                if (message.ToLowerInvariant().Contains("cup of")) near.Say("SCP-294: OUT OF RANGE");
                return;
            }
            near.order = drink; near.orderAt = Time.time;
            near.Say("SCP-294: " + Drinks.Names[drink].ToUpperInvariant() + ". Place a cup.");
            if (SemiFunc.IsMultiplayer()) near.photonView.RPC(nameof(BeepRPC), RpcTarget.All);
            else near.BeepRPC();
        }

        protected override void Update()
        {
            base.Update();
            if (!IsHost || !SemiFunc.RunIsLevel()) return;
            if (busy > 0f) { busy -= Time.deltaTime; return; }
            if ((scan -= Time.deltaTime) > 0f) return;
            scan = 0.25f;
            Cup294 cup = null;
            foreach (var c in Physics.OverlapBox(transform.TransformPoint(Spout), SpoutHalf, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                var found = c.GetComponentInParent<Cup294>();
                if (found && found.Empty) { cup = found; break; }
            }
            cupFor = cup ? cupFor + 0.25f : 0f;
            if (!cup || cupFor < 1.5f) return;
            cupFor = 0f; busy = 3f;
            int drink = order >= 0 && Time.time - orderAt < 60f ? order : Drinks.Random();
            order = -1;
            cup.HostFill(drink);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(PourRPC), RpcTarget.All, drink);
            else PourRPC(drink);
        }

        [PunRPC]
        public void BeepRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SlAssets.Play(beep, transform.position, transform, 0.5f, 10f);
        }

        [PunRPC]
        public void PourRPC(int drink, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SlAssets.Play(pour, transform.TransformPoint(Nozzle), transform, 0.7f, 12f);
            // A thin stream from the nozzle down into the cup.
            if (!stream)
            {
                var g = new GameObject("SCP-294 stream");
                g.transform.SetParent(transform, false);
                stream = g.AddComponent<LineRenderer>();
                stream.useWorldSpace = false; stream.positionCount = 2;
                stream.startWidth = 0.012f; stream.endWidth = 0.008f;
                stream.numCapVertices = 3;
                stream.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                stream.material = new Material(Shader.Find("Sprites/Default"));
            }
            var c = Drinks.Colours[Mathf.Clamp(drink, 0, Drinks.Colours.Length - 1)];
            stream.startColor = stream.endColor = new Color(c.r, c.g, c.b, 0.9f);
            stream.SetPosition(0, Nozzle);
            stream.SetPosition(1, new Vector3(Nozzle.x, 0.5f * U, Nozzle.z));
            stream.enabled = true;
            streamLeft = 1.4f;
        }

        void LateUpdate()
        {
            if (!stream || !stream.enabled) return;
            if ((streamLeft -= Time.deltaTime) <= 0f) stream.enabled = false;
        }

        /// <summary>Every game hears chat; the host takes orders from it.</summary>
        [HarmonyPatch(typeof(PlayerAvatar), "ChatMessageSpeak")]
        internal static class ChatPatch
        {
            [HarmonyPostfix]
            static void After(PlayerAvatar __instance, string _message)
            {
                try { Heard(__instance, _message); } catch (System.Exception e) { Plugin.Log.LogWarning("SCP-294 order: " + e.Message); }
            }
        }

        void OnDestroy() { if (stream && stream.sharedMaterial) Destroy(stream.sharedMaterial); }
    }

    /// <summary>What SCP-294 can pour, and what each does to whoever drinks it.</summary>
    internal static class Drinks
    {
        internal const int Coffee = 0, Cocoa = 1, Tea = 2, Cola = 3, Water = 4, Helium = 5, Nitrogen = 6, AntiGravity = 7, Acid = 8;
        internal static readonly string[] Names = { "Coffee", "Hot chocolate", "Tea", "Cola", "Water", "Liquid helium", "Liquid nitrogen", "Anti-gravity", "Acid" };
        internal static readonly Color[] Colours =
        {
            new Color(0.3f, 0.17f, 0.08f), new Color(0.42f, 0.24f, 0.14f), new Color(0.65f, 0.4f, 0.12f), new Color(0.2f, 0.08f, 0.04f),
            new Color(0.75f, 0.88f, 0.95f), new Color(0.85f, 0.7f, 0.95f), new Color(0.85f, 0.95f, 1f), new Color(0.3f, 0.95f, 0.85f),
            new Color(0.55f, 0.95f, 0.15f),
        };
        static readonly float[] Weights = { 3f, 2f, 2f, 2f, 1.5f, 1.5f, 1f, 1f, 0.4f };
        static readonly string[][] Words =
        {
            new[] { "coffee", "latte", "espresso", "cappuccino", "mocha", "americano" },
            new[] { "hot chocolate", "cocoa", "chocolate" },
            new[] { "tea", "chai" },
            new[] { "cola", "coke", "soda", "pepsi" },
            new[] { "water" },
            new[] { "helium" },
            new[] { "nitrogen", "ice" },
            new[] { "anti-grav", "antigrav", "anti grav", "gravity", "space" },
            new[] { "acid" },
        };

        /// <summary>The drink a chat line asks for, or -1. Longer matches win ("hot chocolate" over "chocolate"; "iced tea" is tea, not ice).</summary>
        internal static int Parse(string message)
        {
            string m = " " + message.ToLowerInvariant() + " ";
            int best = -1, bestLen = 0;
            for (int d = 0; d < Words.Length; d++)
                foreach (var w in Words[d])
                {
                    int i = m.IndexOf(w, System.StringComparison.Ordinal);
                    if (i < 0) continue;
                    bool startOk = !char.IsLetter(m[i - 1]);
                    bool endOk = i + w.Length >= m.Length || !char.IsLetter(m[i + w.Length]) || w == "ice";
                    if (w == "ice" && i + 3 < m.Length && m[i + 3] == 'd') continue;   // "iced ..."
                    if (startOk && endOk && w.Length > bestLen) { best = d; bestLen = w.Length; }
                }
            return best;
        }

        internal static int Random()
        {
            float total = 0f; foreach (var w in Weights) total += w;
            float r = UnityEngine.Random.value * total;
            for (int i = 0; i < Weights.Length; i++) { if ((r -= Weights[i]) <= 0f) return i; }
            return Coffee;
        }

        /// <summary>Host: the health side of a drink.</summary>
        internal static void HostEffect(PlayerAvatar p, int d)
        {
            if (!p || !p.playerHealth) return;
            switch (d)
            {
                case Coffee: p.playerHealth.HealOther(10, true); break;
                case Cocoa: p.playerHealth.HealOther(25, true); break;
                case Tea: p.playerHealth.HealOther(15, true); break;
                case Nitrogen: p.playerHealth.HurtOther(Plugin.CoffeeNitrogenDamage.Value, p.transform.position, false); break;
                case Acid: p.playerHealth.HurtOther(Plugin.CoffeeAcidDamage.Value, p.transform.position, false); break;
            }
        }

        /// <summary>The drinker's own game: how it feels.</summary>
        internal static void LocalEffect(int d)
        {
            var pc = PlayerController.instance;
            if (!pc) return;
            DrinkFx.Get();
            switch (d)
            {
                case Coffee: DrinkFx.fast = Mathf.Max(DrinkFx.fast, 30f); DrinkFx.fastMult = 1.2f; break;
                case Cola: DrinkFx.fast = Mathf.Max(DrinkFx.fast, 20f); DrinkFx.fastMult = 1.35f; break;
                case Helium: DrinkFx.pitch = 45f; break;
                case Nitrogen:
                    DrinkFx.slow = 15f;
                    if (GameDirector.instance) GameDirector.instance.CameraShake.Shake(3f, 0.5f);
                    break;
                case AntiGravity: pc.AntiGravity(12f); break;
                case Acid: if (GameDirector.instance) GameDirector.instance.CameraImpact.Shake(6f, 0.3f); break;
            }
        }
    }

    /// <summary>The drinker's lasting drink effects.</summary>
    internal class DrinkFx : MonoBehaviour
    {
        static DrinkFx instance;
        static LevelGenerator level;
        internal static float fast, fastMult = 1.2f, slow, pitch;

        internal static DrinkFx Get()
        {
            if (!instance) { var go = new GameObject("SCPItems Drinks"); DontDestroyOnLoad(go); instance = go.AddComponent<DrinkFx>(); }
            return instance;
        }

        void Update()
        {
            var pc = PlayerController.instance;
            var me = pc ? pc.playerAvatarScript : null;
            float dt = Time.deltaTime;
            if (level != LevelGenerator.Instance) { level = LevelGenerator.Instance; fast = slow = pitch = 0f; }   // a new level: drinks wear off
            if (!pc || !me || me.isDisabled) { fast = slow = pitch = 0f; return; }
            if (pitch > 0f) { pitch -= dt; pc.OverrideVoicePitch(1.8f, 0.2f, 0.5f, 0.2f); }
            if (slow > 0f) { slow -= dt; pc.OverrideSpeed(0.5f, 0.2f); }
            else if (fast > 0f) { fast -= dt; pc.OverrideSpeed(fastMult, 0.2f); pc.EnergyCurrent = Mathf.Max(pc.EnergyCurrent, pc.EnergyStart * 0.5f); }
        }
    }

    /// <summary>A paper cup for SCP-294 (a cheap shop item). Fill it at the machine, then use it to drink.</summary>
    internal class Cup294 : UseItem
    {
        internal const string PrefabName = "Item SCP 294 Cup";
        internal static readonly string[] Parts = { "scp294_cup", "scp294_drink" };
        // Sized to the machine (built U = 1.4 times up): about 0.19 m tall, under the nozzle with room to spare.
        internal const float CupScale = 1.3f * 1.4f;
        static AudioClip gulp;

        int drink = -1;
        Renderer liquid;

        internal bool Empty => drink < 0;
        protected override string Label => "SCP-294 cup";
        protected override bool Reusable => true;
        protected override float Cooldown => 1.5f;

        internal static void BuildAndRegister()
        {
            gulp = SlAssets.LoadSound("scp207_use");
            var go = Build.ShopItem(PrefabName, "SCP-294 Cup", "A paper cup. Fill it at SCP-294: say what you'd like near the machine, then stand the cup on its tray.",
                SemiFunc.itemType.healthPack, Plugin.CupPriceMin.Value, Plugin.CupPriceMax.Value, Parts, scale: CupScale);
            // One in the shop at most, and none while the team already owns one: the shop stocks an item up to this
            // number less how many are owned.
            var item = go.GetComponent<ItemAttributes>().item;
            item.maxAmountInShop = 1;
            item.maxAmount = Mathf.Max(item.maxAmount, 1);
            go.AddComponent<Cup294>();
            Build.Register(go, "SCP-294 cup");
        }

        protected override void Awake()
        {
            base.Awake();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.gameObject.name == "scp294_drink") liquid = r;
            Show();
        }

        void Show()
        {
            if (!liquid) return;
            liquid.enabled = drink >= 0;
            if (drink < 0) return;
            var mat = liquid.material;   // (a copy, made on first use)
            tinted = true;
            foreach (var p in new[] { "_BaseColor", "_Color", "_AlbedoColor" })
                if (mat.HasProperty(p)) mat.SetColor(p, Drinks.Colours[drink]);
        }

        /// <summary>Host: the machine poured something in.</summary>
        internal void HostFill(int d)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(FillRPC), RpcTarget.All, d);
            else FillRPC(d);
        }

        [PunRPC]
        public void FillRPC(int d, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            drink = Mathf.Clamp(d, 0, Drinks.Names.Length - 1);
            Show();
        }

        protected override bool HostUse(PlayerAvatar player, out int data)
        {
            data = drink;
            if (drink < 0) { Tell(player, "The cup is empty. Fill it at SCP-294."); return false; }
            Drinks.HostEffect(player, drink);
            return true;
        }

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            drink = -1;
            Show();
            SlAssets.Play(gulp, player.transform.position, player.transform, 0.9f);
            if (!player.isLocal || data < 0 || data >= Drinks.Names.Length) return;
            if (ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, Drinks.Names[data]);
            Drinks.LocalEffect(data);
        }

        bool tinted;
        void OnDestroy() { if (liquid && liquid.sharedMaterial && tinted) Destroy(liquid.sharedMaterial); }   // tinted per drink: its own copy
    }

    /// <summary>
    /// SCP-714, the jaded ring. A shop item: while it's in your inventory (or in your hands) you're shielded from a lot of
    /// anomalies, but you tire quickly: your sprint bar only fills part way.
    /// </summary>
    internal class Scp714 : MonoBehaviour
    {
        internal const string PrefabName = "Item SCP 714";
        internal static readonly string[] Parts = { "scp714" };
        static readonly List<Scp714> rings = new List<Scp714>();   // every game

        ItemEquippable equippable;
        PhysGrabObject physGrabObject;

        internal static void BuildAndRegister()
        {
            var go = Build.ShopItem(PrefabName, "SCP-714", "A jade ring. Keep it on you and a lot of strange things can't touch you. It makes you terribly tired, though.",
                SemiFunc.itemType.tool, Plugin.RingPriceMin.Value, Plugin.RingPriceMax.Value, Parts, scale: 2.5f);
            var impact = go.GetComponent<PhysGrabObjectImpactDetector>();
            if (impact) { impact.destroyDisable = true; impact.indestructibleBreakEffects = false; }   // a jade ring doesn't break
            go.AddComponent<Scp714>();
            Build.Register(go, "SCP-714");
        }

        ItemToggle toggle;

        void Awake()
        {
            equippable = GetComponent<ItemEquippable>();
            physGrabObject = GetComponent<PhysGrabObject>();
            toggle = GetComponent<ItemToggle>();
            rings.Add(this);
        }

        // Nothing to use: no [E] prompt and no toggling (the base health pack's toggle stays only for the inventory's sake).
        void Update() { if (toggle && !toggle.disabled) toggle.disabled = true; }

        void OnDestroy() => rings.Remove(this);

        /// <summary>Is p carrying a ring: in an inventory slot, or in their hands. True on every game.</summary>
        internal static bool Wearing(PlayerAvatar p)
        {
            if (!p || p.isDisabled) return false;
            for (int i = 0; i < rings.Count; i++)
            {
                var r = rings[i];
                if (!r) continue;
                if (r.equippable && r.equippable.IsEquipped() && r.equippable.GetOwnerPlayerAvatar() == p) return true;
                if (r.physGrabObject)
                    foreach (var g in r.physGrabObject.playerGrabbing)
                        if (g && g.playerAvatar == p) return true;
            }
            return false;
        }

        /// <summary>Your own game: carrying the ring, your sprint bar only fills to a share of its length. Right after the
        /// game's own sprint drain (FixedUpdate) and refill (Update), so it never shows more.</summary>
        [HarmonyPatch(typeof(PlayerController))]
        internal static class TiredPatch
        {
            [HarmonyPatch("Update")][HarmonyPostfix] static void AfterUpdate(PlayerController __instance) => Cap(__instance);
            [HarmonyPatch("FixedUpdate")][HarmonyPostfix] static void AfterFixed(PlayerController __instance) => Cap(__instance);

            static void Cap(PlayerController pc)
            {
                if (rings.Count == 0 || !pc || !Wearing(pc.playerAvatarScript)) return;
                float cap = pc.EnergyStart * Plugin.RingStaminaShare.Value;
                if (pc.EnergyCurrent > cap) pc.EnergyCurrent = cap;
            }
        }

        /// <summary>
        /// Our Slender Man mod, if it's installed: a ring carrier is spared his static the way god mode spares you (no static,
        /// no sanity loss). Hooked by name, so SCPItems doesn't need that mod.
        /// </summary>
        internal static void PatchSlender(Harmony harmony)
        {
            var overlay = AccessTools.TypeByName("SlenderMan.StaticOverlay");
            var getter = overlay != null ? AccessTools.PropertyGetter(overlay, "GodMode") : null;
            if (getter == null) return;
            try
            {
                harmony.Patch(getter, postfix: new HarmonyMethod(typeof(Scp714), nameof(SlenderSpared)));
                Plugin.Log.LogInfo("SCP-714: Slender Man found; ring carriers are spared his static.");
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("SCP-714: couldn't hook Slender Man's static. " + e.Message); }
        }

        static void SlenderSpared(ref bool __result) { if (!__result && Wearing(PlayerAvatar.instance)) __result = true; }

        /// <summary>The Peeper can't lock its eyes on to a ring carrier.</summary>
        [HarmonyPatch(typeof(EnemyCeilingEye), nameof(EnemyCeilingEye.OnVisionTrigger))]
        internal static class PeeperPatch
        {
            [HarmonyPrefix]
            static bool Before(EnemyCeilingEye __instance)
            {
                var e = __instance.enemy;
                return !(e && e.Vision && Wearing(e.Vision.onVisionTriggeredPlayer));
            }
        }
    }
}
