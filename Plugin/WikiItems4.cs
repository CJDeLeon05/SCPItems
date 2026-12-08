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
    /// SCP-714, the jaded ring. Level loot. Hold it and press use to put it on: you take much less damage, but you grow drowsy (slower, eyes
    /// closing) until you fall asleep where you stand. When you wake, the ring has slipped off.
    /// </summary>
    internal class Scp714 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp714" };
        static readonly Dictionary<int, Scp714> worn = new Dictionary<int, Scp714>();   // wearer view ID -> ring, every game
        static AudioClip on;

        PlayerAvatar wearer;
        bool isWorn;   // worn, even if the wearer has since left the game (wearer then reads as destroyed)

        protected override string Hint => Build.UseTag("SCP-714");

        internal static void BuildAndRegister()
        {
            on = SlAssets.LoadSound("scp268_on");
            var go = Build.Loot("Valuable SCP-714", Build.SmallLoot, Parts, ValuableVolume.Type.Tiny,
                Plugin.RingValueMin.Value, Plugin.RingValueMax.Value, boxGrow: 1.4f, scale: 2.5f);
            Build.Feel(go, "Light", "Strong+", "Ceramic Small");        // a jade ring
            go.AddComponent<Scp714>();
            Build.RegisterLoot(go, Plugin.RingInLevels.Value);
        }

        internal static bool Wearing(PlayerAvatar p) => p && p.photonView && worn.TryGetValue(p.photonView.ViewID, out var r) && r;

        protected override void HostWork(PlayerAvatar player)
        {
            if (wearer || Wearing(player)) return;
            // Anyone else holding it lets go too (the host may release anyone's grab, as the game does).
            foreach (var g in new List<PhysGrabber>(physGrabObject.playerGrabbing))
                if (g && g.playerAvatar != player) g.OverrideGrabRelease(photonView.ViewID, 1f);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(PutOnRPC), RpcTarget.All, player.photonView.ViewID);
            else PutOnRPC(player.photonView.ViewID);
        }

        [PunRPC]
        public void PutOnRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!player) return;
            wearer = player; isWorn = true;
            worn[player.photonView.ViewID] = this;
            SetVisible(false);
            SlAssets.Play(on, player.transform.position, player.transform, 0.6f);
            if (!player.isLocal) return;
            if (player.physGrabber)
            {
                if (SemiFunc.IsMultiplayer()) player.physGrabber.OverrideGrabRelease(photonView.ViewID, 1f);
                else player.physGrabber.ReleaseObject(photonView.ViewID, 1f);
            }
            Drowsy.Begin(this);
            if (ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "SCP-714: you feel safe. And tired.");
        }

        void SetVisible(bool v)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.transform.parent && r.transform.parent.name == "SL Model") r.enabled = v;
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = v;
        }

        /// <summary>Host: while it's worn, it travels with the wearer (hidden, out of reach).</summary>
        void FixedUpdate()
        {
            if (!isWorn || !IsHost || !physGrabObject || !physGrabObject.rb) return;
            if (!wearer || wearer.isDisabled || wearer.deadSet) { TakeOff(); return; }   // left the game, or died
            physGrabObject.OverrideKinematic(0.3f);
            physGrabObject.OverrideIndestructible(0.3f);
            Vector3 at = wearer.transform.position + Vector3.up * 0.4f;
            physGrabObject.rb.position = at;
            transform.position = at;
        }

        /// <summary>The wearer woke up: tell the host to drop the ring.</summary>
        internal void Woke()
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(WokeRPC), RpcTarget.MasterClient);
            else WokeRPC();
        }

        [PunRPC]
        public void WokeRPC(PhotonMessageInfo info = default)
        {
            // Only the wearer's own game may say they woke.
            if (SemiFunc.IsMultiplayer() && (!wearer || !wearer.photonView || info.Sender != wearer.photonView.Owner)) return;
            if (IsHost && wearer) TakeOff();
        }

        /// <summary>Host: it slips off at the wearer's feet.</summary>
        void TakeOff()
        {
            Vector3 at = wearer ? wearer.transform.position + wearer.transform.forward * 0.4f + Vector3.up * 0.3f : transform.position;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(OffRPC), RpcTarget.All, at);
            else OffRPC(at);
            physGrabObject.OverrideKinematic(0f);
            physGrabObject.Teleport(at, Quaternion.identity);
        }

        [PunRPC]
        public void OffRPC(Vector3 at, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (wearer && wearer.photonView) worn.Remove(wearer.photonView.ViewID);
            if (wearer && wearer.isLocal) Drowsy.Stop(this);
            wearer = null; isWorn = false;
            SetVisible(true);
            if (ItemInfoUI.instance && PlayerController.instance && Vector3.Distance(PlayerController.instance.transform.position, at) < 4f)
                ItemInfoUI.instance.ItemInfoText(null, "SCP-714 has slipped off.");
        }

        void OnDestroy()
        {
            if (wearer && wearer.photonView) worn.Remove(wearer.photonView.ViewID);
            if (wearer && wearer.isLocal) Drowsy.Stop(this);
        }

        /// <summary>The wearer's own game takes the hit: less of it.</summary>
        [HarmonyPatch(typeof(PlayerHealth), nameof(PlayerHealth.Hurt))]
        internal static class HurtPatch
        {
            [HarmonyPrefix]
            static void Before(PlayerHealth __instance, ref int damage, bool hurtByHeal)
            {
                if (hurtByHeal || damage <= 0 || !__instance.playerAvatar || !Wearing(__instance.playerAvatar)) return;
                damage = Mathf.Max(1, Mathf.CeilToInt(damage * (1f - Plugin.RingDamageReduction.Value)));
            }
        }
    }

    /// <summary>
    /// The SCP-714 wearer's own game: drowsiness builds (slower, eyelids drooping, the bar's little eyes closing), then
    /// you fall asleep for a while (your own sleep bar fills as you come round), then you wake and the ring slips off.
    /// </summary>
    internal class Drowsy : MonoBehaviour
    {
        static Drowsy instance;
        static Texture2D black;
        internal static float drowsy, sleepLeft;
        internal static bool Asleep => sleepLeft > 0f;
        internal static bool Active => instance && instance.ring;
        Scp714 ring;

        internal static void Begin(Scp714 ring)
        {
            if (!instance) { var go = new GameObject("SCPItems SCP-714"); DontDestroyOnLoad(go); instance = go.AddComponent<Drowsy>(); }
            instance.ring = ring; drowsy = 0f; sleepLeft = 0f;
        }

        internal static void Stop(Scp714 ring)
        {
            if (!instance || (ring && instance.ring != ring)) return;
            instance.ring = null; drowsy = 0f; sleepLeft = 0f;
        }

        void Update()
        {
            var pc = PlayerController.instance;
            var me = pc ? pc.playerAvatarScript : null;
            if (!ring || !pc || !me || me.isDisabled) { if (!ring) { drowsy = 0f; sleepLeft = 0f; } return; }
            HudBar.Ensure();
            float dt = Time.deltaTime;
            if (sleepLeft > 0f)
            {
                sleepLeft -= dt;
                pc.OverrideSpeed(0.01f, 0.2f);
                pc.OverrideLookSpeed(0.05f, 0.2f, 0.5f, 0.2f);
                if (me.tumble && !me.isTumbling) { me.tumble.TumbleRequest(true, false); me.tumble.TumbleOverrideTime(Mathf.Max(0.5f, sleepLeft)); }
                if (sleepLeft <= 0f) { var r = ring; ring.Woke(); drowsy = 0f; sleepLeft = 0f; Stop(r); }
                return;
            }
            drowsy = Mathf.Min(1f, drowsy + dt / Mathf.Max(5f, Plugin.RingDrowsySeconds.Value));
            pc.OverrideSpeed(1f - Plugin.RingSlowAtMost.Value * drowsy, 0.2f);
            if (drowsy >= 1f)
            {
                sleepLeft = Plugin.RingSleepSeconds.Value;
                if (me.tumble) { me.tumble.TumbleRequest(true, false); me.tumble.TumbleOverrideTime(sleepLeft); }
                if (me.physGrabber && me.physGrabber.grabbedPhysGrabObject)
                    me.physGrabber.ReleaseObject(me.physGrabber.grabbedPhysGrabObject.photonView.ViewID, 0.5f);
                HudBar.Pop();
            }
        }

        /// <summary>How shut the eyes are (0 open .. 1 shut): late in the drowsiness the lids droop and slowly flutter.</summary>
        internal static float Lids()
        {
            if (Asleep) return 1f;
            float k = Mathf.InverseLerp(0.45f, 1f, drowsy);
            float flutter = 0.5f + 0.5f * Mathf.Sin(Time.time * 0.9f);
            return Mathf.Clamp01(k * k * (0.55f + 0.45f * flutter));
        }

        void OnGUI()
        {
            if (Build.MenuOpen) return;   // the game's menus (pause, settings, chat pop-ups) draw over the top of everything
            if (!ring || Event.current.type != EventType.Repaint) return;
            float lids = Lids();
            if (lids <= 0.01f) return;
            if (!black) { black = new Texture2D(1, 1); black.SetPixel(0, 0, Color.black); black.Apply(); }
            var old = GUI.color;
            if (Asleep)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.9f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), black);
            }
            else
            {
                // Two lids closing in from the top and bottom, with a soft edge.
                GUI.color = Color.white;
                float h = Screen.height * 0.5f * lids;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, h), black);
                GUI.DrawTexture(new Rect(0, Screen.height - h, Screen.width, h), black);
                for (int i = 1; i <= 6; i++)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.6f - i * 0.09f);
                    float e = Screen.height * 0.012f * i;
                    GUI.DrawTexture(new Rect(0, h, Screen.width, e), black);
                    GUI.DrawTexture(new Rect(0, Screen.height - h - e, Screen.width, e), black);
                }
            }
            GUI.color = old;
        }
    }

    /// <summary>
    /// The SCP-714 bar, built from REPO's own tumble-wings bar (the way Peanut's blink bar is), so it looks like the game's HUD.
    /// Awake: the bar is how awake you are, and the little eyes at each end close very slowly as it drains.
    /// Asleep: a blue bar fills as you come round, with a "z" at each end.
    /// </summary>
    internal class HudBar : SemiUI
    {
        static HudBar bar;
        static bool failed;
        static Texture2D[] eyes;
        static Texture2D zee;

        UnityEngine.UI.RawImage fill, left, right;
        int frame = -1;
        bool wasAsleep;

        internal static void Ensure()
        {
            if (bar || failed) return;
            var src = TumbleWingsUI.instance;
            if (!src || !src.imageBar) return;
            try { Make(src); }
            catch (System.Exception e) { failed = true; Plugin.Log.LogWarning("SCP-714: couldn't build its HUD bar. " + e.Message); }
        }

        internal static void Pop() { if (bar) { bar.SemiUISpringScale(0.5f, 0.2f, 0.1f); bar.SemiUISpringShakeY(4f, 3f, 0.25f); } }

        static void Make(TumbleWingsUI src)
        {
            var srcGo = src.gameObject;
            bool wasActive = srcGo.activeSelf;
            srcGo.SetActive(false);
            GameObject go;
            try { go = Instantiate(srcGo, srcGo.transform.parent); }
            finally { srcGo.SetActive(wasActive); }
            go.name = "SCP-714 Bar";
            var old = go.GetComponent<TumbleWingsUI>();
            var ui = go.AddComponent<HudBar>();
            foreach (var f in typeof(SemiUI).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                     System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
                f.SetValue(ui, f.GetValue(old));
            ui.fill = old.imageBar;
            ui.left = old.rectTransformLeftWing ? old.rectTransformLeftWing.GetComponentInChildren<UnityEngine.UI.RawImage>(true) : null;
            ui.right = old.rectTransformRightWing ? old.rectTransformRightWing.GetComponentInChildren<UnityEngine.UI.RawImage>(true) : null;
            if (old.rectTransformLeftWing) old.rectTransformLeftWing.localRotation = Quaternion.identity;
            if (old.rectTransformRightWing) old.rectTransformRightWing.localRotation = Quaternion.identity;
            DestroyImmediate(old);

            Vector2 hideOffset = src.hidePosition - src.showPosition;
            Transform moved = ui.animateTheEntireObject || !ui.textRectTransform ? go.transform : ui.textRectTransform;
            moved.localPosition = new Vector3(src.showPosition.x, src.showPosition.y, moved.localPosition.z);
            moved.localScale = Vector3.one;
            // Below the middle of the screen, a little lower than Peanut's blink bar so both can show.
            var canvas = srcGo.transform.parent ? srcGo.transform.parent.GetComponentInParent<Canvas>() : null;
            var cr = canvas ? canvas.rootCanvas.transform as RectTransform : null;
            if (cr)
            {
                Transform row = ui.fill.rectTransform.parent ? ui.fill.rectTransform.parent : ui.fill.rectTransform;
                Vector3 want = cr.TransformPoint(new Vector3(cr.rect.center.x, cr.rect.center.y - cr.rect.height * 0.2f, 0f));
                Vector3 delta = want - row.position;
                moved.position += new Vector3(delta.x, delta.y, 0f);
            }
            ui.showPosition = moved.localPosition;
            ui.hidePosition = hideOffset;
            ui.fill.rectTransform.localScale = Vector3.one;
            if (eyes == null) { eyes = MakeEyes(); zee = MakeZ(); }
            foreach (var eye in new[] { ui.left, ui.right })
            {
                if (!eye) continue;
                eye.texture = eyes[eyes.Length - 1];
                eye.uvRect = new Rect(0f, 0f, 1f, 1f);
            }
            go.SetActive(true);
            bar = ui;
        }

        public override void Update()
        {
            base.Update();
            var me = PlayerAvatar.instance;
            bool show = Drowsy.Active && me && !me.isDisabled && !me.deadSet;
            if (show) Show(); else Hide();
            bool asleep = Drowsy.Asleep;
            float amount = asleep ? 1f - Drowsy.sleepLeft / Mathf.Max(1f, Plugin.RingSleepSeconds.Value) : 1f - Drowsy.drowsy;
            if (fill) fill.rectTransform.localScale = new Vector3(Mathf.Clamp01(amount), 1f, 1f);
            var c = asleep ? new Color(0.55f, 0.7f, 1f, 0.85f) : new Color(0.9f, 1f, 0.92f, 0.75f);
            if (fill) fill.color = c;
            // Many frames, so the eyes close a little at a time over the whole drowsy spell.
            int f = asleep ? -2 : Mathf.Clamp(Mathf.RoundToInt((1f - Drowsy.Lids()) * (eyes.Length - 1)), 0, eyes.Length - 1);
            if (f == -2 && left) { float bob = Mathf.Sin(Time.time * 2f) * 3f; left.rectTransform.localPosition = new Vector3(left.rectTransform.localPosition.x, bob, 0f); }
            foreach (var eye in new[] { left, right })
            {
                if (!eye) continue;
                eye.color = c;
                if (f != frame) eye.texture = f == -2 ? zee : eyes[f];
            }
            frame = f;
            if (asleep != wasAsleep && !asleep && left) left.rectTransform.localPosition = new Vector3(left.rectTransform.localPosition.x, 0f, 0f);
            wasAsleep = asleep;
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (bar == this) bar = null;
        }

        /// <summary>Little pixel eyes, from shut (frame 0) to wide open (the last), in many small steps.</summary>
        static Texture2D[] MakeEyes()
        {
            const int W = 16, H = 16, Frames = 12;
            var frames = new Texture2D[Frames];
            var clear = new Color(1f, 1f, 1f, 0f);
            for (int f = 0; f < Frames; f++)
            {
                float open = f / (float)(Frames - 1);
                var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var px = new Color[W * H];
                for (int i = 0; i < px.Length; i++) px[i] = clear;
                float cy = (H - 1) * 0.5f;
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float half = open * 5.5f * Mathf.Sin(u * Mathf.PI);
                    // The upper lid comes down; the lower one hardly moves.
                    int top = Mathf.RoundToInt(cy - 1.5f * Mathf.Sin(u * Mathf.PI) + half * 1.4f), bottom = Mathf.RoundToInt(cy - 1.5f * Mathf.Sin(u * Mathf.PI));
                    for (int y = bottom; y <= Mathf.Max(top, bottom); y++)
                    {
                        bool edge = y == top || y == bottom || x == 0 || x == W - 1;
                        float dx = x - (W - 1) * 0.5f, dy = y - cy;
                        bool pupil = open > 0.15f && dx * dx + dy * dy <= 2.6f * 2.6f && y <= top;
                        if (edge || pupil) px[y * W + x] = Color.white;
                    }
                }
                t.SetPixels(px); t.Apply();
                frames[f] = t;
            }
            return frames;
        }

        static Texture2D MakeZ()
        {
            const int W = 16, H = 16;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            var clear = new Color(1f, 1f, 1f, 0f);
            for (int i = 0; i < px.Length; i++) px[i] = clear;
            void Z(int x0, int y0, int s)
            {
                for (int i = 0; i < s; i++) { px[(y0 + s - 1) * W + x0 + i] = Color.white; px[y0 * W + x0 + i] = Color.white; px[(y0 + i) * W + x0 + i] = Color.white; }
            }
            Z(2, 2, 7); Z(10, 9, 4);
            t.SetPixels(px); t.Apply();
            return t;
        }
    }
}
