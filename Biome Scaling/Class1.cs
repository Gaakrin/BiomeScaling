using BepInEx;
using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;
using static BiomeDamageScaling;

[BepInPlugin("gaakrin.biomescaling", "Biome Scaling", "1.2.0")]

//list of max.armor per biome
public class BiomeScaling : BaseUnityPlugin
{
    public static Dictionary<Heightmap.Biome, BiomeLimits> Limits;

    private void Awake()
    {
        Limits = new Dictionary<Heightmap.Biome, BiomeLimits>()
        {   
            { Heightmap.Biome.Meadows,     new BiomeLimits(24f) },
            { Heightmap.Biome.BlackForest, new BiomeLimits(42f) },
            { Heightmap.Biome.Swamp,       new BiomeLimits(60f) },
            { Heightmap.Biome.Mountain,    new BiomeLimits(78f) },
            { Heightmap.Biome.Plains,      new BiomeLimits(96f) },
            { Heightmap.Biome.Mistlands,   new BiomeLimits(114f) }
        };

        Harmony harmony = new Harmony("gaakrin.biomescaling");
        harmony.PatchAll();
    }
}

//list of max. health per biome
public static class BiomeHpLimits
{
    public static readonly Dictionary<Heightmap.Biome, float> MaxHpByBiome =
        new Dictionary<Heightmap.Biome, float>()
        {   
            { Heightmap.Biome.Meadows,     115f },
            { Heightmap.Biome.BlackForest, 145f },
            { Heightmap.Biome.Swamp,       175f },
            { Heightmap.Biome.Mountain,    195f },
            { Heightmap.Biome.Plains,      250f },
            { Heightmap.Biome.Mistlands,   270f }
        };
}

//list of max. weapon dmg allowed per biome
public static class BiomeDamageScaling
{
    public static readonly Dictionary<Heightmap.Biome, List<DamageTier>> BiomeTiers =
        new Dictionary<Heightmap.Biome, List<DamageTier>>()
        {
            {
                Heightmap.Biome.Meadows, 
                new List<DamageTier>()
                {
                    new DamageTier(30f)
                }
            },
            {
                Heightmap.Biome.BlackForest,
                new List<DamageTier>()
                {
                    new DamageTier(50f)
                }
            },
            {
                Heightmap.Biome.Swamp,
                new List<DamageTier>()
                {
                    new DamageTier(75f)
                }
            },
            {
                Heightmap.Biome.Mountain,
                new List<DamageTier>()
                {
                    new DamageTier(100f)
                }
            },
            {
                Heightmap.Biome.Plains,
                new List<DamageTier>()
                {
                    new DamageTier(125f)
                }
            },
            {
                Heightmap.Biome.Mistlands,
                new List<DamageTier>()
                {
                    new DamageTier(150f)
                }
            }
        };

    //method to compare player's biome vs mob's biome, if mob's biome is higher than player's current biome, apply the scale to mob's instead
    public static class BiomePriority
    {
        public static readonly Dictionary<Heightmap.Biome, int> Priority =
            new Dictionary<Heightmap.Biome, int>
            {
            { Heightmap.Biome.None, 0 },
            { Heightmap.Biome.Ocean, 0 },
            { Heightmap.Biome.Meadows, 0 },
            { Heightmap.Biome.BlackForest, 1 },
            { Heightmap.Biome.Swamp, 2 },
            { Heightmap.Biome.Mountain, 3 },
            { Heightmap.Biome.Plains, 4 },
            { Heightmap.Biome.Mistlands, 5 },
            { Heightmap.Biome.AshLands, 6 },
            { Heightmap.Biome.DeepNorth, 7 }
            };

        public static Heightmap.Biome GetHigher(Heightmap.Biome a, Heightmap.Biome b)
        {
            return Priority[b] > Priority[a] ? b : a;
        }
    }

