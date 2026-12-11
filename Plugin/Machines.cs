using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>Loot you can work while holding it: press interact (the "use" key) and the host hears about it.</summary>
    internal abstract class HeldLoot : MonoBehaviour
    {
        protected PhotonView photonView;
        protected PhysGrabObject physGrabObject;
        protected ValuableObject valuable;
        float cooldown, heldTime, quietUntil;
        string said;   // the last message for players nearby, kept on screen until quietUntil

        protected static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        /// <summary>Host: counts an item it made as owned, the way a bought item is, so it comes back in the truck next level
        /// (and stops counting if it's broken or used up). Done a moment after it spawns, as the item clears its own
        /// name when it first starts.</summary>
        protected static IEnumerator Keep(Item item, GameObject made)
        {
            yield return new WaitForSeconds(0.5f);
            var stats = StatsManager.instance;
            var attrs = made ? made.GetComponent<ItemAttributes>() : null;
            if (!stats || !attrs || !string.IsNullOrEmpty(attrs.instanceName)) yield break;
            stats.itemsPurchased[item.name] = stats.itemsPurchased.GetValueOrDefault(item.name, 0) + 1;
            var view = made.GetComponent<PhotonView>();
            stats.ItemAdd(item.name, attrs, view ? view.ViewID : -1);
        }
        string tag;
        /// <summary>The name shown while it is held ("SCP-348"), from the prefab name. Override Hint for more.</summary>
        protected string Tag
        {
            get
            {
                if (tag == null) tag = name.Replace("(Clone)", "").Replace("Valuable ", "").Trim();
                return tag;
            }
        }
        protected virtual string Hint => Tag;
        /// <summary>False for loot with nothing to use: [E] then sends nothing.</summary>
        protected virtual bool Usable => true;

        protected virtual void Awake()
        {
            photonView = GetComponent<PhotonView>();
            physGrabObject = GetComponent<PhysGrabObject>();
            valuable = GetComponent<ValuableObject>();
        }

        protected virtual void Update()
        {
            if (cooldown > 0f) cooldown -= Time.deltaTime;
            // The game's item text fades in a moment unless it's sent again: keep a message up long enough to read.
            if (said != null && ItemInfoUI.instance) { if (Time.time < quietUntil) ItemInfoUI.instance.ItemInfoText(null, said); else said = null; }
            if (!physGrabObject || !physGrabObject.grabbedLocal) { heldTime = 0f; return; }
            heldTime += Time.deltaTime;
            string hint = Hint;
            // Shown the whole time it is held, like the game's own item tags.
            if (!string.IsNullOrEmpty(hint) && Time.time >= quietUntil && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, hint);
            var pc = PlayerController.instance;
            if (!Usable || cooldown > 0f || !pc || pc.InputDisableTimer > 0f || !SemiFunc.InputDown(InputKey.Interact)) return;
            cooldown = 0.6f;
            int me = pc.playerAvatarScript.photonView.ViewID;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(WorkRPC), RpcTarget.MasterClient, me);
            else WorkRPC(me);
        }

        [PunRPC]
        public void WorkRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (!IsHost) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (p && !p.isDisabled) HostWork(p);
        }

        protected virtual void HostWork(PlayerAvatar p) { }

        [PunRPC]
        public void SayRPC(string text, Vector3 at, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
            if (me && Vector3.Distance(me.transform.position, at) < 6f && ItemInfoUI.instance) { ItemInfoUI.instance.ItemInfoText(null, text); said = text; quietUntil = Time.time + 3f; }
        }

        /// <summary>Host: a message for everyone standing near.</summary>
        protected void Say(string text)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SayRPC), RpcTarget.All, text, transform.position);
            else SayRPC(text, transform.position);
        }

        /// <summary>Host: loot that sits still (not held) inside a box in this object's space.</summary>
        protected List<PhysGrabObject> LootInside(Vector3 localCentre, Vector3 halfSize)
        {
            var found = new List<PhysGrabObject>();
            foreach (var c in Physics.OverlapBox(transform.TransformPoint(localCentre), halfSize, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                var pgo = c.GetComponentInParent<PhysGrabObject>();
                if (!pgo || pgo == physGrabObject || found.Contains(pgo) || pgo.dead || pgo.playerGrabbing.Count > 0) continue;
                if (!pgo.GetComponent<ValuableObject>() || pgo.GetComponent<HeldLoot>()) continue;
                found.Add(pgo);
            }
            return found;
        }

        internal static void SetValue(ValuableObject v, float dollars)
        {
            dollars = Mathf.Max(0f, Mathf.Round(dollars / 10f) * 10f);
            v.dollarValueOriginal = dollars; v.dollarValueCurrent = dollars; v.dollarValueSet = true;
            if (SemiFunc.IsMultiplayer()) v.photonView.RPC("DollarValueSetRPC", RpcTarget.Others, dollars);
        }
    }

    /// <summary>
    /// SCP-427, the locket. Hold it and it heals you. Hold it too long in one go and it starts changing you instead:
    /// it hurts, and it won't stop until you let go.
    /// </summary>
    internal class Locket : HeldLoot
    {
        internal static readonly string[] Parts = { "scp427" };
        readonly Dictionary<PlayerAvatar, float> held = new Dictionary<PlayerAvatar, float>();   // host
        float tick, myHeld;

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-427", Build.SmallLoot, Parts, ValuableVolume.Type.Small,
                Plugin.LocketValueMin.Value, Plugin.LocketValueMax.Value, boxGrow: 1.3f, scale: 1.5f);
            Build.Feel(go, "Light", "Strong", "Metal Hollow Small");    // a silver locket
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))   // tarnished silver: some shine, not a mirror
            {
                var m = r.sharedMaterial; if (!m) continue;
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.5f);
                foreach (var k in new[] { "_Smoothness", "_Glossiness" }) if (m.HasProperty(k)) m.SetFloat(k, 0.55f);
            }
            go.AddComponent<Locket>();
            Build.RegisterLoot(go, Plugin.LocketInLevels.Value);
        }

        protected override void Update()
        {
            base.Update();
            // The holder's own screen.
            if (physGrabObject && physGrabObject.grabbedLocal)
            {
                myHeld += Time.deltaTime;
                if (ItemInfoUI.instance)
                    ItemInfoUI.instance.ItemInfoText(null, myHeld < Plugin.LocketSafeSeconds.Value ? "SCP-427" : "SCP-427: your skin is crawling. LET GO.");
                if (myHeld >= Plugin.LocketSafeSeconds.Value) FleshOverlay.Touch();
            }
            else myHeld = Mathf.Max(0f, myHeld - Time.deltaTime * 2f);

            if (!IsHost) return;
            tick -= Time.deltaTime;
            if (tick > 0f) return;
            tick = 1f;
            var holders = new List<PlayerAvatar>();
            foreach (var g in physGrabObject.playerGrabbing) if (g && g.playerAvatar) holders.Add(g.playerAvatar);
            foreach (var p in new List<PlayerAvatar>(held.Keys))
                if (!holders.Contains(p)) { held[p] = Mathf.Max(0f, held[p] - 2f); if (held[p] <= 0f) held.Remove(p); }
            foreach (var p in holders)
            {
                if (p.isDisabled || !p.playerHealth) continue;
                held.TryGetValue(p, out float t); held[p] = t += 1f;
                if (t < Plugin.LocketSafeSeconds.Value) p.playerHealth.HealOther(Plugin.LocketHeal.Value, t < 1.5f);   // the flash on the first tick only
                else p.playerHealth.HurtOther(Plugin.LocketHurt.Value, p.transform.position, false);
            }
        }
    }

    /// <summary>A reddish, fleshy creep at the edges of the screen (SCP-427 taking over).</summary>
    internal class FleshOverlay : MonoBehaviour
    {
        static FleshOverlay instance;
        static Texture2D tex;
        float amount, touched;

        internal static void Touch()
        {
            if (!instance)
            {
                var go = new GameObject("SCPItems Flesh");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<FleshOverlay>();
            }
            instance.touched = 0.25f;
        }

        void Update()
        {
            touched -= Time.deltaTime;
            amount = Mathf.MoveTowards(amount, touched > 0f ? 1f : 0f, Time.deltaTime * 0.8f);
        }

        void OnGUI()
        {
            if (Build.MenuOpen) return;   // the game's menus (pause, settings, chat pop-ups) draw over the top of everything
            if (amount <= 0.01f || Event.current.type != EventType.Repaint) return;
            if (!tex) tex = FogCloud.Radial(128, 0.2f, 1f, new Color(0.55f, 0.08f, 0.1f), false);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.8f * amount * (0.85f + 0.15f * Mathf.Sin(Time.time * 7f)));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), tex, ScaleMode.StretchToFill);
            GUI.color = old;
        }
    }

    /// <summary>
    /// SCP-914, the clockwork refiner. Big and heavy: found in some levels as an extra, worth a lot if dragged out.
    /// Put loot in the left booth and it comes out of the right one refined, on whatever setting the dial is at.
    /// Hold the machine and press use to turn the dial.
    /// </summary>
    internal class Scp914 : HeldLoot
    {
        internal static PrefabRef Prefab;
        /// <summary>Mod Test Kit's MISC tab: put one against the wall you face.</summary>
        internal static string SpawnForTest() => LevelExtras.PlaceForTest(Prefab, PlaceHalf, "SCP-914");
        // SL's own SCP-914 (cut from its room, see tools/pack_914.py): about 2.5 m wide, 0.8 m tall and 0.95 m deep,
        // so it sits on an extraction point and goes through a door sideways. Facing +z, intake on the +x side like SL's.
        internal static readonly string[] Parts = { "scp914_12", "scp914_10", "scp914_11", "scp914_14", "scp914_15", "scp914_2", "scp914_knob", "scp914_button" };
        static readonly string[] Settings = { "Rough", "Coarse", "1:1", "Fine", "Very Fine" };
        static Vector3 Intake = new Vector3(0.846f, 0.28f, -0.02f), Output = new Vector3(-0.849f, 0.25f, -0.02f);
        static Vector3 KnobAt = new Vector3(-0.01f, 0.398f, 0.436f), ButtonAt = new Vector3(-0.01f, 0.326f, 0.44f);
        // Packed at SL's proportions (2.46 x 0.82 x 0.95 m), then stretched to the final size: the walls below are
        // laid out at the first size and stretched the same way.
        static Vector3 K = new Vector3(1.26f, 1.945f, 1.158f);
        // Overall size factor on top of that (1 = 3.1 x 1.6 x 1.1 m), and the width alone squeezed by W
        // (3.1 m was too wide to get around) and the height stretched by H: about 2.2 x 2.1 x 1.1. Everything below follows them.
        const float C = 1f, W = 0.72f, H = 1.3f;
        static Vector3 Squeeze => new Vector3(C * W, C * H, C);
        // SL's button is its real size, lost on a machine this big: shown this much bigger. (SL's knob is replaced: MakeDial.)
        const float ButtonScale = 2f;
        const float ModelZ = 0.01427f;   // the model's depth offset as packed, before trimming (minus its old bounds centre)
        static Texture2D dialTex;
        static Vector3 S(Vector3 v) => Vector3.Scale(Vector3.Scale(v, K), Squeeze);
        static Vector3 BoothHalf => S(new Vector3(0.3f, 0.24f, 0.16f));
        internal static Vector3 PlaceHalf => Vector3.Scale(new Vector3(1.6f, 0.82f, 0.58f), Squeeze);
        static AudioClip clockwork, ding;

        int setting = 2;
        float inside, scan, knobAngle, pressed;
        bool busy;
        Transform knob, button;
        // A swinging door on each booth: open while it waits, shut while it refines (like SL's).
        readonly Transform[] doors = new Transform[2];
        float doorOpen = 1f, shutUntil;
        const float DoorOpenAngle = 105f;

        protected override string Hint => Build.UseTag($"SCP-914: {Settings[setting]}");

        internal static void BuildAndRegister()
        {
            clockwork = SlAssets.LoadSound("scp1576_crank"); ding = SlAssets.LoadSound("scp1576_off");
            dialTex = SlAssets.LoadTexture("scp914_dial_albedo");
            ReadLayout();
            var go = Build.Loot("Valuable SCP-914", Build.BigLoot, Parts, ValuableVolume.Type.Big,
                Plugin.MachineValueMin.Value, Plugin.MachineValueMax.Value);
            Build.Feel(go, "Heavy++", "Strong+", "Metal Hollow Big"); // tons of clockwork
            // The knob and button are packed around their own pivots: put them on the panel.
            var model = go.transform.Find("SL Model");
            if (model)
            {
                model.localScale = Squeeze;
                // tools/trim_914.py squared the outline off (flat back and top), which moved its bounding box's centre:
                // keep the model where it sat before, so the booths, dial, button and walls below still line up.
                var mp = model.localPosition; model.localPosition = new Vector3(mp.x, mp.y, ModelZ);
                // On the machine itself, not the squeezed model: a turning knob under a squeezed parent would shear.
                var k = model.Find("scp914_knob"); if (k) Object.DestroyImmediate(k.gameObject);   // MakeDial builds a bigger one
                var b = model.Find("scp914_button"); if (b) { b.SetParent(go.transform, false); b.localPosition = ButtonAt; b.localScale = Vector3.one * ButtonScale * C; }
            }
            // Solid body in the middle; each booth is a back, outer side, roof, floor and the wall over its doorway.
            var box = Build.LastBox;
            CandyValuables.FitBox(box, new Bounds(S(new Vector3(0f, 0.334f, 0.114f)), S(new Vector3(0.93f, 0.668f, 0.687f))), 1f);   // trimmed: flat back, lower top
            foreach (float sx in new[] { 1f, -1f })
            {
                Wall(box, S(new Vector3(sx * 0.85f, 0.383f, -0.22f)), S(new Vector3(0.76f, 0.766f, 0.04f)));   // back
                Wall(box, S(new Vector3(sx * 1.21f, 0.383f, 0.02f)), S(new Vector3(0.04f, 0.766f, 0.46f)));    // outer side
                Wall(box, S(new Vector3(sx * 0.85f, 0.741f, 0.02f)), S(new Vector3(0.76f, 0.05f, 0.46f)));     // roof
                Wall(box, S(new Vector3(sx * 0.85f, 0.015f, 0.02f)), S(new Vector3(0.76f, 0.03f, 0.46f)));     // floor
                Wall(box, S(new Vector3(sx * 0.85f, 0.65f, 0.19f)), S(new Vector3(0.76f, 0.23f, 0.07f)));      // over the doorway
            }
            go.AddComponent<Scp914>();
            Prefab = Build.RegisterLoot(go, false);
        }

        /// <summary>Where the packer put the booths, knob and button (scp914_layout.txt, metres).</summary>
        static void ReadLayout()
        {
            try
            {
                foreach (var line in SlAssets.LoadText("scp914_layout").Split((char)10))
                {
                    var f = line.Trim().Split(' ');
                    if (f.Length < 4) continue;
                    var ci = System.Globalization.CultureInfo.InvariantCulture;
                    var v = new Vector3(float.Parse(f[1], ci), float.Parse(f[2], ci), float.Parse(f[3], ci));
                    switch (f[0])
                    {
                        case "stretch": K = v; break;
                        case "intake": Intake = new Vector3(v.x, 0f, v.z); break;
                        case "output": Output = new Vector3(v.x, 0f, v.z); break;
                        case "knob": KnobAt = v; break;
                        case "button": ButtonAt = v; break;
                    }
                }
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("SCP-914 layout: " + e.Message); }
            Intake.y = 0.28f * K.y; Output.y = 0.25f * K.y;
            // The model's space -> the machine's (the model is squeezed).
            Intake = Vector3.Scale(Intake, Squeeze); Output = Vector3.Scale(Output, Squeeze);
            KnobAt = Vector3.Scale(KnobAt, Squeeze); ButtonAt = Vector3.Scale(ButtonAt, Squeeze);
        }

        protected override void Awake()
        {
            base.Awake();
            var model = transform.Find("SL Model");
            button = transform.Find("scp914_button");
            knobAngle = Dial(setting);
            MakeDoors(model);
            MakeDial(model);
        }

        /// <summary>
        /// A dial you can read from across the room: a brass plate with the five settings on an arc (tools/make_914_dial.py)
        /// and a big knob with a pale pointer, on the panel where SL's little knob was.
        /// </summary>
        void MakeDial(Transform model)
        {
            var bodyR = model ? model.Find("scp914_12")?.GetComponent<MeshRenderer>() : null;
            Material Mat(string name, Texture tex, Color c)
            {
                if (!bodyR || !bodyR.sharedMaterial) return null;
                var m = new Material(bodyR.sharedMaterial) { name = name, mainTexture = tex, color = c };
                if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
                return m;
            }
            GameObject Part(PrimitiveType type, Transform parent, Vector3 at, Vector3 size, Material m, string name)
            {
                var g = GameObject.CreatePrimitive(type);
                Destroy(g.GetComponent<Collider>());
                g.name = name;
                g.transform.SetParent(parent, false);
                g.transform.localPosition = at; g.transform.localScale = size;
                if (m) g.GetComponent<MeshRenderer>().sharedMaterial = m;
                return g;
            }
            float z = 0.53f * C;                                     // just proud of the machine's front
            Vector3 centre = new Vector3(KnobAt.x, KnobAt.y, z);
            // The plate: 0.48 x 0.36 m, the knob's centre 0.06 m below its middle. A quad faces -z: turned to face out.
            var plate = Part(PrimitiveType.Quad, transform, centre + new Vector3(0f, 0.06f, 0.002f) * C, new Vector3(0.48f, 0.36f, 1f) * C,
                Mat("SCP-914 Dial", dialTex, Color.white), "SCP-914 Dial Plate");
            plate.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            // The knob: a dark cap and a pale pointer that turns with it.
            knob = new GameObject("SCP-914 Knob").transform;
            knob.SetParent(transform, false);
            knob.localPosition = centre;
            var cap = Part(PrimitiveType.Cylinder, knob, new Vector3(0f, 0f, 0.028f) * C, new Vector3(0.15f, 0.025f, 0.15f) * C,
                Mat("SCP-914 Knob", null, new Color(0.13f, 0.11f, 0.09f)), "Cap");
            cap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // its axis out of the plate
            Part(PrimitiveType.Cube, knob, new Vector3(0.058f, 0f, 0.058f) * C, new Vector3(0.08f, 0.02f, 0.012f) * C,
                Mat("SCP-914 Pointer", null, new Color(0.92f, 0.88f, 0.75f)), "Pointer");
        }

        /// <summary>
        /// Each booth's doorway (in the packed layout: x 0.47..1.23 either side, y 0.03..0.545, front at z 0.225) gets a
        /// plain steel door hinged on its outer edge. Looks only: no collider, so it never knocks loot about.
        /// </summary>
        void MakeDoors(Transform model)
        {
            var bodyR = model ? model.Find("scp914_12")?.GetComponent<MeshRenderer>() : null;
            Material steel = null;
            if (bodyR && bodyR.sharedMaterial)
            {
                steel = new Material(bodyR.sharedMaterial) { name = "SCP-914 Door", mainTexture = null };
                if (steel.HasProperty("_BumpMap")) steel.SetTexture("_BumpMap", null);
                steel.color = new Color(0.42f, 0.42f, 0.44f);
            }
            float w = 0.74f, h = 0.51f;
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? 1f : -1f;
                var hinge = new GameObject(i == 0 ? "SCP-914 Intake Door" : "SCP-914 Output Door").transform;
                hinge.SetParent(transform, false);
                hinge.localPosition = S(new Vector3(sx * 1.225f, 0.03f, 0.23f));
                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(panel.GetComponent<Collider>());
                panel.name = "Panel";
                panel.transform.SetParent(hinge, false);
                Vector3 size = S(new Vector3(w, h, 0.015f));
                panel.transform.localScale = size;
                panel.transform.localPosition = new Vector3(-sx * size.x / 2f, size.y / 2f, size.z / 2f);
                var r = panel.GetComponent<MeshRenderer>();
                if (steel) r.sharedMaterial = steel;
                // A handle near the free edge.
                var handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(handle.GetComponent<Collider>());
                handle.name = "Handle";
                handle.transform.SetParent(hinge, false);
                handle.transform.localScale = S(new Vector3(0.02f, 0.08f, 0.02f));
                handle.transform.localPosition = new Vector3(-sx * size.x * 0.9f, size.y * 0.5f, size.z + handle.transform.localScale.z / 2f);
                if (steel) handle.GetComponent<MeshRenderer>().sharedMaterial = steel;
                doors[i] = hinge;
            }
            SetDoors(1f);
            // SL's machine stood on its room's floor and has no underside: a steel base under the whole footprint
            // (the packed model is 3.1 x 1.07 m across, z -0.55..0.52), so it isn't see-through from below.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(floor.GetComponent<Collider>());
            floor.name = "SCP-914 Base";
            floor.transform.SetParent(transform, false);
            floor.transform.localScale = Vector3.Scale(new Vector3(3.1f, 0.012f, 1.07f), Squeeze);
            floor.transform.localPosition = Vector3.Scale(new Vector3(0f, 0.006f, -0.015f), Squeeze);
            if (steel) floor.GetComponent<MeshRenderer>().sharedMaterial = steel;
        }

        void SetDoors(float open)
        {
            for (int i = 0; i < 2; i++)
                if (doors[i]) doors[i].localRotation = Quaternion.Euler(0f, (i == 0 ? 1f : -1f) * DoorOpenAngle * open, 0f);   // swings out, toward +z
        }

        /// <summary>
        /// The pointer (along the knob's +x at 0°) points at the plate's labels: Rough on your left as you face the
        /// machine (its +x), 1:1 straight up, Very Fine on your right.
        /// </summary>
        static float Dial(int s) => 45f * s;

        void LateUpdate()
        {
            float target = Time.time < shutUntil ? 0f : 1f;
            float was = doorOpen;
            doorOpen = Mathf.MoveTowards(doorOpen, target, Time.deltaTime * (target < 0.5f ? 3f : 1.2f));   // slams shut, eases open
            if (doorOpen != was) SetDoors(Mathf.SmoothStep(0f, 1f, doorOpen));
            if (knob)
            {
                knobAngle = Mathf.MoveTowardsAngle(knobAngle, Dial(setting), Time.deltaTime * 360f);
                knob.localRotation = Quaternion.Euler(0f, 0f, knobAngle);
            }
            if (button)
            {
                pressed = Mathf.MoveTowards(pressed, 0f, Time.deltaTime);
                button.localPosition = ButtonAt - new Vector3(0f, 0f, pressed > 0f ? 0.012f * ButtonScale : 0f);
            }
        }

        internal static void Wall(BoxCollider template, Vector3 centre, Vector3 size)
        {
            var copy = Object.Instantiate(template.gameObject, template.transform.parent, false);
            copy.name = template.gameObject.name + " (part)";
            CandyValuables.FitBox(copy.GetComponent<BoxCollider>(), new Bounds(centre, size), 1f);
        }

        protected override void HostWork(PlayerAvatar p)
        {
            setting = (setting + 1) % Settings.Length;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(DialRPC), RpcTarget.All, setting);
            else DialRPC(setting);
        }

        [PunRPC]
        public void DialRPC(int s, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            setting = s;
            SlAssets.Play(ding, transform.position, transform, 0.5f);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsHost || busy || !SemiFunc.RunIsLevel()) return;
            scan -= Time.deltaTime;
            if (scan > 0f) return;
            scan = 0.25f;
            var loot = LootInside(Intake, BoothHalf);
            loot.AddRange(ItemsInside(Intake, BoothHalf));
            inside = loot.Count > 0 ? inside + 0.25f : 0f;
            if (inside >= 2f) StartCoroutine(Refine(loot));
        }

        /// <summary>Host: has 914 already refined this upward? Marks it if not. (Stops Fine being run forever for money.)</summary>
        static bool Refined(PhysGrabObject pgo)
        {
            if (pgo.GetComponent<RefinedMark>()) return true;
            pgo.gameObject.AddComponent<RefinedMark>();
            return false;
        }
        internal class RefinedMark : MonoBehaviour { }

        IEnumerator Refine(List<PhysGrabObject> loot)
        {
            busy = true; inside = 0f;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(WorkingRPC), RpcTarget.All);
            else WorkingRPC();
            yield return new WaitForSeconds(3f);
            // Only what is still in the booth now (the doors don't hold anything in).
            var still = LootInside(Intake, BoothHalf);
            still.AddRange(ItemsInside(Intake, BoothHalf));
            loot.RemoveAll(p => !still.Contains(p) || (p && p.playerGrabbing.Count > 0));
            foreach (var pgo in loot)
            {
                if (!pgo || pgo.dead) continue;
                var ia = pgo.GetComponent<ItemAttributes>();
                if (ia && !pgo.GetComponent<ValuableObject>()) { RefineItem(pgo, ia); continue; }
                var v = pgo.GetComponent<ValuableObject>();
                float value = v ? v.dollarValueCurrent : 0f;
                switch (setting)
                {
                    case 0:   // Rough: ground to dust
                        var impact = pgo.GetComponent<PhysGrabObjectImpactDetector>();
                        if (impact) impact.DestroyObject(true, true);
                        Say("SCP-914 (Rough): nothing comes out but dust.");
                        continue;
                    case 1: if (v) SetValue(v, value * 0.5f); break;
                    case 2: if (v) SetValue(v, value * Random.Range(0.8f, 1.25f)); break;
                    case 3:
                        if (v && Refined(pgo)) { SetValue(v, value * Random.Range(0.8f, 1.25f)); break; }   // only once
                        if (v) SetValue(v, value * Random.Range(1.2f, 1.6f));
                        break;
                    case 4:
                        if (Random.value < Plugin.MachineVeryFineRisk.Value)
                        {
                            Vector3 at = transform.TransformPoint(Output);
                            var imp = pgo.GetComponent<PhysGrabObjectImpactDetector>();
                            if (imp) imp.DestroyObject(true, true);
                            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(BangRPC), RpcTarget.All, at);
                            else BangRPC(at);
                            continue;
                        }
                        if (v && Refined(pgo)) { SetValue(v, value * Random.Range(0.8f, 1.25f)); break; }   // only once
                        if (v) SetValue(v, value * Random.Range(2f, 3f));
                        break;
                }
                pgo.Teleport(transform.TransformPoint(Output), transform.rotation);
                if (v) Say($"SCP-914 ({Settings[setting]}): ${Mathf.RoundToInt(v.dollarValueCurrent)}");
            }
            busy = false;
        }

        /// <summary>Shop items (not loot) sitting in the intake booth.</summary>
        List<PhysGrabObject> ItemsInside(Vector3 localCentre, Vector3 halfSize)
        {
            var found = new List<PhysGrabObject>();
            foreach (var c in Physics.OverlapBox(transform.TransformPoint(localCentre), halfSize, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                var pgo = c.GetComponentInParent<PhysGrabObject>();
                if (!pgo || pgo == physGrabObject || found.Contains(pgo) || pgo.dead || pgo.playerGrabbing.Count > 0) continue;
                if (!pgo.GetComponent<ItemAttributes>() || pgo.GetComponent<ValuableObject>()) continue;
                found.Add(pgo);
            }
            return found;
        }

        /// <summary>
        /// Items: on Fine or Very Fine, a handgun comes out as an A7 and a shotgun as a COM-45 (the easter eggs).
        /// Rough grinds any item to dust; anything else passes through unchanged.
        /// </summary>
        void RefineItem(PhysGrabObject pgo, ItemAttributes ia)
        {
            string from = ia.item ? ia.item.name : pgo.name;
            Vector3 at = transform.TransformPoint(Output);
            Item to = null;
            if (setting >= 3)
            {
                if (from.Contains("Gun Handgun")) to = Weapons.A7Item;
                else if (from.Contains("Gun Shotgun")) to = Weapons.Com45Item;
            }
            if (setting == 0 || to)
            {
                if (StatsManager.instance && !string.IsNullOrEmpty(ia.instanceName) && StatsManager.instance.item.ContainsKey(ia.instanceName))
                    StatsManager.instance.ItemRemove(ia.instanceName);
                var impact = pgo.GetComponent<PhysGrabObjectImpactDetector>();
                if (impact) impact.DestroyObject(false, true);
                else if (SemiFunc.IsMultiplayer()) PhotonNetwork.Destroy(pgo.gameObject);
                else Object.Destroy(pgo.gameObject);
            }
            if (setting == 0) { Say("SCP-914 (Rough): nothing comes out but dust."); return; }
            if (to)
            {
                var made = REPOLib.Modules.Items.SpawnItem(to, at, transform.rotation);
                if (made) StartCoroutine(Keep(to, made));
                Say($"SCP-914 ({Settings[setting]}): out comes an {to.itemName}!".Replace("an COM", "a COM"));
                return;
            }
            pgo.Teleport(at, transform.rotation);
        }

        [PunRPC]
        public void WorkingRPC(PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SlAssets.Play(clockwork, transform.position, transform, 1f, 20f);
            pressed = 0.5f;
            shutUntil = Time.time + 3.1f;   // the refine takes 3 s
            GameDirector.instance.CameraImpact.ShakeDistance(2f, 1f, 8f, transform.position, 0.5f);
        }

        static ParticleScriptExplosion boom;

        [PunRPC]
        public void BangRPC(Vector3 at, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            Explode(at, 0.8f, 30, 60);
        }

        /// <summary>A grenade-style explosion (borrowed from the Rubber Duck), on this game.</summary>
        internal static void Explode(Vector3 at, float size, int damage, int enemyDamage)
        {
            if (!boom)
            {
                var duck = Resources.Load<GameObject>("Items/Item Rubber Duck");
                var duckBoom = duck ? duck.GetComponentInChildren<ParticleScriptExplosion>(true) : null;
                if (!duckBoom) return;
                var holder = new GameObject("SCPItems Explosions");
                DontDestroyOnLoad(holder);
                boom = holder.AddComponent<ParticleScriptExplosion>();
                FieldCopy.Values(duckBoom, boom);
            }
            boom.Spawn(at, size, damage, enemyDamage, 1.5f);
        }
    }

    /// <summary>
    /// SCP-1162, the hole in the wall. Push loot into the hole and something else comes back out: a random item.
    /// Reach in with nothing (hold it and press use) and it takes its price in blood instead.
    /// </summary>
    internal class Scp1162 : HeldLoot
    {
        internal static PrefabRef Prefab;
        /// <summary>Mod Test Kit's MISC tab: put one against the wall you face.</summary>
        internal static string SpawnForTest() => LevelExtras.PlaceForTest(Prefab, PlaceHalf, "SCP-1162");
        internal static readonly string[] Parts = { "scp1162" };
        const float K = 1.35f;                                            // the model is scaled up by this
        static readonly Vector3 Hole = new Vector3(0f, 0.38f, 0f) * K;
        internal static readonly Vector3 PlaceHalf = new Vector3(0.45f, 0.48f, 0.18f) * K;   // just over its own size, so its back sits close to the wall
        static AudioClip take;
        float inside, scan;
        int reaches;   // empty-handed reaches into this hole: each one costs more blood than the last

        protected override string Hint => Build.UseTag("SCP-1162");

        internal static void BuildAndRegister()
        {
            take = SlAssets.LoadSound("scp330_grab");
            var go = Build.Loot("Valuable SCP-1162", Build.BigLoot, Parts, ValuableVolume.Type.Big,
                Plugin.MachineValueMin.Value / 2, Plugin.MachineValueMax.Value / 2, scale: K);
            Build.Feel(go, "Heavy+", "Strong", "Concrete");             // a block of wall
            Build.Matte(go);   // tile and plaster
            var box = Build.LastBox;
            // A block of wall 0.82 x 0.95 x 0.34 (before K) with the hole through its middle (x +-0.26, y 0.13-0.63), closed at the back.
            CandyValuables.FitBox(box, new Bounds(new Vector3(0f, 0.065f, 0f) * K, new Vector3(0.82f, 0.13f, 0.34f) * K), 1f);
            Scp914.Wall(box, new Vector3(0f, 0.79f, 0f) * K, new Vector3(0.82f, 0.32f, 0.34f) * K);
            Scp914.Wall(box, new Vector3(-0.335f, 0.38f, 0f) * K, new Vector3(0.15f, 0.5f, 0.34f) * K);
            Scp914.Wall(box, new Vector3(0.335f, 0.38f, 0f) * K, new Vector3(0.15f, 0.5f, 0.34f) * K);
            Scp914.Wall(box, new Vector3(0f, 0.38f, -0.155f) * K, new Vector3(0.52f, 0.5f, 0.03f) * K);
            // A tall thin slab topples on the smallest knock. The game puts the centre of mass on a child of this name:
            // right at the floor, it rocks back onto its base instead of falling on its back.
            var com = go.transform.Find("Center of Mass") ?? new GameObject("Center of Mass").transform;
            com.SetParent(go.transform, false); com.localPosition = new Vector3(0f, 0.02f, 0f);
            go.AddComponent<Scp1162>();
            Prefab = Build.RegisterLoot(go, false);
        }

        protected override void HostWork(PlayerAvatar p)
        {
            if (!SemiFunc.RunIsLevel() || !p.playerHealth) return;
            int price = Plugin.HoleBloodPrice.Value + reaches * Plugin.HoleBloodRise.Value;
            reaches++;
            p.playerHealth.HurtOther(price, p.transform.position, false);
            Say("SCP-1162 takes its price in blood.");
            GiveItem();
        }

        protected override void Update()
        {
            base.Update();
            if (!IsHost || !SemiFunc.RunIsLevel()) return;
            scan -= Time.deltaTime;
            if (scan > 0f) return;
            scan = 0.2f;
            var loot = LootInside(Hole, new Vector3(0.2f, 0.2f, 0.15f) * K);
            loot.RemoveAll(l => l.GetComponentInChildren<SurplusValuable>());   // it won't take the money bag
            inside = loot.Count > 0 ? inside + 0.2f : 0f;
            if (inside < 0.8f) return;
            inside = 0f;
            var pgo = loot[0];
            var impact = pgo.GetComponent<PhysGrabObjectImpactDetector>();
            if (impact) impact.DestroyObject(false, true); else pgo.DestroyPhysGrabObject();
            GiveItem();
        }

        void GiveItem()
        {
            var pool = new List<Item>();
            foreach (var item in REPOLib.Modules.Items.AllItems)
            {
                if (!item || !item.prefab?.Prefab || item.disabled || !item.physicalItem) continue;
                var t = item.itemType;
                if (t == SemiFunc.itemType.item_upgrade || t == SemiFunc.itemType.player_upgrade || t == SemiFunc.itemType.power_crystal ||
                    t == SemiFunc.itemType.cart || t == SemiFunc.itemType.pocket_cart || t == SemiFunc.itemType.vehicle) continue;
                pool.Add(item);
            }
            if (pool.Count == 0) return;
            var pick = pool[Random.Range(0, pool.Count)];
            Vector3 at = transform.TransformPoint(Hole + new Vector3(0f, 0f, 0.45f) * K);
            var made = REPOLib.Modules.Items.SpawnItem(pick, at, transform.rotation);
            if (made) StartCoroutine(Keep(pick, made));
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(GiveRPC), RpcTarget.All, pick.itemName ?? pick.name);
            else GiveRPC(pick.itemName ?? pick.name);
        }

        [PunRPC]
        public void GiveRPC(string what, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SlAssets.Play(take, transform.position, transform, 1f);
            var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
            if (me && Vector3.Distance(me.transform.position, transform.position) < 6f && ItemInfoUI.instance)
                ItemInfoUI.instance.ItemInfoText(null, "SCP-1162 gives back: " + what);
        }
    }

    /// <summary>
    /// Host: the big SCP machines aren't part of the loot table. Each level may get one of each as an extra,
    /// placed somewhere with room for it away from the truck.
    /// </summary>
    internal class LevelExtras : MonoBehaviour
    {
        LevelGenerator done;

        void Update()
        {
            var level = LevelGenerator.Instance;
            if (!level || !level.Generated || level == done) return;
            done = level;
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel()) return;
            StartCoroutine(Place());
        }

        IEnumerator Place()
        {
            yield return new WaitForSeconds(2f);
            // One shared pool: up to MaxPerLevel rolls, each picking a machine not yet in the level by weight.
            var pool = new List<(PrefabRef prefab, Vector3 half, string label, float weight)>();
            if (Scp914.Prefab != null) pool.Add((Scp914.Prefab, Scp914.PlaceHalf, "SCP-914", Plugin.Machine914Weight.Value));
            if (Scp1162.Prefab != null) pool.Add((Scp1162.Prefab, Scp1162.PlaceHalf, "SCP-1162", Plugin.Machine1162Weight.Value));
            if (Scp294.Prefab != null) pool.Add((Scp294.Prefab, new Vector3(0.58f, 1.12f, 0.53f), "SCP-294", Plugin.Machine294Weight.Value));
            if (Scp142.Prefab != null) pool.Add((Scp142.Prefab, Scp142.PlaceHalf, "SCP-142", Plugin.SlotWeight.Value));
            if (Scp261.Prefab != null) pool.Add((Scp261.Prefab, Scp261.PlaceHalf, "SCP-261", Plugin.VendWeight.Value));
            if (Plugin.SpawnLootAtStart.Value)   // testing: every machine
            {
                foreach (var m in pool) TryPlaceAgainstWall(m.prefab, m.half, m.label);
                yield break;
            }
            pool.RemoveAll(m => m.weight <= 0f);
            for (int roll = 0; roll < Plugin.MachinePicks.Value && pool.Count > 0; roll++)
            {
                if (Random.value >= Plugin.MachineRollChance.Value) continue;
                float total = 0f; foreach (var m in pool) total += m.weight;
                float r = Random.value * total; int pick = pool.Count - 1;
                for (int i = 0; i < pool.Count; i++) { r -= pool[i].weight; if (r < 0f) { pick = i; break; } }
                var chosen = pool[pick]; pool.RemoveAt(pick);
                TryPlaceAgainstWall(chosen.prefab, chosen.half, chosen.label);
            }
        }

        /// <summary>Host, for the test kit: against the wall the camera faces (within 8 m), else on the floor in front.</summary>
        internal static string PlaceForTest(PrefabRef prefab, Vector3 half, string label)
        {
            if (prefab == null) return label + " isn't registered";
            if (!SemiFunc.IsMasterClientOrSingleplayer()) return "Only the host can place " + label;
            var me = PlayerAvatar.instance;
            if (!me) return "Join a level first";
            Physics.SyncTransforms();
            var cam = Camera.main ? Camera.main.transform : me.transform;
            int walls = LayerMask.GetMask("Default");
            Vector3 f = cam.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = me.transform.forward; f.Normalize();
            Vector3 origin = me.transform.position + Vector3.up * 0.6f;
            Vector3 at; Quaternion rot;
            if (Physics.Raycast(origin, f, out var hit, 8f, walls, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.3f)
            {
                Vector3 n = hit.normal; n.y = 0f; n.Normalize();
                rot = Quaternion.LookRotation(n);
                at = hit.point + n * (half.z + 0.05f);
            }
            else { rot = Quaternion.LookRotation(-f); at = me.transform.position + f * (1.2f + half.z); }
            if (!Physics.Raycast(new Vector3(at.x, me.transform.position.y + 1f, at.z), Vector3.down, out var floor, 3f, walls, QueryTriggerInteraction.Ignore))
                return "No floor there for " + label;
            Build.Spawn(prefab, floor.point + Vector3.up * 0.03f, rot);
            return $"Placed {label} {Vector3.Distance(floor.point, me.transform.position):0.0} m away";
        }

        /// <summary>
        /// Host: stand it with its back (-z) flush to a wall, facing into the room. From a random path point, look
        /// out in eight directions for the nearest wall; falls back to TryPlace if no spot in the level has one.
        /// </summary>
        internal static bool TryPlaceAgainstWall(PrefabRef prefab, Vector3 half, string label)
        {
            var points = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
            if (points == null || points.Count == 0) return false;
            int walls = LayerMask.GetMask("Default");
            int mask = SemiFunc.LayerMaskGetVisionObstruct();
            for (int tries = 0; tries < 40; tries++)
            {
                var pt = points[Random.Range(0, points.Count)];
                if (!pt || pt.Truck || pt.inStartRoom || (pt.Room && (pt.Room.Truck || pt.Room.Extraction))) continue;
                Vector3 origin = pt.transform.position + Vector3.up * 0.5f;
                RaycastHit best = default; float bestD = 3f;
                float spin = Random.Range(0f, 45f);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 dir = Quaternion.Euler(0f, spin + i * 45f, 0f) * Vector3.forward;
                    if (!Physics.Raycast(origin, dir, out var hit, bestD, walls, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(hit.normal.y) > 0.2f || hit.distance < half.z + 0.1f) continue;   // floors, slopes, or no room
                    best = hit; bestD = hit.distance;
                }
                if (!best.collider) continue;
                Vector3 n = best.normal; n.y = 0f; n.Normalize();
                var rot = Quaternion.LookRotation(n);                        // the hole faces away from the wall
                Vector3 at = best.point + n * (half.z + 0.03f);
                at.y = pt.transform.position.y + 0.05f;
                // A floor under it, and nothing in the way.
                if (!Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out var floor, 1f, walls, QueryTriggerInteraction.Ignore)) continue;
                at.y = floor.point.y + 0.03f;
                if (Physics.CheckBox(at + Vector3.up * (half.y + 0.05f), half, rot, mask, QueryTriggerInteraction.Ignore)) continue;
                Build.Spawn(prefab, at, rot);
                Plugin.Log.LogInfo($"Placed {label} against a wall in this level.");
                return true;
            }
            return TryPlace(prefab, half, label);
        }

        internal static bool TryPlace(PrefabRef prefab, Vector3 half, string label)
        {
            var points = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
            if (points == null || points.Count == 0) return false;
            int mask = SemiFunc.LayerMaskGetVisionObstruct();
            for (int tries = 0; tries < 30; tries++)
            {
                var pt = points[Random.Range(0, points.Count)];
                if (!pt || pt.Truck || pt.inStartRoom || (pt.Room && (pt.Room.Truck || pt.Room.Extraction))) continue;
                var rot = Quaternion.Euler(0f, Random.Range(0, 4) * 90f, 0f);
                Vector3 at = pt.transform.position + Vector3.up * 0.05f;
                if (Physics.CheckBox(at + Vector3.up * (half.y + 0.05f), half, rot, mask, QueryTriggerInteraction.Ignore)) continue;
                Build.Spawn(prefab, at, rot);
                Plugin.Log.LogInfo($"Placed {label} in this level.");
                return true;
            }
            Plugin.Log.LogInfo($"No room found for {label} in this level.");
            return false;
        }
    }
}
