using System;
using UnityEngine;

namespace NeonDash
{
    /// <summary>Everything that survives closing the game.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public int coins, bestDistance, bestScore, runs;
        [Tooltip("Level of each power-up, in the order of PowerUp.")] public int[] upgrades = new int[PowerTimers.Kinds];
        [Tooltip("One bit per outfit.")] public int owned = 1;
        public int outfit;
        [Tooltip("Jetpacks bought and not used yet.")] public int jets;
        [Tooltip("Set once older progress has been given its jetpacks.")] public bool jetsGiven;
        [Tooltip("One bit per coat, in the order of Coat. The first means none.")] public int coats = 1;
        [Tooltip("Worn over the outfit: a Coat.")] public int coat;
        public float music = 0.7f, sound = 0.9f, voice = 1f;
        [Tooltip("-1 until the player chooses.")] public int graphics = -1;

        public bool Owns(int item) => (owned & (1 << item)) != 0;
        public bool Owns(Coat c) => (coats & (1 << (int)c)) != 0;
    }

    /// <summary>Loads and stores <see cref="SaveData"/> as one JSON string.</summary>
    public static class Save
    {
        const string Key = "neondash.save", OldBest = "neondash.best";
        static SaveData data;
        /// <summary>Tests write under another key, so they never touch the player's progress.</summary>
        public static string Slot { get; private set; } = Key;
        public static event Action Changed;

        // Runs even when the Editor keeps static state between plays.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { data = null; Changed = null; Slot = Key; }

        public static SaveData Data => data ??= Load();

        public static void UseSlot(string slot) { Slot = slot ?? Key; data = null; Changed?.Invoke(); }

        static SaveData Load()
        {
            SaveData d = null;
            try { d = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Slot, "")); }
            catch (ArgumentException) { Debug.LogWarning("Saved progress could not be read; starting fresh."); }
            d ??= new SaveData();
            if (d.upgrades == null || d.upgrades.Length != PowerTimers.Kinds) Array.Resize(ref d.upgrades, PowerTimers.Kinds);
            // Before jetpacks could be bought, the shop only sold longer flights, which looked the same. Each of those now also counts as one jetpack.
            if (!d.jetsGiven) { d.jets += d.upgrades[(int)PowerUp.Jetpack]; d.jetsGiven = true; }
            d.owned |= 1;
            if (!d.Owns(d.outfit)) d.outfit = 0;
            d.coats |= 1; if (d.coat < 0 || d.coat > (int)Coat.Jacket || !d.Owns((Coat)d.coat)) d.coat = 0;
            if (Slot == Key) d.bestDistance = Mathf.Max(d.bestDistance, PlayerPrefs.GetInt(OldBest, 0));
            return d;
        }

        /// <summary>Remembers a change in the middle of a run: no disk access and nobody is told, so no frame is lost.</summary>
        public static void Keep() => PlayerPrefs.SetString(Slot, JsonUtility.ToJson(Data));

        public static void Write()
        {
            PlayerPrefs.SetString(Slot, JsonUtility.ToJson(Data)); PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
