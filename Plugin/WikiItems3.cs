using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

namespace SCPItems
{
    /// <summary>Runs coroutines that must outlive the object that started them (a pot that just shattered).</summary>
    internal class Runner : MonoBehaviour
    {
        static Runner instance;
        internal static Runner Get()
        {
            if (!instance) { var go = new GameObject("SCPItems Runner"); DontDestroyOnLoad(go); instance = go.AddComponent<Runner>(); }
            return instance;
        }
    }

    /// <summary>
    /// SCP-019, the Monster Pot. Valuable level loot, but tip it over (or break it) and something crawls out of it.
    /// A cooldown between spills and a cap per level.
    /// </summary>
    internal class Scp019 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp019" };
        static AudioClip sting;
        static readonly Vector3 Mouth = new Vector3(0f, 0.78f, 0f);

        float grace = 6f, tilted, cooldown;
        int spills;
        bool hooked;

        internal static void BuildAndRegister()
        {
            sting = SlAssets.LoadSound("scp106_sting");
            var go = Build.Loot("Valuable SCP-019", Build.BigLoot, Parts, ValuableVolume.Type.Big,
                Plugin.PotValueMin.Value, Plugin.PotValueMax.Value, boxGrow: 1.0f);
            Build.Feel(go, "Medium", "Weak++", "Ceramic Big");          // a clay pot, about the size of the game's medium ones
            Build.Matte(go, 0.25f);   // glazed clay
            go.AddComponent<Scp019>();
            Build.RegisterLoot(go, Plugin.PotInLevels.Value);
        }

        void Start()
        {
            var impact = GetComponent<PhysGrabObjectImpactDetector>();
            if (impact && impact.onDestroy != null && !hooked) { impact.onDestroy.AddListener(OnBroken); hooked = true; }
        }

        protected override void Update()
        {
            base.Update();
            // Everyone: tipped past the angle, black muck runs out of its mouth.
            Leak(SemiFunc.RunIsLevel() && Vector3.Angle(transform.up, Vector3.up) > Plugin.PotTiltAngle.Value);
            if (!IsHost || !SemiFunc.RunIsLevel()) return;
            if (grace > 0f) { grace -= Time.deltaTime; return; }
            if (cooldown > 0f) cooldown -= Time.deltaTime;
            float angle = Vector3.Angle(transform.up, Vector3.up);
            tilted = angle > Plugin.PotTiltAngle.Value ? tilted + Time.deltaTime : 0f;
            if (tilted > 0.35f && cooldown <= 0f && spills < Plugin.PotMaxSpills.Value)
            {
                spills++;
                cooldown = Plugin.PotCooldown.Value;
                Spill(transform.TransformPoint(Mouth));
            }
        }

        ParticleSystem leak;
        float puddleAt;
        static Material leakMat;

