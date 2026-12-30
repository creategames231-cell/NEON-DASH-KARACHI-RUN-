using System;
using UnityEngine;

namespace NeonDash
{
    [Serializable] public sealed class Outfit { public string name; public Color cloth = Color.white, trim = Color.white; [Min(0)] public int price; }
    [Serializable] public sealed class CoatInfo { public string name, use; public Sprite icon; [Min(0)] public int price; }
    [Serializable] public sealed class PowerInfo { public string name; public Sprite icon; [Min(0.5f)] public float seconds = 8f, extraPerLevel = 2f; public Color color = Color.white; }

    /// <summary>What the shop sells, and how long power-ups last. Buying is plain logic on a SaveData, so it can be tested.</summary>
    [CreateAssetMenu(menuName = "Neon Dash/Shop Catalog")]
    public sealed class ShopCatalog : ScriptableObject
    {
        [Tooltip("In the order of the PowerUp enum.")] public PowerInfo[] powers;
        public int[] upgradeCost = { 150, 350, 700, 1200, 2000 };
        public Outfit[] outfits;
        [Tooltip("In the order of the Coat enum, without None.")] public CoatInfo[] coats;
        [Tooltip("Price of one jetpack to use whenever the player likes, and how many he can carry."), Min(0)] public int jetPrice = 200;
        [Min(1)] public int maxJets = 9;

        public int MaxLevel => upgradeCost.Length;
        public float Seconds(PowerUp kind, SaveData d) => powers[(int)kind].seconds + powers[(int)kind].extraPerLevel * Mathf.Clamp(d.upgrades[(int)kind], 0, MaxLevel);
        /// <summary>Price of the next level, or -1 when it is at the top.</summary>
        public int NextCost(PowerUp kind, SaveData d) => d.upgrades[(int)kind] >= MaxLevel ? -1 : upgradeCost[d.upgrades[(int)kind]];

        public bool TryUpgrade(PowerUp kind, SaveData d)
        {
            int cost = NextCost(kind, d);
            if (cost < 0 || d.coins < cost) return false;
            d.coins -= cost; d.upgrades[(int)kind]++; return true;
        }

        public bool TryBuyJet(SaveData d)
        {
            if (d.jets >= maxJets || d.coins < jetPrice) return false;
            d.coins -= jetPrice; d.jets++; return true;
        }

        public CoatInfo Info(Coat c) => coats[(int)c - 1];
        public bool CanHave(Coat c, SaveData d) => c == Coat.None || d.Owns(c) || d.coins >= Info(c).price;

        /// <summary>Puts a coat on, or buys it first. None takes it off.</summary>
        public bool TryCoat(Coat c, SaveData d)
        {
            if (!CanHave(c, d)) return false;
            if (!d.Owns(c)) { d.coins -= Info(c).price; d.coats |= 1 << (int)c; }
            d.coat = (int)c; return true;
        }

        /// <summary>Wears an owned outfit, or buys it first.</summary>
        public bool TryWear(int item, SaveData d)
        {
            if (item < 0 || item >= outfits.Length) return false;
            if (!d.Owns(item))
            {
                if (d.coins < outfits[item].price) return false;
                d.coins -= outfits[item].price; d.owned |= 1 << item;
            }
            d.outfit = item; return true;
        }
    }
}
