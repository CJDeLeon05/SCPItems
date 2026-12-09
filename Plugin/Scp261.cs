using System.Collections;
using Photon.Pun;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// SCP-261, the pan-dimensional vending machine. Grab it and press [E]: it takes some of the team's money and drops
    /// a random snack or drink from somewhere else. Most are food. Some aren't, quite. A level extra like SCP-294.
    /// </summary>
    internal class Scp261 : HeldLoot
    {
        internal static PrefabRef Prefab;
        /// <summary>Mod Test Kit's MISC tab: put one against the wall you face.</summary>
        internal static string SpawnForTest() => LevelExtras.PlaceForTest(Prefab, PlaceHalf, "SCP-261");
        internal static readonly string[] Parts = { "scp261", "scp261_base" };
        internal static readonly Vector3 PlaceHalf = new Vector3(0.6f, 0.94f, 0.5f);
        static readonly Vector3 Flap = new Vector3(-0.1f, 0.3f, 0.6f);    // in front of the drop flap (model space, before centring)
        static AudioClip coin, thunk;
        static readonly Item[] snacks = new Item[3];
        Transform model;

        protected override string Hint => $"SCP-261 [E]: ${Plugin.VendPrice.Value}k for a snack";

        internal static void BuildAndRegister()
        {
            var go = Build.Loot("Valuable SCP-261", Build.BigLoot, Parts, ValuableVolume.Type.Big,
                Plugin.VendValueMin.Value, Plugin.VendValueMax.Value);
            Build.Feel(go, "Heavy++", "Strong+", "Metal Hollow Big");
            var com = go.transform.Find("Center of Mass") ?? new GameObject("Center of Mass").transform;
            com.SetParent(go.transform, false); com.localPosition = new Vector3(0f, 0.3f, 0f);
            go.AddComponent<Scp261>();
            Prefab = Build.RegisterLoot(go, false);
            snacks[0] = Snack261.BuildAndRegister("Soda", "scp261_soda", "A can of something fizzy. The label is in no language you know.");
            snacks[1] = Snack261.BuildAndRegister("Crisps", "scp261_crisps", "A bag of crisps. Probably crisps.");
            snacks[2] = Snack261.BuildAndRegister("Onigiri", "scp261_onigiri", "A rice ball wrapped in seaweed. Still warm.");
        }

        protected override void Awake() { base.Awake(); model = transform.Find("SL Model"); }

        protected override void HostWork(PlayerAvatar p)
        {
            if (!SemiFunc.RunIsLevel()) return;
            int price = Mathf.Max(0, Plugin.VendPrice.Value), have = SemiFunc.StatGetRunCurrency();
            if (have < price) { Say($"SCP-261: not enough money (${price}k a go)."); return; }
            var pick = snacks[Random.Range(0, snacks.Length)];
            if (!pick) return;
            SemiFunc.StatSetRunCurrency(have - price);
            StartCoroutine(Drop(pick));
            if (SemiFunc.IsMultiplayer()) photonView.RPC(nameof(BuyRPC), RpcTarget.All, pick.itemName);
            else BuyRPC(pick.itemName);
        }

        IEnumerator Drop(Item pick)
        {
            yield return new WaitForSeconds(0.9f);
            Vector3 local = model ? transform.InverseTransformPoint(model.TransformPoint(Flap)) : Flap;
            var made = REPOLib.Modules.Items.SpawnItem(pick, transform.TransformPoint(local), Random.rotation);
            if (made) StartCoroutine(Keep(pick, made));
        }

        [PunRPC]
        public void BuyRPC(string what, PhotonMessageInfo info = default)
        {
            if (!SemiFunc.MasterOnlyRPC(info)) return;
            if (!coin) { coin = Coin(); thunk = Thunk(); }
            SlAssets.Play(coin, transform.position, transform, 0.8f, 10f);
            StartCoroutine(Later(0.9f, () => SlAssets.Play(thunk, transform.position, transform, 1f, 12f)));
            if (CurrencyUI.instance) { CurrencyUI.instance.FetchCurrency(); CurrencyUI.instance.Show(); }
            var me = PlayerController.instance;
            if (me && Vector3.Distance(me.transform.position, transform.position) < 6f && ItemInfoUI.instance)
                ItemInfoUI.instance.ItemInfoText(null, "SCP-261 drops: " + what);
        }

        static IEnumerator Later(float s, System.Action a) { yield return new WaitForSeconds(s); a(); }

        static AudioClip Make(string name, float seconds, System.Func<float, float> f)
        {
            int rate = 24000, n = (int)(rate * seconds);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)rate), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, rate, false); c.SetData(d, 0); return c;
        }

        /// <summary>Coins dropping through the works.</summary>
        static AudioClip Coin() => Make("SCP-261 coin", 0.6f, t =>
        {
            float a = t % 0.15f;
            return (Mathf.Sin(2f * Mathf.PI * 3900f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 5600f * t)) * Mathf.Exp(-a * 35f) * 0.3f * Mathf.Exp(-t * 2f);
        });

        static readonly System.Random rng = new System.Random(261);
        /// <summary>A can landing in the tray.</summary>
        static AudioClip Thunk() => Make("SCP-261 thunk", 0.35f, t =>
            (Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.8f + ((float)rng.NextDouble() * 2f - 1f) * 0.5f) * Mathf.Exp(-t * 18f));
    }

    /// <summary>
    /// One of SCP-261's snacks: eat it ([E]) for some health back. Now and then it's something odd. Never sold in the shop.
    /// </summary>
    internal class Snack261 : UseItem
    {
        string kind;
        protected override string Label => "Snack";

        internal static Item BuildAndRegister(string kind, string part, string description)
        {
            string name = "SCP-261 " + kind;
            var go = Build.ShopItem("Item " + name, name, description, SemiFunc.itemType.healthPack, 1000, 1000, new[] { part });
            go.AddComponent<Snack261>().kind = kind;
            var item = go.GetComponent<ItemAttributes>().item;
            item.maxAmountInShop = 0;   // only from the machine
            Build.Register(go, name);
            return item;
        }

        protected override void Awake() { base.Awake(); if (string.IsNullOrEmpty(kind)) kind = name.Contains("Soda") ? "Soda" : name.Contains("Crisps") ? "Crisps" : "Onigiri"; }

        protected override bool HostUse(PlayerAvatar player, out int data)
        {
            data = 0;
            if (!player.playerHealth) return false;
            float r = Random.value;
            if (r < 0.12f) { data = 1; player.playerHealth.HurtOther(10, player.transform.position, false); }                // off
            else if (r < 0.22f) { data = 2; player.playerHealth.HealOther(Plugin.SnackHeal.Value * 3, true); }                // wonderful
            else player.playerHealth.HealOther(Mathf.RoundToInt(Plugin.SnackHeal.Value * Random.Range(0.6f, 1.4f)), true);
            return true;
        }

        protected override void OnUsed(PlayerAvatar player, int data, bool gone)
        {
            if (!player.isLocal) return;
            string what = kind == "Soda" ? "the soda" : kind == "Crisps" ? "the crisps" : "the onigiri";
            string text = data == 1 ? $"Something about {what} was very wrong." : data == 2 ? $"That was the best thing you've ever eaten." : $"You finish {what}.";
            if (ItemInfoUI.instance) { UseItem.Showing = text; UseItem.ShowingUntil = Time.time + 3f; ItemInfoUI.instance.ItemInfoText(null, text); }
        }
    }
}