    //logic to compare current weapon's dmg with biome's cap
    public static float GetWeapon(Heightmap.Biome biome, float weaponDamage)
    {
        if (!BiomeTiers.TryGetValue(biome, out List<DamageTier> tiers)) return weaponDamage;

        foreach (DamageTier tier in tiers)
        {
            if (weaponDamage >= tier.damageLimit)
                return tier.damageLimit;
        }
        return weaponDamage;
    }
}

public class BiomeLimits
{
    public float maxArmor;

    public BiomeLimits(float armor)
    {
        maxArmor = armor;
    }
}

public class DamageTier
{
    public float damageLimit;

    public DamageTier(float limit)
    {
        damageLimit = limit;
    }
}

public static class EventHelper
{
    public static bool IsNearBase(Player player)
    {
        int baseValue = Traverse.Create(player).Field("m_baseValue").GetValue<int>();
        return baseValue >= 3;
    }
}

public static class NearbyThreatScanner
{
    private const float ScanRadius = 50f;

    public static Heightmap.Biome GetEffectiveBiome(Player player)
    {
        Heightmap.Biome effectiveBiome = player.GetCurrentBiome();
        Vector3 center = player.transform.position;

        int highestPriority = BiomePriority.Priority[effectiveBiome];
        Heightmap.Biome highestBiome = effectiveBiome;

        foreach (Character c in Character.GetAllCharacters())
        {
            if (Vector3.Distance(center, c.transform.position) > ScanRadius) continue;

            ZNetView znv = c.GetComponent<ZNetView>();
            if (znv == null || !znv.IsValid()) continue;

            //getting mob's prefab
            int prefabHash = znv.GetZDO().GetPrefab();
            GameObject prefabGO = ZNetScene.instance.GetPrefab(prefabHash);
            if (prefabGO == null) continue;

            string prefab = prefabGO.name;

            Heightmap.Biome mobBiome = effectiveBiome;

            switch (prefab)
            {
                case "Charred_Archer": mobBiome = Heightmap.Biome.AshLands; break;
                case "Charred_Melee": mobBiome = Heightmap.Biome.AshLands; break;
                case "Seeker": mobBiome = Heightmap.Biome.Mistlands; break;
                case "Goblin": mobBiome = Heightmap.Biome.Plains; break;
                case "Draugr": mobBiome = Heightmap.Biome.Swamp; break;
            }

            int mobPriority;
            if (!BiomePriority.Priority.TryGetValue(mobBiome, out mobPriority)) continue;

            if (mobPriority > highestPriority)
            {
                highestPriority = mobPriority;
                highestBiome = mobBiome;
            }
        }
        return highestBiome;
    }
}

//logic to calculate and apply player's max. damage per biome
[HarmonyPatch(typeof(Attack), "OnAttackTrigger")]
public static class OnAttackTrigger
{
    [HarmonyPrefix]
    public static void Prefix(Attack __instance)
    {
        var character = Traverse.Create(__instance)
            .Field("m_character")
            .GetValue<Humanoid>();

        var player = character as Player;
        if (player == null) return;

        if (EventHelper.IsNearBase(player)) return;

        var weapon = player.GetCurrentWeapon();
        if (weapon == null) return;

        Heightmap.Biome biome = NearbyThreatScanner.GetEffectiveBiome(player);

        if (!BiomeDamageScaling.BiomeTiers.TryGetValue(biome, out var _)) return;

        float weaponDamage = weapon.m_shared.m_damages.GetTotalDamage();

        float maxDamage = BiomeDamageScaling.GetWeapon(biome, weaponDamage);

        if (weaponDamage > maxDamage)
        {
            float factor = maxDamage / weaponDamage;

            __instance.m_damageMultiplier *= factor;
            __instance.m_forceMultiplier *= factor;
            __instance.m_staggerMultiplier *= factor;
            __instance.m_attackHitNoise *= factor;
        }
    }
}

