using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-1499, the gas mask. Put it on (use) and you're somewhere else: a white room with the Old Man in it,
    /// just staring at you. Nothing in the level can see you or reach you. Like SCP-268 it latches on while it works,
    /// and when it wears off you're back where you stood and it pops off in front of you. Runs on the battery.
    /// </summary>
    internal class GasMask : UseItem
    {
        internal const string PrefabName = "Item SCP 1499";
        static readonly HashSet<PlayerAvatar> away = new HashSet<PlayerAvatar>();   // host
        protected override string Label => "SCP-1499";
        protected override bool Reusable => true;
        protected override float Cooldown => 2f;

        internal static void BuildAndRegister()
        {
            var parts = new[] { "scp1499" };
            var go = Build.ShopItem(PrefabName, "SCP-1499", "A gas mask. Put it on and you're elsewhere for a while, where nothing here can find you. You won't be alone.",
                SemiFunc.itemType.tool, Plugin.MaskPriceMin.Value, Plugin.MaskPriceMax.Value, parts, scale: 1.6f);   // semibot-face sized
            BatteryGraft.Add(go, Build.Bounds(parts).size.y * 1.6f, "SCP-1499", bars: 2);
            go.AddComponent<GasMask>();
            Build.Register(go, "SCP-1499");
        }

        protected override bool HostUse(PlayerAvatar player, out int data)
        {
            data = 0;
            if (away.Contains(player) || player.isTumbling) return false;
            // Like SCP-268: it leaves your hand, latches on (out of sight) and rides along until the trip is over.
            Runner.Get().StartCoroutine(HostTrip(player, this));
            return true;
        }

        static IEnumerator HostTrip(PlayerAvatar p, GasMask mask)
        {
            away.Add(p);
            Vector3 back = p.transform.position; Quaternion rot = p.transform.rotation;
            Unnoticed.Add(p);
            float t = 0.6f;
            while ((t -= Time.deltaTime) > 0f) { mask.Park(back); yield return null; }   // the screen goes white first
            if (p && !p.isDisabled) p.Spawn(WhiteRoom.Arrival, Quaternion.LookRotation(Vector3.forward));
            float until = Time.time + Plugin.MaskSeconds.Value;
            while (p && !p.isDisabled && Time.time < until) { mask.Park(back); yield return null; }
            if (p && !p.isDisabled) p.Spawn(back + Vector3.up * 0.1f, rot);
            if (p) Unnoticed.Remove(p);
            away.Remove(p);
            t = 0.3f;
            while ((t -= Time.deltaTime) > 0f) { mask.Park(back); yield return null; }   // let the return land first
            if (mask) mask.HostTakeOff(back, rot);
        }

        /// <summary>Host: waits, hidden and out of physics, where the wearer set off from. It never goes up to the white
        /// room with them (900 m up, outside the level), so wherever they end up it isn't left behind up there.</summary>
        void Park(Vector3 at)
        {
            if (!this || !physGrabObject || !physGrabObject.rb) return;
            physGrabObject.rb.isKinematic = true;
            transform.position = at + Vector3.up * 0.4f;
        }

        /// <summary>Host: pops off in front of where they come back to (the spot they left from). Not "in front of the
        /// player right now": if the trip home is still landing, that could be the white room.</summary>
        void HostTakeOff(Vector3 at, Quaternion facing)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(OffRPC), RpcTarget.All);
            else OffRPC();
            if (!physGrabObject || !physGrabObject.rb) return;
            physGrabObject.rb.isKinematic = false;
            Vector3 fwd = facing * Vector3.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            Vector3 pos = at + fwd * 0.4f + Vector3.up * 0.7f;
            physGrabObject.Teleport(pos, Quaternion.LookRotation(fwd));
            physGrabObject.rb.linearVelocity = Vector3.up * 1.5f + fwd;
        }

        [PunRPC]
        public void OffRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            Show(true);
            SlAssets.Play(CapModel.SoundOff, transform.position, null, 0.7f);
        }

        void Show(bool show)
        {
            // Only our own model: the base item's renderers stay off.
            var model = transform.Find("SL Model");
            if (model) foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = show;
            if (!show) { hiddenCols.Clear(); foreach (var c in GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; hiddenCols.Add(c); } }
            else { foreach (var c in hiddenCols) if (c) c.enabled = true; hiddenCols.Clear(); }
        }

        readonly List<Collider> hiddenCols = new List<Collider>();
        void OnDisable() { if (hiddenCols.Count > 0) Show(true); }

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            if (player.isLocal) Release(player);
            Show(false);
            Vanish.For(player, Plugin.MaskSeconds.Value + 0.8f);
            SlAssets.Play(CapModel.SoundOn, player.transform.position, player.transform, 0.8f);
            if (player.isLocal) WhiteRoom.Visit(Plugin.MaskSeconds.Value + 0.6f, player.transform.position, player.transform.rotation);
        }
    }

    /// <summary>Hides a player's model, cosmetics, flashlight and name tag on this game for a while.</summary>
    internal class Vanish : MonoBehaviour
    {
        static Vanish instance;
        readonly Dictionary<PlayerAvatar, float> until = new Dictionary<PlayerAvatar, float>();
        readonly Dictionary<PlayerAvatar, List<Renderer>> hidden = new Dictionary<PlayerAvatar, List<Renderer>>();

        internal static void For(PlayerAvatar p, float seconds)
        {
            if (!instance)
            {
                var go = new GameObject("SCPItems Vanish");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Vanish>();
            }
            instance.until[p] = Time.time + seconds;
        }

        void LateUpdate()
        {
            foreach (var p in new List<PlayerAvatar>(until.Keys))
            {
                if (!p || Time.time >= until[p]) { Show(p); until.Remove(p); continue; }
                if (!hidden.TryGetValue(p, out var list)) hidden[p] = list = new List<Renderer>();
                if (p.playerAvatarVisuals)
                    foreach (var r in p.playerAvatarVisuals.GetComponentsInChildren<Renderer>(true))
                        if (r && r.enabled) { r.enabled = false; list.Add(r); }
                if (p.flashlightController) p.flashlightController.hideFlashlight = true;
                if (p.worldSpaceUIPlayerName) p.worldSpaceUIPlayerName.gameObject.SetActive(false);
            }
        }

        void Show(PlayerAvatar p)
        {
            if (hidden.TryGetValue(p, out var list)) foreach (var r in list) if (r) r.enabled = true;
            hidden.Remove(p);
            if (!p) return;
            if (p.flashlightController && !CandyEffects.IsHandless(p)) p.flashlightController.hideFlashlight = false;
            if (p.worldSpaceUIPlayerName) p.worldSpaceUIPlayerName.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// Where SCP-1499 takes you: a plain white room far above the level, built only on the wearer's game,
    /// with the Old Man (SL's SCP-106) standing at the far end. He doesn't move. He just watches you.
    /// </summary>
    internal class WhiteRoom : MonoBehaviour
    {
        static WhiteRoom instance;
        static AudioClip breath, sting;
        GameObject room;
        Transform oldMan;
        float left, white;
        AudioSource breathing;

        static Vector3 Origin => new Vector3(0f, 900f, 0f);
        internal static Vector3 Arrival => Origin + new Vector3(0f, 0.15f, -3.5f);

        Vector3 back; Quaternion backRot; float waitBack, arriveBy;

        internal static void Visit(float seconds, Vector3 back, Quaternion backRot)
        {
            if (!instance)
            {
                var go = new GameObject("SCPItems SCP-1499");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<WhiteRoom>();
                breath = SlAssets.LoadSound("scp106_breath"); sting = SlAssets.LoadSound("scp106_sting");
            }
            instance.left = seconds;
            instance.white = 1f;
            instance.back = back; instance.backRot = backRot;
            instance.waitBack = 1.5f;
            instance.arriveBy = Time.time + 0.9f;   // the host moves you at 0.6 s
            instance.Make();
        }

        void Make()
        {
            if (room) return;
            room = new GameObject("SCP-1499 Room");
            room.transform.position = Origin;
            var mat = SlAssets.MakeMaterial(Build.ItemMaterial, "SCP-1499 White", Texture2D.whiteTexture, null);
            void Slab(Vector3 c, Vector3 s)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.transform.SetParent(room.transform, false);
                g.transform.localPosition = c; g.transform.localScale = s;
                g.GetComponent<Renderer>().sharedMaterial = mat;
            }
            const float W = 9f, H = 4f, D = 11f;
            Slab(new Vector3(0, -0.25f, 0), new Vector3(W, 0.5f, D));
            Slab(new Vector3(0, H + 0.25f, 0), new Vector3(W, 0.5f, D));
            Slab(new Vector3(-W / 2 - 0.25f, H / 2, 0), new Vector3(0.5f, H, D));
            Slab(new Vector3(W / 2 + 0.25f, H / 2, 0), new Vector3(0.5f, H, D));
            Slab(new Vector3(0, H / 2, -D / 2 - 0.25f), new Vector3(W, H, 0.5f));
            Slab(new Vector3(0, H / 2, D / 2 + 0.25f), new Vector3(W, H, 0.5f));
            for (int i = 0; i < 4; i++)
            {
                var l = new GameObject("Light").AddComponent<Light>();
                l.transform.SetParent(room.transform, false);
                l.transform.localPosition = new Vector3(i % 2 == 0 ? -2.5f : 2.5f, H - 0.4f, i < 2 ? -2.5f : 2.5f);
                l.type = LightType.Point; l.range = 12f; l.intensity = 2.2f; l.color = new Color(1f, 0.98f, 0.95f); l.shadows = LightShadows.Soft;
            }
            var man = new GameObject("The Old Man");
            man.transform.SetParent(room.transform, false);
            man.transform.localPosition = new Vector3(0f, 0f, 3.8f);
            Build.Model(man.transform, Build.ItemMaterial, new[] { "scp106" });
            // Solid: you bump into him instead of walking through him. Just a collider, no Rigidbody, so nothing
            // (physics or another mod) can ever push or tip him.
            var size = Build.Bounds(new[] { "scp106" }).size;
            var body = man.AddComponent<CapsuleCollider>();
            body.height = size.y;
            body.radius = Mathf.Clamp(Mathf.Max(size.x, size.z) * 0.3f, 0.2f, 0.45f);
            body.center = new Vector3(0f, size.y / 2f, 0f);
            oldMan = man.transform;
            breathing = SlAssets.Loop(breath, man.transform, 0.5f, 14f);
        }

        void Update()
        {
            if (!room) return;
            var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
            if (left > 0f)
            {
                left -= Time.deltaTime;
                if (me && oldMan)
                {
                    // He turns to keep his eyes on you. That's all he does.
                    Vector3 to = me.transform.position - oldMan.position; to.y = 0f;
                    if (to.sqrMagnitude > 0.01f) oldMan.rotation = Quaternion.Slerp(oldMan.rotation, Quaternion.LookRotation(to), Time.deltaTime * 1.5f);
                }
                if (left <= 0.6f) white = Mathf.Max(white, 1f - left / 0.6f);   // fade out to white before going back
                else white = Mathf.MoveTowards(white, 0f, Time.deltaTime * 1.2f);
                // The host's move didn't take (it can be undone by the controller's own body), or they fell out:
                // put them in the room from here.
                if (me && Time.time > arriveBy && me.transform.position.y < Origin.y - 20f)
                {
                    Plugin.Log.LogDebug("SCP-1499: not in the room yet, moving there locally.");
                    Put(Arrival, Quaternion.LookRotation(Vector3.forward));
                    arriveBy = Time.time + 0.5f;
                }
                return;
            }
            // Time's up. The host sends you back; keep the room (and the white) until you've actually left it.
            white = 1f;
            bool upHere = me && me.transform.position.y > Origin.y - 100f;
            if (upHere && (waitBack -= Time.deltaTime) > 0f) return;
            if (upHere) { Plugin.Log.LogWarning("SCP-1499: no return from the host, going back locally."); Put(back + Vector3.up * 0.1f, backRot); }
            Destroy(room); room = null;
        }

        /// <summary>Move the local player (their controller drives their avatar).</summary>
        static void Put(Vector3 at, Quaternion rot)
        {
            var pc = PlayerController.instance;
            if (!pc) return;
            pc.transform.SetPositionAndRotation(at, rot);
            if (pc.rb) { pc.rb.position = at; pc.rb.linearVelocity = Vector3.zero; }
            var me = pc.playerAvatarScript;
            if (me && me.rb) { me.rb.position = at; me.transform.position = at; }
        }

        void LateUpdate() { if (!room && white > 0f) white = Mathf.MoveTowards(white, 0f, Time.deltaTime * 1.5f); }

        void OnGUI()
        {
            if (Build.MenuOpen) return;   // the game's menus (pause, settings, chat pop-ups) draw over the top of everything
            if (white <= 0.01f || Event.current.type != EventType.Repaint) return;
            var old = GUI.color; GUI.color = new Color(1f, 1f, 1f, white);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        internal static void Sting(Vector3 at) => SlAssets.Play(sting, at, null, 0.6f);
    }

    /// <summary>
    /// SCP-2295, the patchwork bear. Loot. Bring a dead teammate's head to it and, after a moment, it stitches them
    /// back together: they're alive again. It only has stuffing for one per level.
    /// </summary>
    internal class Bear : HeldLoot
    {
        LevelGenerator usedIn;
        float scan;
        readonly Dictionary<PlayerAvatar, float> near = new Dictionary<PlayerAvatar, float>();

        protected override string Hint => Build.UseTag("SCP-2295");

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-2295", Build.MediumLoot, new[] { "scp2295" }, ValuableVolume.Type.Medium,
                Plugin.BearValueMin.Value, Plugin.BearValueMax.Value, boxGrow: 1f);
            Build.Feel(go, "Light++", "Strong+", "Leather Medium");     // a stuffed bear
            Build.Matte(go, 0f);   // fur: no shine at all
            go.AddComponent<Bear>();
            Build.RegisterLoot(go, Plugin.BearInLevels.Value);
        }

        /// <summary>A dead teammate whose head lies close to the bear.</summary>
        PlayerAvatar HeadNear(PlayerAvatar p)
        {
            Vector3 me = physGrabObject ? physGrabObject.centerPoint : transform.position;
            var head = p ? p.playerDeathHead : null;
            return p && p.isDisabled && head && head.physGrabObject && Vector3.Distance(head.physGrabObject.centerPoint, me) < 1.3f ? p : null;
        }

        /// <summary>Host: hugged (use) with a head close by, it gets to work at once.</summary>
        protected override void HostWork(PlayerAvatar who)
        {
            if (!SemiFunc.RunIsLevel()) return;
            if (usedIn == LevelGenerator.Instance) { Say("SCP-2295 is out of stuffing."); return; }
            foreach (var p in SemiFunc.PlayerGetList())
                if (HeadNear(p)) { Stitch(p); return; }
            Say("SCP-2295 needs something to stitch.");
        }

        protected override void Update()
        {
            base.Update();
            if (!IsHost || !SemiFunc.RunIsLevel() || usedIn == LevelGenerator.Instance) return;
            scan -= Time.deltaTime;
            if (scan > 0f) return;
            scan = 0.5f;
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!HeadNear(p)) { near.Remove(p); continue; }
                near.TryGetValue(p, out float t); near[p] = t += 0.5f;
                if (t < 3f) continue;
                Stitch(p);
                return;
            }
        }

        void Stitch(PlayerAvatar p)
        {
            usedIn = LevelGenerator.Instance;
            near.Clear();
            p.Revive(false);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(StitchRPC), RpcTarget.All, p.photonView.ViewID);
            else StitchRPC(p.photonView.ViewID);
        }

        [PunRPC]
        public void StitchRPC(int viewID, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            usedIn = LevelGenerator.Instance;
            SlAssets.Play(CandyValuables.Grab, transform.position, transform, 1f);
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(viewID);
            var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
            if (me && ItemInfoUI.instance && Vector3.Distance(me.transform.position, transform.position) < 8f)
                ItemInfoUI.instance.ItemInfoText(null, "SCP-2295 stitched " + (p ? p.playerName : "someone") + " back together. It's out of stuffing.");
        }
    }

    /// <summary>
    /// SCP-1025, the encyclopedia of diseases. Read it (use) and a moment later you have whatever you read about:
    /// mostly unpleasant, sometimes a gift. A few reads before the book falls apart.
    /// </summary>
    internal class Book : UseItem
    {
        internal const string PrefabName = "Item SCP 1025";
        protected override string Label => "SCP-1025";
        protected override float Cooldown => 2f;

        internal static void BuildAndRegister()
        {
            var parts = new[] { "scp1025" };
            var go = Build.ShopItem(PrefabName, "SCP-1025", "The Encyclopedia of Common Diseases. Read a page and you'll catch whatever's on it. Most of it is bad for you. Most of it.",
                SemiFunc.itemType.tool, Plugin.BookPriceMin.Value, Plugin.BookPriceMax.Value, parts, scale: 1.3f);
            BatteryGraft.Add(go, Build.Bounds(parts).size.y * 1.3f, "SCP-1025", bars: Mathf.Clamp(Plugin.BookReads.Value, 1, 10), chargeable: false);
            var bs = Build.Bounds(parts).size * 1.3f;
            Build.FrameIcon(go, new Bounds(new Vector3(0f, bs.y * 0.5f, 0f), bs), pitch: 50f);   // it lies flat: from the front it's just its spine
            go.AddComponent<Book>();
            Build.Register(go, "SCP-1025");
        }

        protected override bool HostUse(PlayerAvatar player, out int data) { data = Diseases.Roll(); return true; }

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            SlAssets.Play(CandyValuables.Grab, player.transform.position, player.transform, 0.6f);
            Diseases.Catch(player, data);
        }
    }

    /// <summary>What SCP-1025 gives you. Effects on players run on every game; each game handles its own player.</summary>
    internal class Diseases : MonoBehaviour
    {
        static Diseases instance;
        static readonly string[] Names =
        {
            "Electrical Hypersensitivity", "Barometric Shock", "Common Cold", "Narcolepsy", "Helium Lung",
            "Laryngeal Swelling", "Vertigo", "Weightlessness", "Brittle Bone Inversion", "Anaemia",
            "Adrenal Surge", "Snow Blindness", "Hiccups", "Spontaneous Combustion",
        };
        static readonly float[] Weights = { 1.2f, 1f, 1f, 1f, 1f, 1f, 1f, 0.8f, 0.8f, 1f, 1f, 0.8f, 1f, 0.35f };

        float pitch, slowLeft, fastLeft, blindLeft, vertigoLeft, sneezeLeft, hicLeft, nextSneeze, nextHic;
        LevelGenerator level;
        float pitchValue = 1f;

        internal static int Roll()
        {
            float sum = 0f; foreach (var w in Weights) sum += w;
            float r = Random.value * sum;
            for (int i = 0; i < Weights.Length; i++) { r -= Weights[i]; if (r <= 0f) return i; }
            return 0;
        }

        static Diseases Get()
        {
            if (!instance)
            {
                var go = new GameObject("SCPItems SCP-1025");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Diseases>();
            }
            return instance;
        }

        internal static void Catch(PlayerAvatar p, int which) => Get().StartCoroutine(Get().Onset(p, Mathf.Clamp(which, 0, Names.Length - 1)));

        IEnumerator Onset(PlayerAvatar p, int which)
        {
            if (p.isLocal && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "You read about " + Names[which] + "...");
            yield return new WaitForSeconds(Plugin.BookOnsetSeconds.Value);
            if (!p || p.isDisabled) yield break;
            if (Scp714.Wearing(p))   // SCP-714 keeps it off you
            {
                if (p.isLocal && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "...but nothing comes of it. The ring feels warm.");
                yield break;
            }
            Vector3 at = p.PlayerVisionTarget ? p.PlayerVisionTarget.VisionTransform.position : p.transform.position + Vector3.up;
            var pc = PlayerController.instance;
            switch (which)
            {
                case 0: Shock(at); break;                                         // a stun grenade, from inside you
                case 1: Shockwave(p.transform.position + Vector3.up * 0.5f); break;
                case 13: Scp914.Explode(at, 0.7f, Plugin.BookBurnDamage.Value, 30); break;
            }
            if (!p.isLocal) yield break;
            if (ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "SCP-1025: " + Names[which]);
            switch (which)
            {
                case 2: sneezeLeft = 40f; nextSneeze = 2f; break;
                case 3: if (p.tumble) { p.tumble.TumbleRequest(true, false); p.tumble.TumbleOverrideTime(6f); } break;
                case 4: pitchValue = 1.75f; pitch = 60f; break;
                case 5: pitchValue = 0.6f; pitch = 60f; break;
                case 6: vertigoLeft = 20f; break;
                case 7: if (pc) pc.AntiGravity(15f); break;
                case 8: if (pc) pc.Feather(20f); break;
                case 9: slowLeft = 40f; break;
                case 10: fastLeft = 25f; break;
                case 11: blindLeft = 12f; break;
                case 12: hicLeft = 30f; nextHic = 1f; break;
            }
        }

        static void Shock(Vector3 at)
        {
            var g = Resources.Load<GameObject>("Items/Item Grenade Stun");
            var stun = g ? g.GetComponentInChildren<ItemGrenadeStun>(true) : null;
            if (!stun || !stun.stunExplosion) return;
            var go = Instantiate(stun.stunExplosion.gameObject, at, Quaternion.identity);
            go.transform.parent = null;
            go.transform.localScale *= 0.6f;
            go.SetActive(true);
            GameDirector.instance.CameraImpact.ShakeDistance(10f, 3f, 8f, at, 0.1f);
        }

        static void Shockwave(Vector3 at)
        {
            var g = Resources.Load<GameObject>("Items/Item Grenade Shockwave");
            var sw = g ? g.GetComponentInChildren<ItemGrenadeShockwave>(true) : null;
            if (!sw || !sw.shockwavePrefab) return;
            Instantiate(sw.shockwavePrefab, at, Quaternion.identity);
        }

        void Update()
        {
            var pc = PlayerController.instance;
            var me = pc ? pc.playerAvatarScript : null;
            float dt = Time.deltaTime;
            if (level != LevelGenerator.Instance) { level = LevelGenerator.Instance; pitch = slowLeft = fastLeft = blindLeft = vertigoLeft = sneezeLeft = hicLeft = 0f; }
            if (!pc || !me || me.isDisabled) { pitch = slowLeft = fastLeft = blindLeft = vertigoLeft = sneezeLeft = hicLeft = 0f; return; }
            if (pitch > 0f) { pitch -= dt; pc.OverrideVoicePitch(pitchValue, 0.2f, 0.5f, 0.2f); }
            if (slowLeft > 0f) { slowLeft -= dt; pc.OverrideSpeed(0.6f, 0.2f); }
            if (fastLeft > 0f) { fastLeft -= dt; pc.OverrideSpeed(1.35f, 0.2f); pc.EnergyCurrent = pc.EnergyStart; }
            if (blindLeft > 0f) blindLeft -= dt;
            if (vertigoLeft > 0f)
            {
                vertigoLeft -= dt;
                pc.OverrideLookSpeed(0.35f, 0.3f, 0.5f, 0.2f);
                GameDirector.instance.CameraShake.Shake(1.5f, 0.2f);
            }
            if (sneezeLeft > 0f)
            {
                sneezeLeft -= dt; nextSneeze -= dt;
                if (nextSneeze <= 0f)
                {
                    nextSneeze = Random.Range(5f, 9f);
                    GameDirector.instance.CameraImpact.Shake(4f, 0.15f);
                    if (me.physGrabber && me.physGrabber.grabbedPhysGrabObject)   // you drop what you're holding
                        me.physGrabber.ReleaseObject(me.physGrabber.grabbedPhysGrabObject.photonView.ViewID, 0.5f);
                    if (ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "ACHOO!");
                }
            }
            if (hicLeft > 0f)
            {
                hicLeft -= dt; nextHic -= dt;
                if (nextHic <= 0f)
                {
                    nextHic = Random.Range(1.5f, 3.5f);
                    if (pc.rb) pc.rb.AddForce(Vector3.up * 3.2f, ForceMode.VelocityChange);
                    GameDirector.instance.CameraImpact.Shake(1.5f, 0.1f);
                }
            }
        }

        void OnGUI()
        {
            if (Build.MenuOpen) return;   // the game's menus (pause, settings, chat pop-ups) draw over the top of everything
            if (blindLeft <= 0f || Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(blindLeft / 2f) * 0.97f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }

    /// <summary>
    /// SCP-063, "The World's Best TothBrush". Small level loot. Its bristles are always on: whatever non-living thing
    /// they touch, held or not, is erased. Loot, items, doors, anything. (They wake the first time someone picks it up,
    /// so it can't eat whatever it happened to spawn against.)
    /// </summary>
    internal class Toothbrush : HeldLoot
    {
        float touchWait, touchScan;
        bool awake;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-063", Build.SmallLoot, new[] { "scp063" }, ValuableVolume.Type.Small,
                Plugin.BrushValueMin.Value, Plugin.BrushValueMax.Value, boxGrow: 1.3f, scale: 1.6f);
            Build.Feel(go, "Light", "Strong+", "Plastic Medium");       // a toothbrush
            go.AddComponent<Toothbrush>();
            Build.RegisterLoot(go, Plugin.BrushInLevels.Value);
        }

        Vector3 Tip => transform.TransformPoint(new Vector3(0f, 0.034f, 0.12f));   // the bristles (model scaled 1.6)

        PhysGrabObject Target(float range)
        {
            PhysGrabObject best = null; float bestD = range;
            Vector3 tip = Tip;
            foreach (var c in Physics.OverlapSphere(tip, range, ~0, QueryTriggerInteraction.Ignore))
            {
                var pgo = c.GetComponentInParent<PhysGrabObject>();
                if (!pgo || pgo == physGrabObject || pgo.dead) continue;
                if (pgo.GetComponent<PlayerTumble>() || pgo.GetComponent<EnemyRigidbody>() || pgo.GetComponentInParent<PlayerAvatar>() || pgo.GetComponent<PlayerDeathHead>()) continue;
                if (pgo.GetComponent<HeldLoot>() is Scp914 || pgo.GetComponent<Scp1162>() || pgo.GetComponent<PhysGrabCart>()) continue;
                float d = Vector3.Distance(c.ClosestPoint(tip), tip);
                if (d < bestD) { bestD = d; best = pgo; }
            }
            return best;
        }

        static void Erase(PhysGrabObject t, Vector3 at)
        {
            Plugin.Log.LogDebug("SCP-063 erased " + t.name + ".");
            var attrs = t.GetComponent<ItemAttributes>();
            if (attrs && StatsManager.instance && !string.IsNullOrEmpty(attrs.instanceName)) StatsManager.instance.ItemRemove(attrs.instanceName);
            var impact = t.GetComponent<PhysGrabObjectImpactDetector>();
            if (!impact) { t.DestroyPhysGrabObject(); return; }
            // Loot breaks the way a hard knock breaks it, all its value at once: the game takes the money off, shows the
            // red "-$" where the bristles touched, and smashes it.
            var val = t.GetComponent<ValuableObject>();
            if (impact.isValuable && val && val.dollarValueCurrent > 0f)
                impact.Break(val.dollarValueCurrent, at, impact.breakLevelHeavy, true);
            // Anything else (or loot the game won't smash, like a few set pieces) is just erased, with the break effects.
            if (!t.dead) impact.DestroyObject(true, true);
        }

        [PunRPC]
        public void CrunchRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SlAssets.Play(CandyValuables.Crunch, transform.position, transform, 0.6f);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsHost || !SemiFunc.RunIsLevel()) return;
            if (!awake) { awake = physGrabObject && physGrabObject.playerGrabbing.Count > 0; if (!awake) return; }
            // Held or lying about, whatever the bristles touch is erased.
            if (touchWait > 0f) { touchWait -= Time.deltaTime; return; }
            if ((touchScan -= Time.deltaTime) > 0f) return;
            touchScan = 0.1f;
            var touched = Target(Mathf.Clamp(Plugin.BrushRange.Value, 0.05f, 0.5f));
            if (!touched) return;
            Erase(touched, Tip);
            touchWait = 1f;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(CrunchRPC), RpcTarget.All);
            else CrunchRPC();
        }
    }
}
