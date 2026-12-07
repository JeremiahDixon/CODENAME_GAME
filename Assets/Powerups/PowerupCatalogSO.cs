using UnityEngine;

/// <summary>
/// Every powerup the game knows about, loaded from Resources/PowerupCatalog. The level-up menu offers
/// the pool on top of whatever its scene lists, finds evolution recipes here, and falls back to the
/// fallback rewards when nothing else can be offered. Built by Tools/CODENAME/Build Evolutions.
/// </summary>
[CreateAssetMenu(fileName = "PowerupCatalog", menuName = "Scriptable Objects/PowerupCatalog")]
public class PowerupCatalogSO : ScriptableObject
{
    public const string RESOURCE_PATH = "PowerupCatalog";

    [Tooltip("Weapons and passives offered in every level.")]
    public PowerupSO[] pool = new PowerupSO[0];
    [Tooltip("Evolution and Class Ascension recipes.")]
    public PowerupSO[] evolutions = new PowerupSO[0];
    [Tooltip("Repeatable rewards for when the build is complete (gold, healing).")]
    public PowerupSO[] fallbacks = new PowerupSO[0];

    static PowerupCatalogSO cached;

    public static PowerupCatalogSO Load()
    {
        if (cached == null) cached = Resources.Load<PowerupCatalogSO>(RESOURCE_PATH);
        return cached;
    }
}