//logic to set max. health according to player's biome
[HarmonyPatch(typeof(Player), "UpdateFood")]
public static class PlayerHealth_UpdateFood
{
    private static Dictionary<Player, Heightmap.Biome> lastBiome = new Dictionary<Player, Heightmap.Biome>(); //saves last biome per player
    private static Dictionary<Player, float> lastMaxHP = new Dictionary<Player, float>(); //saves last max hp on previous tick per player
    private static Dictionary<Player, float> lastFactor = new Dictionary<Player, float>(); //saves last hp multiply factor per player

    static void Postfix(Player __instance)
    {
        if (__instance == null || !__instance.IsPlayer()) return;

        //filling empty dictionaries, can be ignored
        if (!lastMaxHP.ContainsKey(__instance))
        {
            lastMaxHP[__instance] = __instance.GetMaxHealth();
        }

        if (!lastBiome.ContainsKey(__instance))
        {
            lastBiome[__instance] = __instance.GetCurrentBiome();
        }

        if (!lastFactor.ContainsKey(__instance))
        {
            lastFactor[__instance] = 1f;
        }

        //beginning of logic here
        lastMaxHP.TryGetValue(__instance, out float prevMaxHP);
        lastFactor.TryGetValue(__instance, out float prevFactor);
        lastBiome.TryGetValue(__instance, out var prevBiome);

        Heightmap.Biome biome = NearbyThreatScanner.GetEffectiveBiome(__instance);

        if (BiomeHpLimits.MaxHpByBiome.TryGetValue(biome, out float biomeMaxHp)) //checks if current biome is listed
        {
            //checks if player is near a base
            if (EventHelper.IsNearBase(__instance))
            {
                if (__instance.GetMaxHealth() > prevMaxHP)
                {
                    float newMaxHp = __instance.GetMaxHealth();
                    __instance.SetHealth(newMaxHp * prevFactor); //keeps hp percentage

                    lastMaxHP[__instance] = newMaxHp;
                    lastFactor[__instance] = __instance.GetHealth() / __instance.GetMaxHealth();
                }
            }
            //apply only once per listed biome change OR when leaving a base
            else if (prevBiome != biome || !EventHelper.IsNearBase(__instance) && prevMaxHP > biomeMaxHp)
            {
                __instance.SetMaxHealth(biomeMaxHp);
                __instance.SetHealth(biomeMaxHp * prevFactor); //keeps hp percentage

                lastMaxHP[__instance] = biomeMaxHp;
                lastBiome[__instance] = biome;
            }
            else //will keep tracking max hp and percentage factor until change biomes again
            {
                __instance.SetMaxHealth(prevMaxHP);

                lastMaxHP[__instance] = __instance.GetMaxHealth();
                lastFactor[__instance] = __instance.GetHealth() / __instance.GetMaxHealth();
            }
        }
        else if (prevBiome != biome && __instance.GetMaxHealth() > prevMaxHP) //first check on unlisted biomes
        {
            float newMaxHp = __instance.GetMaxHealth();
            __instance.SetHealth(newMaxHp * prevFactor);

            lastMaxHP[__instance] = newMaxHp;
            lastBiome[__instance] = biome;
        }
        else //will keep tracking max hp and percentage factor until change biomes again
        {
            lastMaxHP[__instance] = __instance.GetMaxHealth();
            lastFactor[__instance] = __instance.GetHealth() / __instance.GetMaxHealth();
        } 
    }
}

//logic to update player's armor according to its current biome
[HarmonyPatch(typeof(Player), nameof(Player.GetBodyArmor))]
public static class Player_GetBodyArmor
{
    static void Postfix(Player __instance, ref float __result)
    {
        if (__instance == null || !__instance.IsPlayer()) return;

        if (EventHelper.IsNearBase(__instance)) return;

        Heightmap.Biome biome = NearbyThreatScanner.GetEffectiveBiome(__instance);

        if (!BiomeScaling.Limits.TryGetValue(biome, out BiomeLimits limits)) return;

        float maxAllowedArmor = limits.maxArmor;

        if (__result > maxAllowedArmor)
            __result = maxAllowedArmor;
    }
}