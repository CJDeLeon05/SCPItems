using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace SCPItems
{
    /// <summary>
    /// SCP-2398, "K.O.": a plain baseball bat (REPO's own). Swung hard, any living thing it hits explodes,
    /// monsters and players alike. A gentle tap does nothing special.
    /// </summary>
    internal class KoBat : MonoBehaviour
    {
        internal const string PrefabName = "Item SCP 2398";
        PhotonView photonView;
        PhysGrabObject physGrabObject;
        HurtCollider hurt;
        float cooldown;

        internal static void BuildAndRegister()
        {
            var go = Build.ShopItem(PrefabName, "SCP-2398", "\"K.O.\" A plain baseball bat. Swing it hard enough and whatever living thing it hits explodes. Anything.",
                SemiFunc.itemType.melee, Plugin.BatPriceMin.Value, Plugin.BatPriceMax.Value, null, "Items/Item Melee Baseball Bat");
            go.AddComponent<KoBat>();
            Build.Register(go, "SCP-2398");
        }

        void Awake()
        {
            photonView = GetComponent<PhotonView>();
            physGrabObject = GetComponent<PhysGrabObject>();
        }

        void Start()
        {
            hurt = GetComponentInChildren<HurtCollider>(true);
            if (!hurt) return;
            hurt.onImpactEnemy.AddListener(HitEnemy);
            hurt.onImpactPlayer.AddListener(HitPlayer);
        }

        void Update() { if (cooldown > 0f) cooldown -= Time.deltaTime; }

        float SwingSpeed => physGrabObject && physGrabObject.rb && hurt ? physGrabObject.rb.GetPointVelocity(hurt.transform.position).magnitude : 0f;

        void HitEnemy()
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || cooldown > 0f || !hurt) return;
            var e = hurt.onImpactEnemyEnemy;
            if (!e || SwingSpeed < Plugin.BatSpeed.Value) return;
            cooldown = 0.6f;
            Vector3 at = e.CenterTransform ? e.CenterTransform.position : e.transform.position;
            Boom(at);
            if (e.HasHealth && e.Health) e.Health.Hurt(Plugin.BatEnemyDamage.Value, (at - transform.position).normalized);
        }

        /// <summary>The game only reports a player hit on that player's own game: pass it to the host, which decides.</summary>
        void HitPlayer()
        {
            if (!hurt) return;
            var p = hurt.onImpactPlayerAvatar;
            if (!p || !p.isLocal || p.isDisabled || !p.photonView) return;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(PlayerHitRPC), RpcTarget.MasterClient, p.photonView.ViewID);
            else PlayerHitRPC(p.photonView.ViewID);
        }

        [PunRPC]
        public void PlayerHitRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || cooldown > 0f) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!p || p.isDisabled || SwingSpeed < Plugin.BatSpeed.Value || !p.playerHealth) return;
            cooldown = 0.6f;
            Vector3 at = p.PlayerVisionTarget ? p.PlayerVisionTarget.VisionTransform.position : p.transform.position;
            Boom(at);
            p.playerHealth.HurtOther(9999, at, false);
        }

        void Boom(Vector3 at)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(BoomRPC), RpcTarget.All, at);
            else BoomRPC(at);
        }

        [PunRPC]
        public void BoomRPC(Vector3 at, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            Scp914.Explode(at, 0.6f, 10, 0);
        }
    }

    /// <summary>
    /// SCP-458, the never-ending pizza box. Loot that can't break. Hold it and press use and a hot slice
    /// comes out (then it needs a while). A slice is a snack: hold it, press use, eat it.
    /// </summary>
    internal class PizzaBox : HeldLoot
    {
        internal static PrefabRef SlicePrefab;
        float readyAt;

        protected override string Hint => Time.time >= readyAt ? Build.UseTag("SCP-458") : "SCP-458";

        internal static void BuildAndRegister()
        {
            var slice = Build.Loot("Valuable SCP-458 Slice", Build.SmallLoot, new[] { "scp458_slice" }, ValuableVolume.Type.Tiny, 50, 150, boxGrow: 1.4f, scale: 1.6f);
            Build.Feel(slice, "Light", null, "Gross Small");             // a slice of pizza
            Unbreakable(slice);
            Build.Matte(slice, 0.3f);   // a little sheen on the cheese
            slice.AddComponent<PizzaSlice>();
            SlicePrefab = Build.RegisterLoot(slice, false);

            var box = Build.Loot("Valuable SCP-458", Build.MediumLoot, new[] { "scp458_box" }, ValuableVolume.Type.Medium,
                Plugin.PizzaValueMin.Value, Plugin.PizzaValueMax.Value, boxGrow: 1f, scale: 1.4f);
            Build.Feel(box, "Light++", null, "Cardboard");               // a pizza box
            Unbreakable(box);
            Build.Matte(box);   // cardboard
            box.AddComponent<PizzaBox>();
            Build.RegisterLoot(box, Plugin.PizzaInLevels.Value);
        }

        internal static void Unbreakable(GameObject go)
        {
            var impact = go.GetComponent<PhysGrabObjectImpactDetector>();
            if (impact) { impact.isIndestructible = true; impact.destroyDisable = true; impact.indestructibleBreakEffects = false; }
        }

        protected override void HostWork(PlayerAvatar p)
        {
            if (Time.time < readyAt || SlicePrefab == null) return;
            readyAt = Time.time + Plugin.PizzaCooldown.Value;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(ReadyRPC), RpcTarget.Others, Plugin.PizzaCooldown.Value);
            Build.Spawn(SlicePrefab, transform.position + transform.up * 0.15f, transform.rotation);
        }

        [PunRPC]
        public void ReadyRPC(float wait, PhotonMessageInfo info = default)
        {
            if (SemiFunc.MasterOnlyRPC(info)) readyAt = Time.time + wait;
        }
    }

    internal class PizzaSlice : HeldLoot
    {
        bool eaten;
        protected override string Hint => Build.UseTag("Pizza");

        protected override void Awake()
        {
            base.Awake();
            PizzaBox.Unbreakable(gameObject);
        }

        protected override void HostWork(PlayerAvatar p)
        {
            if (eaten || !p.playerHealth) return;
            eaten = true;
            p.playerHealth.HealOther(Plugin.PizzaHeal.Value, true);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(EatRPC), RpcTarget.All, p.photonView.ViewID);
            else EatRPC(p.photonView.ViewID);
            var impact = GetComponent<PhysGrabObjectImpactDetector>();
            if (impact) impact.DestroyObject(false, true); else physGrabObject.DestroyPhysGrabObject();
        }

        [PunRPC]
        public void EatRPC(int viewID, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(viewID);
            if (p) SlAssets.Play(CandyValuables.Eat, p.transform.position, p.transform, 0.9f);
            if (p && p.isLocal && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "Exactly the pizza you wanted.");
        }
    }

    /// <summary>
    /// SCP-1056, the resizing tool. Press use and the loot nearest to it shrinks to half size (and gets much lighter),
    /// or, if it was already shrunk, grows back. Resized things don't last: a while later they decay and lose some value.
    /// </summary>
    internal class Resizer : UseItem
    {
        internal const string PrefabName = "Item SCP 1056";
        PhysGrabObject hostTarget;   // singleplayer: loot has no view IDs there, so the target is passed directly

        /// <summary>How many times a thing is shrunk, kept on the thing itself (view IDs are reused level to level).</summary>
        internal class Shrunk : MonoBehaviour { public int times; }
        protected override string Label => "SCP-1056";
        protected override float Cooldown => 1.5f;
        const float K = 1.8f;           // bigger than the real thing, so loot fits on it
        const float PlateTop = 0.115f;  // model space

        internal static void BuildAndRegister()
        {
            var parts = new[] { "scp1056" };
            var go = Build.ShopItem(PrefabName, "SCP-1056", "A resizing scale. Put loot on its plates and use it: it shrinks to half its size and weight (use again to grow it back). Resized things decay after a while.",
                SemiFunc.itemType.tool, Plugin.ResizerPriceMin.Value, Plugin.ResizerPriceMax.Value, parts, scale: K);
            BatteryGraft.Add(go, Build.Bounds(parts).size.y * K, "SCP-1056", bars: 3);
            // Collide like a scale: the low base with its plates (0.115 up), and the dial's column. Not one box up to the
            // top of the dial, which kept anything from sitting on the plates.
            var box = go.transform.Find("Semi Box Collider")?.GetComponent<BoxCollider>();
            if (box)
            {
                CandyValuables.FitBox(box, new Bounds(new Vector3(0f, PlateTop * 0.5f, 0f) * K, new Vector3(0.30f, PlateTop, 0.166f) * K), 1f);
                Scp914.Wall(box, new Vector3(-0.01f, 0.234f, 0f) * K, new Vector3(0.09f, 0.238f, 0.08f) * K);
            }
            Build.ShopSlot(go, SemiFunc.itemVolume.large);   // 0.64 m tall: the health pack's slot left it stuck through the shelf
            go.AddComponent<Resizer>();
            Build.Register(go, "SCP-1056");
        }

        protected override bool HostUse(PlayerAvatar player, out int data)
        {
            data = 0;
            // Whatever sits on the plates comes first.
            PhysGrabObject best = null; float bestD = float.MaxValue;
            Vector3 above = transform.TransformPoint(new Vector3(0f, PlateTop * K + 0.25f, 0f));
            foreach (var c in Physics.OverlapBox(above, new Vector3(0.17f * K, 0.27f, 0.1f * K), transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                var pgo = c.GetComponentInParent<PhysGrabObject>();
                if (!pgo || pgo == physGrabObject || pgo.dead || !pgo.GetComponent<ValuableObject>()) continue;
                float d = Vector3.Distance(pgo.centerPoint, above);
                if (d < bestD) { bestD = d; best = pgo; }
            }
            if (best) { data = best.photonView.ViewID; hostTarget = best; StartCoroutine(Decay(best)); return true; }
            bestD = Plugin.ResizerRange.Value;
            foreach (var c in Physics.OverlapSphere(transform.position, bestD, ~0, QueryTriggerInteraction.Ignore))
            {
                var pgo = c.GetComponentInParent<PhysGrabObject>();
                if (!pgo || pgo == physGrabObject || pgo.dead || !pgo.GetComponent<ValuableObject>()) continue;
                float d = Vector3.Distance(pgo.centerPoint, transform.position);
                if (d < bestD) { bestD = d; best = pgo; }
            }
            if (!best) { Tell(player, "SCP-1056: no loot close enough"); return false; }
            data = best.photonView.ViewID; hostTarget = best;
            StartCoroutine(Decay(best));
            return true;
        }

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            var view = SemiFunc.IsMultiplayer() ? PhotonView.Find(data) : null;
            var pgo = view ? view.GetComponent<PhysGrabObject>() : (SemiFunc.IsMultiplayer() ? null : hostTarget);
            if (!pgo) return;
            var mark = pgo.GetComponent<Shrunk>(); if (!mark) mark = pgo.gameObject.AddComponent<Shrunk>();
            bool grow = mark.times > 0;
            mark.times += grow ? -1 : 1;
            float k = grow ? 2f : 0.5f;
            pgo.transform.localScale *= k;
            pgo.massOriginal *= k * k;
            if (pgo.rb) pgo.rb.mass = pgo.massOriginal;
            SlAssets.Play(CandyValuables.Grab, pgo.transform.position, null, 0.8f);
            GameDirector.instance.CameraImpact.ShakeDistance(2f, 1f, 6f, pgo.transform.position, 0.1f);
        }

        /// <summary>Host: a while after resizing, the thing decays (once) and loses value.</summary>
        static IEnumerator Decay(PhysGrabObject pgo)
        {
            yield return new WaitForSeconds(Plugin.ResizerDecaySeconds.Value);
            if (!pgo || pgo.dead) yield break;
            var v = pgo.GetComponent<ValuableObject>();
            if (v) HeldLoot.SetValue(v, v.dollarValueCurrent * (1f - Plugin.ResizerDecayLoss.Value));
            var impact = pgo.GetComponent<PhysGrabObjectImpactDetector>();
            if (impact) impact.BreakLight(pgo.centerPoint);
        }
    }

    /// <summary>
    /// SCP-178, the 3D glasses. Use them and they go on your face: for a while every monster shows through the walls.
    /// But get close to one while you can see it and it notices you looking. Then they come off and need a while before
    /// they'll go on again. Each wearing costs a bar of battery.
    /// </summary>
    internal class Glasses : UseItem
    {
        internal const string PrefabName = "Item SCP 178";
        static Material seeThrough;
        bool on;                      // this game's player is the one wearing them
        PlayerAvatar wearer;          // everyone
        GameObject worn;              // the pair on the wearer's face, for everyone else to see
        float slashAt, nextMark, readyIn;
        float until, readyAt;         // host
        readonly Dictionary<Renderer, Material[]> marked = new Dictionary<Renderer, Material[]>();
        readonly List<Collider> hiddenCols = new List<Collider>();

        protected override string Label => "SCP-178";
        protected override bool Reusable => true;
        protected override float Cooldown => 0.4f;

        internal static void BuildAndRegister()
        {
            var parts = new[] { "scp178" };
            var go = Build.ShopItem(PrefabName, "SCP-178", "3D glasses. Put them on (use) and for a while you can see every monster through the walls. Don't get close to one while you're looking.",
                SemiFunc.itemType.tool, Plugin.GlassesPriceMin.Value, Plugin.GlassesPriceMax.Value, parts, scale: 1.6f);
            BatteryGraft.Add(go, Build.Bounds(parts).size.y * 1.6f, "SCP-178");
            go.AddComponent<Glasses>();
            Build.Register(go, "SCP-178");
        }

        // ------------------------------------------------------------------ host

        protected override bool HostUse(PlayerAvatar player, out int data)
        {
            data = 0;
            if (wearer || player.isTumbling) return false;
            if (Time.time < readyAt) { Reject(player); return false; }
            until = Time.time + Plugin.GlassesSeconds.Value;
            return true;
        }

        protected override void Update()
        {
            base.Update();
            if (readyIn > 0f) readyIn -= Time.deltaTime;
            if (!wearer && readyIn > 0f && physGrabObject && physGrabObject.grabbedLocal && ItemInfoUI.instance)
                ItemInfoUI.instance.ItemInfoText(null, $"SCP-178: ready in {Mathf.CeilToInt(readyIn)}s");
            if (IsHost && (object)wearer != null && !wearer) HostTakeOff();   // the wearer left the game
            if (IsHost && wearer)
            {
                // Ride along, hidden and out of physics, so they come off where the wearer is.
                if (physGrabObject && physGrabObject.rb) { physGrabObject.rb.isKinematic = true; transform.position = wearer.transform.position + Vector3.up * 0.4f; }
                if (wearer.isDisabled || Time.time >= until) HostTakeOff();
            }
            if (!on) { if (marked.Count > 0) Unmark(); return; }
            Mark();
            var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
            if (!me || me.isDisabled) return;
            foreach (var e in Enemies())
            {
                if (Vector3.Distance(e.transform.position, me.transform.position) > 1.8f || Time.time < slashAt) continue;
                slashAt = Time.time + 5f;   // it noticed you looking: one slash, then the glasses come off
                if (me.playerHealth) me.playerHealth.Hurt(Plugin.GlassesSlash.Value, false);
                SlAssets.Play(CandyValuables.Crunch, me.transform.position, me.transform, 0.7f);
                if (ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "It saw you looking.");
                if (IsHost) HostTakeOff();
                else photonView.RPC(nameof(NoticedRPC), RpcTarget.MasterClient);
                break;
            }
        }

        /// <summary>Still recharging: like the cap, they jump out of your hand.</summary>
        void Reject(PlayerAvatar player)
        {
            float left = Mathf.Max(0f, readyAt - Time.time);
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(RejectRPC), RpcTarget.All, player.photonView.ViewID, left);
            else RejectRPC(player.photonView.ViewID, left);
            if (!physGrabObject || !physGrabObject.rb) return;
            physGrabObject.rb.AddForce(Vector3.up * 1.2f, ForceMode.Impulse);
            physGrabObject.rb.AddTorque(Random.insideUnitSphere * 0.05f, ForceMode.Impulse);
        }

        [PunRPC]
        public void RejectRPC(int playerViewID, float left, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            readyIn = left;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (player && player.isLocal) Release(player);
            SlAssets.Play(CapModel.SoundOff, transform.position, null, 0.35f, 8f);
        }

        /// <summary>Host: the wearer was slashed, so the glasses come off (only the wearer can ask).</summary>
        [PunRPC]
        public void NoticedRPC(PhotonMessageInfo info = default)
        {
            if (!IsHost || !wearer || info.Sender == null || info.Sender != wearer.photonView.Owner) return;
            HostTakeOff();
        }

        void HostTakeOff()
        {
            var w = wearer;
            float cooldown = Plugin.GlassesCooldown.Value;
            readyAt = Time.time + cooldown;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(OffRPC), RpcTarget.All, cooldown);
            else OffRPC(cooldown);
            if (!physGrabObject || !physGrabObject.rb) return;
            physGrabObject.rb.isKinematic = false;
            if (!w) return;   // they left: the glasses drop where they were riding
            Vector3 fwd = w.transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            physGrabObject.Teleport(w.transform.position + fwd * 0.4f + Vector3.up * 0.7f, Quaternion.LookRotation(fwd));
            physGrabObject.rb.linearVelocity = Vector3.up * 1.5f + fwd;
        }

        // ------------------------------------------------------------------ everyone

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            wearer = player;
            if (player.isLocal) { Release(player); on = true; }
            Show(false);
            if (!player.isLocal) PutOn(player);
            SlAssets.Play(CapModel.SoundOn, player.transform.position, player.transform, player.isLocal ? 0.8f : 1f);
        }

        [PunRPC]
        public void OffRPC(float cooldown, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (wearer) SlAssets.Play(CapModel.SoundOff, wearer.transform.position, wearer.transform, wearer.isLocal ? 0.8f : 1f);
            wearer = null; on = false; readyIn = cooldown;
            Unmark();
            if (worn) Destroy(worn);
            Show(true);
        }

        void Show(bool show)
        {
            var model = transform.Find("SL Model");
            if (model) foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = show;
            if (!show) { hiddenCols.Clear(); foreach (var c in GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; hiddenCols.Add(c); } }
            else { foreach (var c in hiddenCols) if (c) c.enabled = true; hiddenCols.Clear(); }
        }

        /// <summary>A copy of the glasses on the wearer's face, for everyone else to see (the wearer would only see the
        /// inside of the lenses).</summary>
        void PutOn(PlayerAvatar player)
        {
            if (worn) Destroy(worn);
            var model = transform.Find("SL Model");
            var src = model ? model.GetComponentInChildren<MeshFilter>(true) : null;
            var anchor = player.playerAvatarVisuals ? player.playerAvatarVisuals.attachPointTopHeadMiddle : null;
            if (!src || !anchor) return;
            worn = new GameObject("SCP-178 (worn)") { layer = anchor.gameObject.layer };
            worn.transform.SetParent(anchor, false);
            worn.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
            worn.AddComponent<MeshRenderer>().sharedMaterial = src.GetComponent<MeshRenderer>().sharedMaterial;
            Seat();
        }

        /// <summary>Lenses just in front of the eyes, arms back over the head, following the head as it moves.</summary>
        void Seat()
        {
            if (!worn || !wearer) return;
            Vector3 eyes = wearer.PlayerVisionTarget && wearer.PlayerVisionTarget.VisionTransform
                ? wearer.PlayerVisionTarget.VisionTransform.position : wearer.transform.position + Vector3.up * 1.4f;
            var head = worn.transform.parent;
            Vector3 fwd = head.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = wearer.transform.forward;
            var rot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            worn.transform.rotation = rot;
            worn.transform.localScale = Vector3.one * 1.6f / Mathf.Max(0.0001f, head.lossyScale.x);
            worn.transform.position = eyes + fwd.normalized * 0.13f - rot * new Vector3(0f, 0.0175f * 1.6f, 0f);
        }

        void LateUpdate() { Seat(); LateUpdateTint(); }

        static IEnumerable<Enemy> Enemies()
        {
            var dir = EnemyDirector.instance;
            if (!dir || dir.enemiesSpawned == null) yield break;
            foreach (var parent in dir.enemiesSpawned)
                if (parent && parent.Spawned && parent.Enemy) yield return parent.Enemy;
        }

        void Mark()
        {
            if (!seeThrough)
            {
                var sh = Shader.Find("Hidden/Internal-Colored");
                if (!sh) return;
                seeThrough = new Material(sh) { name = "SCP-178 See-through", color = new Color(1f, 0.15f, 0.1f, 0.45f) };
                seeThrough.SetInt("_ZTest", (int)CompareFunction.Always);
                seeThrough.SetInt("_ZWrite", 0);
                seeThrough.SetInt("_Cull", (int)CullMode.Off);
                seeThrough.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                seeThrough.SetInt("_DstBlend", (int)BlendMode.One);
                seeThrough.renderQueue = 4000;
            }
            if (Time.time < nextMark) return;
            nextMark = Time.time + 0.5f;
            foreach (var e in Enemies())
            {
                var root = e.GetComponentInParent<EnemyParent>();
                foreach (var r in root ? root.GetComponentsInChildren<Renderer>() : e.GetComponentsInChildren<Renderer>())
                {
                    if (!r || marked.ContainsKey(r) || !(r is SkinnedMeshRenderer || r is MeshRenderer) || !r.enabled) continue;
                    var mats = r.sharedMaterials;
                    marked[r] = mats;
                    var more = new Material[mats.Length + 1];
                    mats.CopyTo(more, 0); more[mats.Length] = seeThrough;
                    r.sharedMaterials = more;
                }
            }
        }

        void Unmark()
        {
            foreach (var kv in marked) if (kv.Key) kv.Key.sharedMaterials = kv.Value;
            marked.Clear();
        }

        void OnDisable() { Unmark(); if (worn) Destroy(worn); if (hiddenCols.Count > 0) Show(true); if (tinted) { tinted = false; Anaglyph.Set(false); } }

        /// <summary>The wearer's view through the lenses: the picture doubled in red and cyan, a little apart, like a 3D
        /// film seen with the wrong glasses. Two tinted copies of the game's camera image, laid just over it and under the HUD.</summary>
        static class Anaglyph
        {
            static UnityEngine.UI.RawImage red, cyan;

            internal static void Set(bool show)
            {
                if (show && !red) Make();
                if (red) red.enabled = show;
                if (cyan) cyan.enabled = show;
            }

            static void Make()
            {
                var rtm = RenderTextureMain.instance;
                if (!rtm || !rtm.renderTexture) return;
                UnityEngine.UI.RawImage world = null;
                foreach (var img in Object.FindObjectsByType<UnityEngine.UI.RawImage>(FindObjectsSortMode.None))
                    if (img.texture == rtm.renderTexture && img != rtm.overlayRawImage) { world = img; break; }
                if (!world) { Plugin.Log.LogWarning("SCP-178: couldn't find the game's view to tint."); return; }
                red = Ghost(world, "SCP-178 Red", new Color(1f, 0.05f, 0.05f, 0.32f), -1f);
                cyan = Ghost(world, "SCP-178 Cyan", new Color(0.05f, 0.85f, 1f, 0.32f), 1f);
            }

            static UnityEngine.UI.RawImage Ghost(UnityEngine.UI.RawImage world, string name, Color color, float side)
            {
                var go = new GameObject(name, typeof(RectTransform)) { layer = world.gameObject.layer };
                var rt = (RectTransform)go.transform;
                rt.SetParent(world.transform, false);
                rt.SetSiblingIndex(0);                    // drawn right after the picture, before anything else on it
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                float dx = world.rectTransform.rect.width * 0.012f * side;
                rt.offsetMin = new Vector2(dx, 0f); rt.offsetMax = new Vector2(dx, 0f);
                var img = go.AddComponent<UnityEngine.UI.RawImage>();
                img.texture = world.texture; img.uvRect = world.uvRect; img.color = color; img.raycastTarget = false;
                img.enabled = false;
                return img;
            }
        }

        bool tinted;
        void LateUpdateTint()
        {
            if (on == tinted) return;
            tinted = on;
            Anaglyph.Set(on);
        }

        // Without the see-through shader: red brackets around each monster on screen.
        void OnGUI()
        {
            if (Build.MenuOpen) return;   // the game's menus (pause, settings, chat pop-ups) draw over the top of everything
            if (!on || Event.current.type != EventType.Repaint) return;
            if (seeThrough) return;
            var cam = Camera.main;
            if (!cam) return;
            var old = GUI.color; GUI.color = new Color(1f, 0.2f, 0.15f, 0.85f);
            foreach (var e in Enemies())
            {
                var sp = cam.WorldToScreenPoint(e.transform.position + Vector3.up);
                if (sp.z <= 0f) continue;
                float s = Mathf.Clamp(600f / sp.z, 12f, 120f);
                var r = new Rect(sp.x - s / 2, Screen.height - sp.y - s, s, s * 2);
                GUI.DrawTexture(new Rect(r.x, r.y, r.width, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(r.x, r.yMax, r.width, 2), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(r.x, r.y, 2, r.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(r.xMax, r.y, 2, r.height), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }
    }
}