        void Leak(bool on)
        {
            if (!on) { if (leak && leak.isEmitting) leak.Stop(true, ParticleSystemStopBehavior.StopEmitting); return; }
            if (!leak) leak = MakeLeak();
            if (!leak) return;
            if (!leak.isEmitting) leak.Play();
            // Where it lands, it pools.
            if (Time.time < puddleAt) return;
            puddleAt = Time.time + Random.Range(0.5f, 0.9f);
            Vector3 mouth = transform.TransformPoint(Mouth) + transform.up * 0.05f;
            if (Physics.Raycast(mouth, Vector3.down, out var hit, 3f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                SplatDecal.Place(hit.point, hit.normal, Random.Range(0.18f, 0.32f), new Color(0.1f, 0.09f, 0.1f));
        }

        ParticleSystem MakeLeak()
        {
            var go = new GameObject("SCP-019 Leak");
            go.transform.SetParent(transform, false);
            go.transform.position = transform.TransformPoint(Mouth);
            go.transform.rotation = Quaternion.LookRotation(transform.up);   // pours out along the pot's neck
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.07f);
            main.startColor = new Color(0.03f, 0.025f, 0.03f, 0.95f);
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.maxParticles = 200;
            var em = ps.emission; em.rateOverTime = 30f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12f; shape.radius = 0.04f;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.6f));
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World;
            col.lifetimeLoss = 1f; col.bounce = 0f; col.collidesWith = LayerMask.GetMask("Default");   // gone on landing (the puddle takes over)
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (!leakMat)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh)
                {
                    var tex = FogCloud.Radial(64, 0f, 1f, Color.white, true); tex.filterMode = FilterMode.Bilinear;
                    leakMat = new Material(sh) { name = "SCP-019 Muck", mainTexture = tex };
                }
            }
            if (leakMat) r.sharedMaterial = leakMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        void OnBroken()
        {
            if (!IsHost || !SemiFunc.RunIsLevel() || grace > 0f || spills >= Plugin.PotMaxSpills.Value) return;
            spills = 99;
            Spill(transform.TransformPoint(Mouth));
        }

        void Spill(Vector3 mouth)
        {
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SpillRPC), RpcTarget.All, mouth);
            else SpillRPC(mouth);
            Runner.Get().StartCoroutine(SpawnLater(mouth));
        }

        [PunRPC]
        public void SpillRPC(Vector3 at, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            SlAssets.Play(sting, at, null, 0.9f, 20f);
            GameDirector.instance.CameraShake.ShakeDistance(4f, 2f, 10f, at, 0.6f);
            var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
            if (me && Vector3.Distance(me.transform.position, at) < 10f && ItemInfoUI.instance)
                ItemInfoUI.instance.ItemInfoText(null, "Something is crawling out of SCP-019...");
        }

        static IEnumerator SpawnLater(Vector3 mouth)
        {
            yield return new WaitForSeconds(1.2f);
            var setup = Scp079.PickEnemy(Plugin.PotMaxTier.Value);
            if (!setup) yield break;
            Vector3 at = mouth;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mouth + Random.insideUnitSphere * 1.5f;
                if (NavMesh.SamplePosition(c, out var hit, 3f, NavMesh.AllAreas)) { at = hit.position; break; }
            }
            System.Collections.Generic.List<EnemyParent> spawned = null;
            try
            {
                spawned = REPOLib.Modules.Enemies.SpawnEnemy(setup, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                Plugin.Log.LogDebug($"SCP-019 spilled out {setup.name}.");
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("SCP-019 couldn't spawn a monster: " + e.Message); }
            if (spawned == null) yield break;
            // It comes out angry: it goes for whatever is next to the pot.
            for (int i = 0; i < 3; i++)
            {
                yield return new WaitForSeconds(i == 0 ? 0.5f : 1.5f);
                foreach (var e in spawned)
                {
                    if (!e || !e.Enemy || !e.Enemy.HasStateInvestigate) continue;
                    try { e.Enemy.StateInvestigate.Set(mouth, false); } catch { }
                }
            }
        }
    }

    /// <summary>
    /// SCP-504, critical tomatoes. A crate of loot that throws a tomato, hard, at anyone who talks near it.
    /// Louder talk, faster tomato. Each throw costs it a little value; it runs out eventually.
    /// </summary>
    internal class Scp504 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp504" };
        const float Scale = 1.4f;
        static readonly Vector3 Top = new Vector3(0f, 0.25f * Scale, 0f);
        static AudioClip thump, splat;
        static Material tomatoMat, pulpMat;
        static Mesh tomatoMesh;

        int left;
        float scan, cooldown, grace = 4f;
        readonly System.Collections.Generic.Dictionary<PlayerAvatar, float> spared = new System.Collections.Generic.Dictionary<PlayerAvatar, float>();   // host: who it just hit, and until when it leaves them be
        readonly List<GameObject> tomatoes = new List<GameObject>();

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-504", Build.MediumLoot, Parts, ValuableVolume.Type.Medium,
                Plugin.TomatoValueMin.Value, Plugin.TomatoValueMax.Value, scale: Scale);   // the tomatoes ride in the model, so they grow with it
            Build.Feel(go, "Medium++", "Default", "Wood Hollow Medium");  // a crate of tomatoes (x TomatoWeight)
            // Every tomato is its own object in the crate, bottom layer first, so they can go one at a time from the top.
            var model = go.transform.Find("SL Model");
            var baseMat = model ? model.GetComponentInChildren<MeshRenderer>(true).sharedMaterial : null;
            var mesh = Build.Mesh("scp504_tomato");
            var mat = Build.Material(baseMat, "scp504_tomato");   // copied before the crate goes matte
            foreach (var k in new[] { "_Smoothness", "_Glossiness" }) if (mat.HasProperty(k)) mat.SetFloat(k, 0.62f);   // shiny skins
            Build.Matte(go, 0.12f);   // old wood
            int i = 0;
            foreach (var line in SlAssets.LoadText("scp504_layout.txt").Split((char)10))
            {
                var f = line.Trim().Split(' ');
                if (f.Length < 4 || !model) continue;
                float x = Num(f[0]), y = Num(f[1]), z = Num(f[2]), r = Num(f[3]);
                var t = new GameObject("Tomato " + i) { layer = go.layer };
                t.transform.SetParent(model.GetChild(0), false);   // beside the crate part, in model space
                t.transform.localPosition = new Vector3(x, y, z);
                t.transform.localScale = Vector3.one * (r / 0.037f);
                t.transform.localRotation = Quaternion.Euler((i * 37) % 24 - 12f, i * 47f, (i * 53) % 24 - 12f);   // not all sitting dead level
                t.AddComponent<MeshFilter>().sharedMesh = mesh;
                t.AddComponent<MeshRenderer>().sharedMaterial = mat;
                i++;
            }
            go.AddComponent<Scp504>();
            Build.RegisterLoot(go, Plugin.TomatoInLevels.Value);
        }

        static float Num(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

        protected override void Awake()
        {
            base.Awake();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Tomato ")) tomatoes.Add(t.gameObject);
            left = tomatoes.Count;   // one throw per tomato in the crate
        }

        // Lighter than the medium preset the game gives it (set in its own Start, so wait a frame).
        void Start() => StartCoroutine(Lighten());

        System.Collections.IEnumerator Lighten()
        {
            yield return null;
            if (!physGrabObject || !physGrabObject.rb) yield break;
            physGrabObject.massOriginal *= Plugin.TomatoWeight.Value;
            physGrabObject.rb.mass = physGrabObject.massOriginal;
        }

        protected override void Update()
        {
            base.Update();
            if (!IsHost || !SemiFunc.RunIsLevel()) return;
            if (grace > 0f) { grace -= Time.deltaTime; return; }
            if (cooldown > 0f) cooldown -= Time.deltaTime;
            if ((scan -= Time.deltaTime) > 0f || cooldown > 0f || left <= 0) return;
            scan = 0.2f;
            Vector3 from = transform.TransformPoint(Top);
            PlayerAvatar loudest = null; float best = Plugin.TomatoLoudness.Value;
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p.isDisabled || p.deadSet || !p.voiceChat) continue;
                if (spared.TryGetValue(p, out var until) && Time.time < until) continue;
                float loud = p.voiceChat.clipLoudness;
                if (loud < best || Vector3.Distance(p.transform.position, from) > Plugin.TomatoRange.Value) continue;
                if (Physics.Linecast(from, Head(p), LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) continue;
                best = loud; loudest = p;
            }
            if (loudest) Fire(loudest, best);
        }

        internal static Vector3 Head(PlayerAvatar p) => p.PlayerVisionTarget && p.PlayerVisionTarget.VisionTransform
            ? p.PlayerVisionTarget.VisionTransform.position : p.transform.position + Vector3.up * 1.3f;

        void Fire(PlayerAvatar p, float loudness)
        {
            cooldown = 1.1f;
            spared[p] = Time.time + Plugin.TomatoPlayerCooldown.Value;
            Vector3 from = transform.TransformPoint(Top) + Vector3.up * 0.05f;
            Vector3 to = Head(p);
            float speed = Mathf.Lerp(14f, 34f, Mathf.InverseLerp(Plugin.TomatoLoudness.Value, 0.12f, loudness));
            int id = p.photonView ? p.photonView.ViewID : -1;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(FireRPC), RpcTarget.All, from, to, speed, id);
            else FireRPC(from, to, speed, id);
            Runner.Get().StartCoroutine(HitLater(p, to, Vector3.Distance(from, to) / speed));
            if (valuable) SetValue(valuable, valuable.dollarValueCurrent * (1f - Plugin.TomatoValueLoss.Value));
            if (left == 0) Say("SCP-504 is out of tomatoes.");
        }

        static IEnumerator HitLater(PlayerAvatar p, Vector3 aim, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!p || p.isDisabled || !p.playerHealth) yield break;
            if (Vector3.Distance(Head(p), aim) > TomatoFx.Dodge) yield break;   // ducked out of the way
            p.playerHealth.HurtOther(Plugin.TomatoDamage.Value, aim, false);
        }

        [PunRPC]
        public void FireRPC(Vector3 from, Vector3 to, float speed, int victim, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            // The top tomato leaves the crate (everyone counts them down the same way), and that's the one that flies.
            GameObject top = null;
            if (left > 0) { left--; if (left < tomatoes.Count && tomatoes[left]) { top = tomatoes[left]; top.SetActive(false); } }
            if (!thump) thump = Synth(0.18f, 90f, 0.8f, 18f);
            // A real wet splat (Independent.nu's "wet squish" impacts, CC0, OpenGameArt), one of three.
            splat = SlAssets.LoadSoundCached("scp504_splat" + Random.Range(1, 4));
            SlAssets.Play(thump, from, null, 0.7f, 14f);
            if (!pulpMat)
            {
                var white = new Texture2D(2, 2); white.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white }); white.Apply();
                var r = GetComponentInChildren<MeshRenderer>();
                pulpMat = SlAssets.MakeMaterial(r ? r.sharedMaterial : null, "SCP-504 Pulp", white, null);
                foreach (var k in new[] { "_BaseColor", "_Color", "_AlbedoColor" }) if (pulpMat.HasProperty(k)) pulpMat.SetColor(k, new Color(0.62f, 0.06f, 0.03f));
            }
            var skin = top ? top.GetComponent<MeshRenderer>() : null;
            if (skin) tomatoMat = skin.sharedMaterial;
            if (!tomatoMesh) tomatoMesh = Build.Mesh("scp504_tomato");
            PlayerAvatar target = null;
            foreach (var p in SemiFunc.PlayerGetList()) if (p && p.photonView && p.photonView.ViewID == victim) target = p;
            var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
            TomatoFx.Launch(from, to, speed, tomatoMesh, tomatoMat ? tomatoMat : pulpMat, pulpMat, splat, target, target && target == me);
        }

        /// <summary>A short decaying burst: a low thump (pitch set) or a wet noisy splat (pitch 0).</summary>
        static AudioClip Synth(float seconds, float hz, float volume, float decay)
        {
            int rate = 24000, n = (int)(seconds * rate);
            var d = new float[n]; float lp = 0f; var rng = new System.Random(504);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, env = Mathf.Exp(-t * decay);
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp += (noise - lp) * (hz > 0f ? 0.05f : 0.35f);
                float s = hz > 0f ? Mathf.Sin(2f * Mathf.PI * hz * t * (1f - t)) * 0.8f + lp * 0.6f : lp * 1.6f;
                d[i] = Mathf.Clamp(s * env * volume, -1f, 1f);
            }
            var c = AudioClip.Create("SCP-504 synth", n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }
    }

    /// <summary>A tomato in flight and its splat. If it gets to the target, it bursts on them (pulp over their screen, a splat
    /// on the floor at their feet). If they ducked, it carries on and splats on whatever's behind them.</summary>
    internal class TomatoFx : MonoBehaviour
    {
        internal const float Dodge = 1.2f;   // the host uses the same distance to decide whether it hurt
        Vector3 from, to, dir, wall, wallNormal; float speed, t, length, wallDist; bool hasWall, passed;
        AudioClip splat; PlayerAvatar target; bool mine; Material pulp;
        Vector3[] bits, vel; GameObject[] bitGos; float splatAge = -1f;

        internal static void Launch(Vector3 from, Vector3 to, float speed, Mesh mesh, Material skin, Material pulp, AudioClip splat, PlayerAvatar target, bool mine)
        {
            var go = new GameObject("SCP-504 Tomato");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = skin;
            go.transform.localScale = Vector3.one * (0.047f / 0.037f);
            var fx = go.AddComponent<TomatoFx>();
            fx.from = from; fx.to = to; fx.speed = speed; fx.splat = splat; fx.target = target; fx.mine = mine; fx.pulp = pulp;
            fx.length = Mathf.Max(0.1f, Vector3.Distance(from, to));
            fx.dir = (to - from) / fx.length;
            // Where it ends up if it misses: the first wall, floor or prop past the target.
            if (Physics.Raycast(to, fx.dir, out var hit, 12f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
            { fx.hasWall = true; fx.wall = hit.point; fx.wallNormal = hit.normal; fx.wallDist = fx.length + hit.distance; }
            else fx.wallDist = fx.length + 12f;
            go.transform.position = from;
        }

        void Update()
        {
            if (splatAge < 0f)
            {
                t += Time.deltaTime * speed;
                if (!passed && t >= length)
                {
                    passed = true;
                    if (target && !target.isDisabled && Vector3.Distance(Scp504.Head(target), to) <= Dodge) { HitPlayer(); return; }
                }
                float d = Mathf.Min(t, wallDist);
                float k = Mathf.Clamp01(d / length);
                transform.position = from + dir * d + Vector3.up * Mathf.Sin(k * Mathf.PI) * length * 0.04f;
                transform.Rotate(720f * Time.deltaTime, 300f * Time.deltaTime, 0f);
                if (t >= wallDist)
                {
                    Burst(transform.position, -dir);
                    if (hasWall) SplatDecal.Place(wall, wallNormal, Random.Range(0.4f, 0.55f));
                }
                return;
            }
            splatAge += Time.deltaTime;
            for (int i = 0; i < bitGos.Length; i++)
            {
                vel[i] += Physics.gravity * Time.deltaTime;
                bits[i] += vel[i] * Time.deltaTime;
                bitGos[i].transform.position = bits[i];
                bitGos[i].transform.localScale = Vector3.one * 0.03f * Mathf.Clamp01(1f - splatAge / 0.8f);
            }
            if (splatAge > 0.8f) { foreach (var b in bitGos) Destroy(b); Destroy(gameObject); }
        }

        void HitPlayer()
        {
            transform.position = to;
            Burst(to, -dir);
            // A splat on the floor at their feet.
            if (Physics.Raycast(to, Vector3.down, out var hit, 3f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                SplatDecal.Place(hit.point, hit.normal, Random.Range(0.3f, 0.42f));
            if (mine)
            {
                TomatoScreen.Hit();
                if (GameDirector.instance && GameDirector.instance.CameraShake) GameDirector.instance.CameraShake.Shake(3f, 0.25f);
            }
        }

        void Burst(Vector3 at, Vector3 back)
        {
            splatAge = 0f;
            GetComponent<MeshRenderer>().enabled = false;
            SlAssets.Play(splat, at, null, 1f, 12f);
            int n = 8;
            bits = new Vector3[n]; vel = new Vector3[n]; bitGos = new GameObject[n];
            for (int i = 0; i < n; i++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(b.GetComponent<Collider>());
                b.GetComponent<MeshRenderer>().sharedMaterial = pulp;
                bits[i] = at; vel[i] = (back + Random.insideUnitSphere * 0.9f).normalized * Random.Range(1.5f, 3.5f);
                bitGos[i] = b;
            }
        }
    }

    /// <summary>Tomato pulp stuck to a wall or floor (Kenney's Splat Pack shapes, CC0, painted as tomato). Shaded by hand to the
    /// light where it lands, since the shader is unlit; fades after a while. Only so many at once.</summary>
    internal class SplatDecal : MonoBehaviour
    {
        static Material[] mats;
        static readonly Queue<SplatDecal> all = new Queue<SplatDecal>();
        const int Max = 40;
        const float Life = 60f, Fade = 6f;
        float age; Color tint; MeshRenderer mr; MaterialPropertyBlock block;

        internal static void Place(Vector3 at, Vector3 normal, float size) => Place(at, normal, size, Color.white);

        internal static void Place(Vector3 at, Vector3 normal, float size, Color mul)
        {
            if (mats == null)
            {
                Shader sh = null;
                foreach (var n in new[] { "Sprites/Default", "Legacy Shaders/Particles/Alpha Blended", "UI/Default" }) if (!sh) sh = Shader.Find(n);
                if (!sh) return;
                mats = new Material[3];
                for (int i = 0; i < 3; i++)
                {
                    var tex = SlAssets.LoadTexture("scp504_splat" + (i + 1)); tex.wrapMode = TextureWrapMode.Clamp;
                    mats[i] = new Material(sh) { name = "SCP-504 Splat", mainTexture = tex, renderQueue = 3001 };
                }
            }
            while (all.Count >= Max) { var old = all.Dequeue(); if (old) Destroy(old.gameObject); }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = "SCP-504 Splat";
            go.transform.position = at + normal * 0.006f;
            go.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            go.transform.localScale = Vector3.one * size;
            var d = go.AddComponent<SplatDecal>();
            d.mr = go.GetComponent<MeshRenderer>();
            d.mr.sharedMaterial = mats[Random.Range(0, mats.Length)];
            d.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; d.mr.receiveShadows = false;
            float l = LightAt(at, normal);
            d.tint = new Color(l * mul.r, l * mul.g, l * mul.b, 0.95f);
            d.block = new MaterialPropertyBlock();
            d.Apply(1f);
            all.Enqueue(d);
        }

        /// <summary>Roughly how lit a spot is: the level's ambient/probe light plus nearby lamps.</summary>
        static float LightAt(Vector3 at, Vector3 normal)
        {
            float l;
            try
            {
                LightProbes.GetInterpolatedProbe(at, null, out var sh);
                var res = new Color[1]; sh.Evaluate(new[] { normal }, res); l = res[0].grayscale;
            }
            catch { l = RenderSettings.ambientLight.grayscale; }
            foreach (var lt in Object.FindObjectsOfType<Light>())
            {
                if (!lt || !lt.enabled || (lt.type != LightType.Point && lt.type != LightType.Spot)) continue;
                if (lt.GetComponentInParent<PlayerAvatar>() || lt.GetComponentInParent<FlashlightController>()) continue;   // flashlights move on
                float dist = Vector3.Distance(lt.transform.position, at);
                if (dist > lt.range) continue;
                l += lt.intensity * 0.35f * Mathf.Pow(1f - dist / lt.range, 2f);
            }
            return Mathf.Clamp(l * 0.6f, 0.08f, 0.55f);   // unlit sprite: keep it from ever glowing brighter than the room
        }

        void Apply(float a)
        {
            block.SetColor("_Color", new Color(tint.r, tint.g, tint.b, tint.a * a));
            mr.SetPropertyBlock(block);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age > Life) { float a = 1f - (age - Life) / Fade; if (a <= 0f) { Destroy(gameObject); return; } Apply(a); }
        }
    }

    /// <summary>Tomato pulp over the screen of whoever got hit, sliding down and fading.</summary>
    internal class TomatoScreen : MonoBehaviour
    {
        static TomatoScreen instance;
        static Texture2D tex;
        float amount, angle; Vector2 at;

        internal static void Hit()
        {
            if (!instance) { var go = new GameObject("SCPItems Tomato"); DontDestroyOnLoad(go); instance = go.AddComponent<TomatoScreen>(); }
            instance.amount = 1f;
            instance.angle = Random.Range(-25f, 25f);
            instance.at = new Vector2(Random.Range(0.38f, 0.62f), Random.Range(0.38f, 0.55f));
        }

        void Update() => amount = Mathf.MoveTowards(amount, 0f, Time.deltaTime / 3f);

        void OnGUI()
        {
            if (Build.MenuOpen) return;   // the game's menus (pause, settings, chat pop-ups) draw over the top of everything
            if (amount <= 0.01f || Event.current.type != EventType.Repaint) return;
            if (!tex) { tex = SlAssets.LoadTexture("scp504_screen"); tex.wrapMode = TextureWrapMode.Clamp; }
            var oldC = GUI.color; var oldM = GUI.matrix;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(amount * 1.6f) * 0.95f);
            float size = Screen.height * 1.05f;
            var c = new Vector2(Screen.width * at.x, Screen.height * at.y + (1f - amount) * Screen.height * 0.25f);   // slides down
            GUIUtility.RotateAroundPivot(angle, c);
            GUI.DrawTexture(new Rect(c.x - size / 2, c.y - size / 2, size, size), tex, ScaleMode.StretchToFill);
            GUI.matrix = oldM; GUI.color = oldC;
        }
    }
}

namespace SCPItems
{
    /// <summary>
    /// SCP-348, "A Gift from Dad". A bowl (level loot) that fills with warm soup when someone hurt stays near it.
    /// Hold it and press use to drink: it heals, the drinker says so out loud (TTS), and it won't fill again for a while.
    /// No text prompts: the only sign it's full is the soup in it.
    /// </summary>
    internal class Scp348 : HeldLoot
    {
        internal static readonly string[] Parts = { "scp348", "scp348_soup" };

        bool full;
        float level, sentLevel, readyAt, scan;
        GameObject soup;

        protected override string Hint => full ? Build.UseTag("SCP-348") : "SCP-348";

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-348", Build.MediumLoot, Parts, ValuableVolume.Type.Small,
                Plugin.SoupValueMin.Value, Plugin.SoupValueMax.Value, boxGrow: 1.2f, scale: 1.3f);
            Build.Feel(go, "Light+", "Weak+++", "Ceramic Small");       // an enamel bowl
            Build.Matte(go);   // enamel worn dull
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))   // the stew stays wet-looking
                if (r.name == "scp348_soup") foreach (var k in new[] { "_Smoothness", "_Glossiness" }) if (r.sharedMaterial.HasProperty(k)) r.sharedMaterial.SetFloat(k, 0.4f);
            go.AddComponent<Scp348>();
            Build.RegisterLoot(go, Plugin.SoupInLevels.Value);
        }

        protected override void Awake()
        {
            base.Awake();
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == "scp348_soup") soup = t.gameObject;
            ShowLevel(0f);
        }

        /// <summary>The soup rises from the bottom of the bowl, widening as the bowl does.</summary>
        void ShowLevel(float l)
        {
            if (!soup) return;
            soup.SetActive(l > 0.01f);
            float w = Mathf.Lerp(0.55f, 1f, l);
            soup.transform.localPosition = new Vector3(0f, -(1f - l) * 0.045f, 0f);
            soup.transform.localScale = new Vector3(w, 1f, w);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsHost || full || !SemiFunc.RunIsLevel() || Time.time < readyAt) return;
            if ((scan -= Time.deltaTime) > 0f) return;
            scan = 0.25f;
            // It only fills for someone who is hurt: holding it, or close by.
            bool someone = false;
            foreach (var p in SemiFunc.PlayerGetList())
                if (p && !p.isDisabled && !p.deadSet && p.playerHealth && p.playerHealth.health < p.playerHealth.maxHealth
                    && Vector3.Distance(p.PlayerVisionTarget ? p.PlayerVisionTarget.VisionTransform.position : p.transform.position, transform.position) < Plugin.SoupRange.Value) { someone = true; break; }
            if (!someone) return;
            level = Mathf.Min(1f, level + 0.25f / Mathf.Max(0.5f, Plugin.SoupFillSeconds.Value));
            if (level >= 1f) { Plugin.Log.LogDebug("SCP-348 filled with soup."); SetFull(true, -1); return; }
            if (level - sentLevel >= 0.1f)
            {
                sentLevel = level;
                if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(LevelRPC), RpcTarget.All, level);
                else LevelRPC(level);
            }
        }

        [PunRPC]
        public void LevelRPC(float l, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            level = l; ShowLevel(l);
        }

        protected override void HostWork(PlayerAvatar p)
        {
            if (!full || !p.playerHealth) { Plugin.Log.LogDebug($"SCP-348: {p.playerName} tried to drink, but it is empty ({level:P0})."); return; }
            Plugin.Log.LogDebug($"SCP-348: {p.playerName} drank the soup.");
            p.playerHealth.HealOther(Plugin.SoupHeal.Value, true);
            readyAt = Time.time + Plugin.SoupCooldown.Value;
            level = sentLevel = 0f;
            SetFull(false, p.photonView.ViewID);
        }

        void SetFull(bool f, int drinker)
        {
            full = f;
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(SoupRPC), RpcTarget.All, f, drinker);
            else SoupRPC(f, drinker);
        }

        [PunRPC]
        public void SoupRPC(bool f, int drinker, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            full = f;
            level = f ? 1f : 0f;
            ShowLevel(level);
            if (f) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(drinker);
            if (p) SlAssets.Play(CandyValuables.Eat, p.transform.position, p.transform, 0.9f);
            // The drinker says it out loud, in their own TTS voice (as if typed in chat).
            if (p && p.isLocal) p.ChatMessageSend("It tastes just like I remember.");
        }
    }
}
