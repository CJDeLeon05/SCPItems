using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-330 as loot. The bowl is a medium valuable REPO places in levels like any other; when one appears,
    /// the host fills it with a handful of candies. Candies are tiny valuables registered only as network
    /// prefabs, so a level never places one by itself: no bowl without candy, no candy without a bowl.
    /// Both are built on clones of vanilla valuables (value, durability, physics, audio come along) with SL's models.
    /// </summary>
    internal static class CandyValuables
    {
        public const string BowlName = "Valuable SCP-330 Bowl";
        static readonly string[] BowlBases = { "Valuables/03 Medium/Valuable Manor Trophy", "Valuables/03 Medium/Valuable Manor Bottle", "Valuables/03 Medium/Valuable Arctic Fan" };
        static readonly string[] CandyBases = { "Valuables/02 Small/Valuable Wizard Love Potion", "Valuables/02 Small/Valuable Golden Pumpkin Small" };

        internal static PrefabRef BowlPrefab, ArmPrefab;
        internal static readonly Dictionary<Candy, PrefabRef> CandyPrefabs = new Dictionary<Candy, PrefabRef>();
        internal static AudioClip Eat, Crunch, Grab, Red, Green, Rainbow, Evil;

        public static void BuildAndRegister()
        {
            Eat = SlAssets.LoadSound("scp330_eat"); Crunch = SlAssets.LoadSound("scp330_crunch"); Grab = SlAssets.LoadSound("scp330_grab");
            Red = SlAssets.LoadSound("scp330_red"); Green = SlAssets.LoadSound("scp330_green");
            Rainbow = SlAssets.LoadSound("scp330_rainbow"); Evil = SlAssets.LoadSound("scp330_evil");

            var holder = new GameObject("SCPItems Prefabs 330");
            holder.SetActive(false);
            holder.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(holder);

            var candyAlbedo = SlAssets.LoadTexture("scp330_candy_albedo");
            var candyNormal = SlAssets.LoadTexture("scp330_candy_normal", linear: true);

            // ----- Candies (never placed by a level; the bowl spawns them).
            foreach (Candy kind in System.Enum.GetValues(typeof(Candy)))
            {
                string id = kind.ToString().ToLowerInvariant();
                var candy = CloneValuable(CandyBases, "Valuable SCP-330 Candy " + kind, holder.transform, out var baseMat, out var box);
                Build.Feel(candy, "Light", "Strong+", "Pill bottle");      // a wrapped sweet
                var mesh = SlAssets.LoadMesh("scp330_" + id);
                AddModel(candy.transform, mesh, SlAssets.MakeMaterial(baseMat, "SCP-330 Candy", candyAlbedo, candyNormal));
                // Grab box a bit bigger than the candy (and never paper-thin), so it's easy to pick up.
                var gb = mesh.bounds;
                gb.size = Vector3.Max(gb.size * 1.3f, Vector3.one * 0.09f);
                FitBox(box, gb, 1f);
                SetValue(candy, ValuableVolume.Type.Tiny, Plugin.CandyValueMin.Value, Plugin.CandyValueMax.Value, "SCP-330 Candy");
                // Candies don't break: no value lost on bumps, never destroyed by impacts.
                var cid = candy.GetComponent<PhysGrabObjectImpactDetector>();
                if (cid) { cid.isIndestructible = true; cid.destroyDisable = true; cid.indestructibleBreakEffects = false; }
                candy.AddComponent<CandyValuable>().kind = kind;
                var prefabRef = REPOLib.Modules.NetworkPrefabs.RegisterNetworkPrefab("Valuables/" + candy.name, candy);
                if (prefabRef == null) throw new System.Exception($"REPOLib refused to register the {kind} candy.");
                CandyPrefabs[kind] = prefabRef;
            }

            // ----- Severed arms (SCP-330's greed): grabbable loot, spawned only when someone loses their arms.
            var arm = CloneValuable(CandyBases, "Valuable Severed Arm", holder.transform, out _, out var armBox);
            Build.Feel(arm, "Light++", "Strong", "Flesh Small");         // somebody's arm
            var armModel = new GameObject("SL Model") { layer = arm.layer };   // mesh and colour come from the player
            armModel.transform.SetParent(arm.transform, false);
            armModel.AddComponent<MeshFilter>();
            armModel.AddComponent<MeshRenderer>();
            SetValue(arm, ValuableVolume.Type.Small, Plugin.ArmValueMin.Value, Plugin.ArmValueMax.Value, "Severed Arm");
            arm.AddComponent<SeveredArm>().box = armBox;
            ArmPrefab = REPOLib.Modules.NetworkPrefabs.RegisterNetworkPrefab("Valuables/" + arm.name, arm);

            // ----- The bowl (placed in levels as generic loot).
            var bowl = CloneValuable(BowlBases, BowlName, holder.transform, out var bowlBase, out var bowlBox);
            Build.Feel(bowl, "Medium", "Default", "Ceramic Medium");     // a candy bowl
            var bowlMesh = SlAssets.LoadMesh("scp330_bowl");
            AddModel(bowl.transform, bowlMesh, SlAssets.MakeMaterial(bowlBase, "SCP-330 Bowl",
                SlAssets.LoadTexture("scp330_bowl_albedo"), SlAssets.LoadTexture("scp330_bowl_normal", linear: true)));
            BuildBowlColliders(bowlBox, bowlMesh.bounds);
            SetValue(bowl, ValuableVolume.Type.Medium, Plugin.BowlValueMin.Value, Plugin.BowlValueMax.Value, "SCP-330 Bowl");
            bowl.AddComponent<BowlValuable>();
            if (Plugin.BowlSpawns.Value)
            {
                BowlPrefab = REPOLib.Modules.Valuables.RegisterValuable(bowl);   // no preset list = every level
                if (BowlPrefab == null) throw new System.Exception("REPOLib refused to register the SCP-330 bowl.");
            }
            else BowlPrefab = REPOLib.Modules.NetworkPrefabs.RegisterNetworkPrefab("Valuables/" + bowl.name, bowl);
            Plugin.Log.LogInfo("Registered SCP-330 (bowl and candies).");
        }

        static Material solid;
        /// <summary>A plain solid vanilla material.</summary>
        static Material Solid()
        {
            if (solid) return solid;
            foreach (var path in Build.MediumLoot)
            {
                var g = Resources.Load<GameObject>(path);
                if (!g) continue;
                foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.sharedMaterial && r.sharedMaterial.renderQueue <= 2500) return solid = r.sharedMaterial;
            }
            return null;
        }

        /// <summary>A vanilla valuable with its own behaviour and looks stripped, ready for an SL model.</summary>
        internal static GameObject CloneValuable(string[] bases, string name, Transform holder, out Material baseMat, out BoxCollider box)
        {
            GameObject source = null;
            foreach (var path in bases) { source = Resources.Load<GameObject>(path); if (source && source.GetComponent<ValuableObject>()) break; }
            if (!source) throw new System.Exception("No vanilla valuable to build on (looked for " + string.Join(", ", bases) + ").");
            var go = Object.Instantiate(source, holder);
            go.name = name;

            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb && !(mb is ValuableObject) && (mb.GetType().Name.StartsWith("Valuable") || mb is Trap || mb is TVCartoonController)) Object.DestroyImmediate(mb);   // the Manor Television is a trap: grabbed, it plays its cartoon
            baseMat = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!baseMat && r is MeshRenderer) baseMat = r.sharedMaterial;
                r.enabled = false;
            }
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;

            box = null;
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                if (!box && c is BoxCollider b) { box = b; continue; }
                c.enabled = false;
            }
            if (!baseMat || baseMat.renderQueue > 2500) baseMat = Solid() ?? baseMat;   // the potion's first material is its glass: anything wearing it was see-through
            if (!box) throw new System.Exception($"\"{source.name}\" has no box collider to reuse.");
            // Vanilla colliders sit on children with their own offsets/scales: lift ours straight onto the root,
            // so sizes and positions are in the item's own space (where the model is).
            if (box.gameObject == go)
            {
                var child = new GameObject("Valuable Box Collider") { layer = go.layer, tag = go.tag };
                child.transform.SetParent(go.transform, false);
                var nb = child.AddComponent<BoxCollider>();
                nb.sharedMaterial = box.sharedMaterial;
                box.enabled = false;
                box = nb;
            }
            else box.transform.SetParent(go.transform, false);
            return go;
        }

        static void AddModel(Transform parent, Mesh mesh, Material mat)
        {
            var m = new GameObject("SL Model") { layer = parent.gameObject.layer };
            m.transform.SetParent(parent, false);
            m.AddComponent<MeshFilter>().sharedMesh = mesh;
            m.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>Make the reused box collider match the model (in the valuable's own space).</summary>
        internal static void FitBox(BoxCollider box, Bounds b, float shrink)
        {
            var t = box.transform;
            t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
            box.center = b.center;
            box.size = b.size * shrink;
        }

        /// <summary>The bowl is hollow: a floor and four walls, so candies sit inside it.</summary>
        static void BuildBowlColliders(BoxCollider template, Bounds b)
        {
            const float thick = 0.03f;
            float w = b.size.x, h = b.size.y, d = b.size.z;
            FitBox(template, new Bounds(new Vector3(0f, thick * 0.5f, 0f), new Vector3(w * 0.55f, thick, d * 0.55f)), 1f);
            var walls = new[]
            {
                new Bounds(new Vector3( w * 0.42f, h * 0.5f, 0f), new Vector3(thick, h, d * 0.75f)),
                new Bounds(new Vector3(-w * 0.42f, h * 0.5f, 0f), new Vector3(thick, h, d * 0.75f)),
                new Bounds(new Vector3(0f, h * 0.5f,  d * 0.42f), new Vector3(w * 0.75f, h, thick)),
                new Bounds(new Vector3(0f, h * 0.5f, -d * 0.42f), new Vector3(w * 0.75f, h, thick)),
            };
            foreach (var wb in walls)
            {
                var copy = Object.Instantiate(template.gameObject, template.transform.parent, false);
                copy.name = template.gameObject.name + " (wall)";
                FitBox(copy.GetComponent<BoxCollider>(), wb, 1f);
            }
        }

        internal static void SetValue(GameObject go, ValuableVolume.Type volume, int min, int max, string label)
        {
            var vo = go.GetComponent<ValuableObject>();
            vo.volumeType = volume;
            var value = ScriptableObject.CreateInstance<Value>();
            value.name = "Value - " + label;
            value.valueMin = min;
            value.valueMax = Mathf.Max(min, max);
            Object.DontDestroyOnLoad(value);
            vo.valuePreset = value;
        }
    }

    /// <summary>Testing: a full bowl in front of the host at the start of every level.</summary>
    internal class BowlTestSpawner : MonoBehaviour
    {
        LevelGenerator done;

        void Update()
        {
            var level = LevelGenerator.Instance;
            if (!(Plugin.SpawnBowlAtStart.Value || Plugin.SpawnLootAtStart.Value) || !level || !level.Generated || level == done) return;
            done = level;
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel()) return;
            StartCoroutine(Spawn());
        }

        IEnumerator Spawn()
        {
            yield return new WaitForSeconds(3f);
            var me = PlayerController.instance;
            if (!me) yield break;
            Vector3 at = me.transform.position + me.transform.forward * 1.2f + Vector3.up * 0.3f;
            if (Plugin.SpawnBowlAtStart.Value && CandyValuables.BowlPrefab != null)
                REPOLib.Modules.Valuables.SpawnValuable(CandyValuables.BowlPrefab, at, Quaternion.Euler(0f, me.transform.eulerAngles.y, 0f));
            if (!Plugin.SpawnLootAtStart.Value) yield break;
            // The newer loot in a ring around you (the big machines a bit further out).
            for (int i = 0; i < Build.TestLoot.Count; i++)
            {
                float a = (i + 1) * Mathf.PI * 2f / (Build.TestLoot.Count + 1);
                Vector3 dir = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f) * me.transform.forward;
                Vector3 p = me.transform.position + dir * 2.5f + Vector3.up * 0.4f;
                REPOLib.Modules.Valuables.SpawnValuable(Build.TestLoot[i], p, Quaternion.LookRotation(-dir));
                yield return new WaitForSeconds(0.1f);
            }
        }
    }

    /// <summary>
    /// The bowl fills itself with candies once the level is built (host only). Candies sit fixed in the bowl and
    /// travel with it, like SL's; grabbing one takes it out, after which it's an ordinary physics object.
    /// </summary>
    internal class BowlValuable : MonoBehaviour
    {
        struct Seat { public PhysGrabObject candy; public Vector3 pos; public Quaternion rot; }
        readonly List<Seat> seats = new List<Seat>();

        void Start()
        {
            if (SemiFunc.IsMasterClientOrSingleplayer() && SemiFunc.RunIsLevel()) StartCoroutine(Fill());
        }

        void FixedUpdate()
        {
            if (seats.Count == 0 || !SemiFunc.IsMasterClientOrSingleplayer()) return;
            for (int i = seats.Count - 1; i >= 0; i--)
            {
                var s = seats[i];
                if (!s.candy || s.candy.dead || s.candy.grabbed || s.candy.playerGrabbing.Count > 0)
                {
                    Release(s.candy);   // taken: it's loose now
                    seats.RemoveAt(i);
                    continue;
                }
                s.candy.rb.isKinematic = true;
                // Seated candies stay solid so the grab ray can find them; they already ignore the bowl and each other.
                s.candy.rb.MovePosition(transform.TransformPoint(s.pos));
                s.candy.rb.MoveRotation(transform.rotation * s.rot);
            }
        }

        void OnDestroy()
        {
            foreach (var s in seats) Release(s.candy);   // bowl broke: candies spill
            seats.Clear();
        }

        /// <summary>Seated candies touch nothing at all (only the grab ray still finds them). Pinned in place, they shoved
        /// the cart about from inside it and it couldn't be pushed up stairs.</summary>
        static void Touch(PhysGrabObject candy, bool on)
        {
            if (!candy) return;
            foreach (var c in candy.GetComponentsInChildren<Collider>(true))
                if (c) c.excludeLayers = on ? (LayerMask)0 : (LayerMask)~0;
        }

        /// <summary>While seated, a candy and the bowl ignore each other (they overlap by design).</summary>
        void IgnoreBowl(PhysGrabObject candy, bool ignore)
        {
            if (!candy) return;
            var mine = GetComponentsInChildren<Collider>();
            foreach (var c in candy.GetComponentsInChildren<Collider>())
                foreach (var b in mine)
                    if (c && b) Physics.IgnoreCollision(c, b, ignore);
        }

        void Release(PhysGrabObject candy)
        {
            if (!candy) return;
            IgnoreBowl(candy, false);
            Touch(candy, true);
            if (candy.rb) { candy.rb.isKinematic = false; candy.rb.detectCollisions = true; }
        }

        IEnumerator Fill()
        {
            while (!LevelGenerator.Instance || !LevelGenerator.Instance.Generated) yield return new WaitForSeconds(0.25f);
            yield return new WaitForSeconds(0.5f);
            int count = Random.Range(Plugin.BowlCandiesMin.Value, Mathf.Max(Plugin.BowlCandiesMin.Value, Plugin.BowlCandiesMax.Value) + 1);
            for (int i = 0; i < count; i++)
            {
                // A loose heap: around the middle of the bowl, a little higher for each candy.
                float a = i * 2.4f, rad = 0.05f + 0.07f * ((i % 3) / 2f);
                var pos = new Vector3(Mathf.Cos(a) * rad, 0.05f + (i / 3) * 0.04f, Mathf.Sin(a) * rad);
                var rot = Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(0f, 360f), Random.Range(-25f, 25f));
                var kind = Roll();
                if (!CandyValuables.CandyPrefabs.TryGetValue(kind, out var prefab)) continue;
                var go = REPOLib.Modules.Valuables.SpawnValuable(prefab, transform.TransformPoint(pos), transform.rotation * rot);
                var pgo = go ? go.GetComponent<PhysGrabObject>() : null;
                if (pgo)
                {
                    IgnoreBowl(pgo, true);
                    Touch(pgo, false);
                    seats.Add(new Seat { candy = pgo, pos = pos, rot = rot });
                }
                yield return new WaitForSeconds(0.05f);
            }
        }

        static Candy Roll()
        {
            if (Random.value < Plugin.BowlPinkChance.Value) return Candy.Pink;
            float r = Random.value;
            return r < 0.24f ? Candy.Red : r < 0.48f ? Candy.Green : r < 0.72f ? Candy.Yellow : r < 0.92f ? Candy.Blue : Candy.Rainbow;
        }
    }

    /// <summary>A candy: loot worth a little, or hold it and press use to eat it.</summary>
    internal class CandyValuable : MonoBehaviour
    {
        public Candy kind;
        PhotonView photonView;
        PhysGrabObject physGrabObject;
        PhysGrabObjectImpactDetector impact;
        float heldTime, requestCooldown;
        bool eaten;

        internal static string Name(Candy c) => c == Candy.Rainbow ? "Rainbow Candy" : c + " Candy";

        void Awake()
        {
            photonView = GetComponent<PhotonView>();
            physGrabObject = GetComponent<PhysGrabObject>();
            impact = GetComponent<PhysGrabObjectImpactDetector>();
            if (impact) { impact.isIndestructible = true; impact.destroyDisable = true; impact.indestructibleBreakEffects = false; }
        }

        // Candies pass through each other, so grabbing one never knocks the rest about.
        static readonly List<CandyValuable> all = new List<CandyValuable>();
        Collider[] cols;

        void Start()
        {
            cols = GetComponentsInChildren<Collider>(true);
            all.RemoveAll(c => !c);
            foreach (var other in all)
                foreach (var a in cols)
                    foreach (var b in other.cols)
                        if (a && b) Physics.IgnoreCollision(a, b, true);
            all.Add(this);
        }

        void OnDestroy() => all.Remove(this);

        void Update()
        {
            if (requestCooldown > 0f) requestCooldown -= Time.deltaTime;
            if (eaten || !physGrabObject || !physGrabObject.grabbedLocal) { heldTime = 0f; return; }
            heldTime += Time.deltaTime;
            if (ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, Build.UseTag(Name(kind)));
            var pc = PlayerController.instance;
            if (requestCooldown > 0f || !pc || pc.InputDisableTimer > 0f || !SemiFunc.InputDown(InputKey.Interact)) return;
            requestCooldown = 1f;
            int me = pc.playerAvatarScript.photonView.ViewID;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(EatRequestRPC), RpcTarget.MasterClient, me);
            else EatRequestRPC(me);
        }

        [PunRPC]
        void EatRequestRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || eaten) return;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!player || player.isDisabled || CandyEffects.IsHandless(player)) return;
            eaten = true;

            int count = CandyEffects.HostTake(player);
            if (count > Plugin.BowlSafeCandies.Value)
            {
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(HandsRPC), RpcTarget.All, playerViewID);
                else HandsRPC(playerViewID);
                if (player.playerHealth) player.playerHealth.HurtOther(Plugin.BowlGreedDamage.Value, player.transform.position, false);
            }
            else
            {
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(EatRPC), RpcTarget.All, playerViewID, (int)kind);
                else EatRPC(playerViewID, (int)kind);
                CandyEffects.HostApply(player, kind);
            }
            if (impact) impact.DestroyObject(false, true);   // forced: candies are otherwise unbreakable
            else physGrabObject.DestroyPhysGrabObject();
        }

        [PunRPC]
        void EatRPC(int playerViewID, int candy, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            eaten = true;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!player) return;
            var c = (Candy)candy;
            SlAssets.Play(Random.value < 0.5f ? CandyValuables.Eat : CandyValuables.Crunch, player.transform.position, player.transform, 0.9f);
            var sting = c == Candy.Red ? CandyValuables.Red : c == Candy.Green ? CandyValuables.Green
                      : c == Candy.Rainbow ? CandyValuables.Rainbow : c == Candy.Pink ? CandyValuables.Evil : null;
            if (sting) SlAssets.Play(sting, player.transform.position, player.transform, 0.7f);
            if (c == Candy.Pink) CandyEffects.PinkBoom(player);
            else if (player.isLocal) CandyEffects.LocalApply(c);
        }

        [PunRPC]
        void HandsRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            eaten = true;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!player) return;
            SlAssets.Play(CandyValuables.Crunch, player.transform.position, player.transform, 1f);
            if (player.isLocal && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, "You took more than two.");
            CandyEffects.Sever(player);
        }
    }

    internal static class FieldCopy
    {
        /// <summary>Copy a component's value fields and asset references (not scene objects) onto another of the same type.</summary>
        internal static void Values<T>(T from, T to) where T : Component
        {
            foreach (var f in typeof(T).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
            {
                if (f.IsLiteral || f.IsInitOnly) continue;
                object v = f.GetValue(from);
                if (v is Object uo)
                {
                    if (!uo || uo is Component || uo is GameObject) continue;   // scene objects belong to the source
                    f.SetValue(to, v);
                }
                else if (f.FieldType.IsValueType || f.FieldType == typeof(string)) f.SetValue(to, v);
            }
        }
    }

    /// <summary>
    /// A player's arm after SCP-330 took it: a grabbable bit of loot that looks like that player's arm.
    /// Spawned by the host with (player view ID, side) so every game dresses it in the right mesh and colour.
    /// </summary>
    internal class SeveredArm : MonoBehaviour
    {
        public BoxCollider box;
        bool dressed;
        static readonly int HurtAmount = Shader.PropertyToID("_ColorOverlayAmount");

        void Start()
        {
            var data = GetComponent<PhotonView>()?.InstantiationData;
            if (data != null && data.Length >= 2) Dress((int)data[0], (int)data[1]);
        }

        /// <summary>Copy the arm's mesh and materials (the player's colour) from that player's model.</summary>
        internal void Dress(int playerViewID, int side)
        {
            if (dressed) return;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            var src = CandyEffects.ArmRenderer(player, side);
            if (!src) return;
            dressed = true;
            var model = transform.Find("SL Model");
            var mf = src.GetComponent<MeshFilter>();
            model.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            // Its own copies: the player's materials are the ones the game flashes red when they're hurt or die,
            // and a cut-off arm would carry that red on (the game only resets the player's own renderers).
            var mats = src.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i]) continue;
                mats[i] = new Material(mats[i]);
                if (mats[i].HasProperty(HurtAmount)) mats[i].SetFloat(HurtAmount, 0f);
            }
            model.GetComponent<MeshRenderer>().sharedMaterials = mats;
            ownMats = mats;
            model.localScale = src.transform.lossyScale;
            if (box)
            {
                var b = mf.sharedMesh.bounds;
                var scaled = new Bounds(Vector3.Scale(b.center, model.localScale), Vector3.Scale(b.size, model.localScale));
                scaled.size = Vector3.Max(scaled.size * 1.2f, Vector3.one * 0.08f);
                CandyValuables.FitBox(box, scaled, 1f);
            }
        }

        Material[] ownMats;
        void OnDestroy() { if (ownMats != null) foreach (var m in ownMats) if (m) Destroy(m); }
    }
}
