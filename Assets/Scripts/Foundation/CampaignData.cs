using System;
using System.Collections.Generic;
using UnityEngine;

namespace JuanCapi
{
    public enum CampaignReward { Sword, Dash, PlasmaGun, PlasmaShield, Director, DoubleJump }

    [Serializable]
    public sealed class CampaignData : ISerializationCallbackReceiver
    {
        private const string DirectorDefeatedId = "DIRECTOR"; // Identificador persistente del Director para migrar el doble salto
        private const string CapatazasDefeatedId = "CAPATAZAS"; // Identificador persistente de Las Capatazas derrotadas
        private const string LaMansionSceneId = "LaMansion"; // Identificador de la calle nocturna de La Mansión
        private const string MansionArenaSceneId = "MansionArena"; // Identificador de la escena de arena final de Las Capatazas
        private const string MansionArenaRegionName = "La Mansión"; // Región visible al migrar guardados hacia MansionArena
        private const string StreetCheckpoint1 = "CP_X01"; // Primer checkpoint válido de la calle nocturna
        private const string StreetCheckpoint2 = "CP_X02"; // Segundo checkpoint válido de la calle nocturna
        private const string StreetCheckpoint3 = "CP_X03"; // Tercer checkpoint válido de la calle nocturna (antes del Élite)
        private const string MansionArenaCheckpointId = "CP_X04"; // Único checkpoint válido dentro de MansionArena
        private const float MansionMigrationThresholdX = 110f; // Coordenada X desde la cual un guardado viejo en LaMansion migra a MansionArena
        private const float MansionArenaSpawnX = 162f; // Posición X de entrada a MansionArena al migrar partidas guardadas
        private const float MansionArenaPostVictoryX = 201f; // Posición X segura tras la arena al migrar partidas con Las Capatazas vencidas
        private const float MansionArenaMaxX = 212f; // Límite derecho válido dentro de MansionArena
        private const float SafeGroundY = 0.08f; // Altura estándar sobre el suelo base y=0
        private const string CheckpointPattern = @"^CP_[BPAMX]0[1-6]$"; // Formato válido de checkpoints incluyendo La Mansión (X)
        public const int MaxUpgradeLevel = 3; // Nivel máximo de cada mejora del banco
        public const int BaseAmmo = 3; // Munición base del disparador de plasma sin mejoras
        public const int MaxAmmoCap = BaseAmmo + MaxUpgradeLevel; // Capacidad máxima absoluta del cargador (6 balas)
        public const int BaseShield = 100; // Energía base del escudo de plasma sin mejoras
        public const int ShieldPerLevel = 25; // Energía máxima adicional por nivel de Escudo reforzado
        public const float SwiftBonusPerLevel = 0.15f; // Incremento acumulativo de velocidad de espada por nivel (+15 %)
        public const float ReachBonusPerLevel = 0.15f; // Incremento acumulativo de alcance de espada por nivel (+15 %)
        public const int FruitGoldCost = 15; // Costo en oro de una fruta medicinal en el banco
        public const int CellGoldCost = 20; // Costo en oro de una celda de reserva en el banco
        public static readonly int[] UpgradeGoldCost = { 40, 75, 120 }; // Costo en oro por nivel (1, 2 y 3) de las mejoras del banco
        public static readonly int[] UpgradeScrapCost = { 8, 15, 25 }; // Costo en chatarra por nivel (1, 2 y 3) de las mejoras del banco
        public static readonly float[] ReloadSecondsByLevel = { 6f, 4.5f, 3.4f, 2.5f }; // Tiempo de recarga completa por nivel de Recarga rápida (~25 % menos por nivel)
        public string campaignId = Guid.NewGuid().ToString("N");
        public string scene = "LV1";
        public string region = "Quebrada de la sierra";
        public string checkpoint = "CP_B01";
        public bool hasPosition;
        public float x, y, z;
        public int maxHearts = 3;
        public int healthQuarters = 12;
        public int heartPieces;
        public int gold, scrap, fruit, cells;
        public bool sword, dash, gun, shield, doubleJump, completed, introSeen;
        public bool fastReload, reinforcedShield, maintenanceKey;
        public int reloadLevel, shieldLevel, magazineLevel, swiftLevel, reachLevel;
        public int ammunition = BaseAmmo;
        public float reloadRemaining, shieldEnergy = 100;
        public string equippedWeapon = "sword";
        public string assignedConsumable = "fruit";
        public double activeSeconds;
        public int deaths;
        public int sierraLayout;
        public bool sierraFinished;
        public double sierraSeconds;
        public int swampLayout;
        public bool swampFinished;
        public double swampStarted, swampSeconds;
        public int mineLayout;
        public double mineStarted,mineSeconds,campaignSeconds;
        public bool epilogueSeen;
        public List<string> collected = new List<string>();
        public List<string> defeated = new List<string>();
        public List<string> rescues = new List<string>();
        public List<string> records = new List<string>();
        public List<string> purchases = new List<string>();

        private static bool AllUpgradesActive => DeveloperTools.SessionActive && DeveloperTools.AllAbilities;
        public int EffectiveReloadLevel => AllUpgradesActive ? MaxUpgradeLevel : Mathf.Clamp(reloadLevel, 0, MaxUpgradeLevel);
        public int EffectiveShieldLevel => AllUpgradesActive ? MaxUpgradeLevel : Mathf.Clamp(shieldLevel, 0, MaxUpgradeLevel);
        public int EffectiveMagazineLevel => AllUpgradesActive ? MaxUpgradeLevel : Mathf.Clamp(magazineLevel, 0, MaxUpgradeLevel);
        public int EffectiveSwiftLevel => AllUpgradesActive ? MaxUpgradeLevel : Mathf.Clamp(swiftLevel, 0, MaxUpgradeLevel);
        public int EffectiveReachLevel => AllUpgradesActive ? MaxUpgradeLevel : Mathf.Clamp(reachLevel, 0, MaxUpgradeLevel);
        public int MaximumHealth => maxHearts * 4;
        public int MaximumShield => BaseShield + EffectiveShieldLevel * ShieldPerLevel;
        public int MaximumAmmo => BaseAmmo + EffectiveMagazineLevel;
        public float ReloadDuration => ReloadSecondsByLevel[EffectiveReloadLevel];
        public float SwordSpeedMultiplier => 1f + EffectiveSwiftLevel * SwiftBonusPerLevel;
        public float SwordReachMultiplier => 1f + EffectiveReachLevel * ReachBonusPerLevel;
        public int UpgradeLevel(string id) => id == "reload" ? reloadLevel : id == "shield" ? shieldLevel : id == "magazine" ? magazineLevel : id == "swift" ? swiftLevel : id == "reach" ? reachLevel : -1;
        public static bool IsUpgradeId(string id) => id == "reload" || id == "shield" || id == "magazine" || id == "swift" || id == "reach";
        public void NextPurchaseCost(string id, out int goldCost, out int scrapCost)
        {
            if (id == "fruit") { goldCost = FruitGoldCost; scrapCost = 0; return; }
            if (id == "cell") { goldCost = CellGoldCost; scrapCost = 0; return; }
            int level = UpgradeLevel(id);
            if (level < 0 || level >= MaxUpgradeLevel) { goldCost = 0; scrapCost = 0; return; }
            goldCost = UpgradeGoldCost[level]; scrapCost = UpgradeScrapCost[level];
        }
        public CampaignData Clone() => JsonUtility.FromJson<CampaignData>(JsonUtility.ToJson(this));
        public bool Heal(int quarters)
        {
            if (quarters <= 0 || healthQuarters <= 0 || healthQuarters >= MaximumHealth) return false;
            healthQuarters = Math.Min(MaximumHealth, healthQuarters + quarters);
            return true;
        }
        public bool Collect(string id, string item, int amount = 1)
        {
            if (string.IsNullOrWhiteSpace(id) || collected.Contains(id) || amount <= 0) return false;
            switch (item)
            {
                case "gold": if (gold > 9999 - amount) return false; gold += amount; break;
                case "scrap": if (scrap > 999 - amount) return false; scrap += amount; break;
                case "fruit": if (fruit + amount > 3) return false; fruit += amount; break;
                case "cell": if (cells + amount > 3) return false; cells += amount; break;
                case "heart": if (!Heal(4 * amount)) return false; break;
                case "piece":
                    if (maxHearts >= 20) return false;
                    heartPieces += amount;
                    while (heartPieces >= 4 && maxHearts < 20) { heartPieces -= 4; maxHearts++; healthQuarters = MaximumHealth; }
                    if (maxHearts == 20) heartPieces = 0;
                    break;
                case "container":
                    if (maxHearts >= 20) return false;
                    maxHearts = Math.Min(20, maxHearts + amount); healthQuarters = MaximumHealth; break;
                case "record": if (records.Count >= 6) return false; records.Add(id); break;
                default: return false;
            }
            collected.Add(id); return true;
        }
        public bool Use(string item)
        {
            if (healthQuarters <= 0) return false;
            if (item == "fruit" && fruit > 0 && Heal(12)) { fruit--; return true; }
            if (item == "cell" && cells > 0 && shield && shieldEnergy < MaximumShield)
            { cells--; shieldEnergy = Math.Min(MaximumShield, shieldEnergy + 50); return true; }
            return false;
        }
        public bool Grant(CampaignReward reward)
        {
            switch (reward)
            {
                case CampaignReward.Sword:
                    if (sword) return false; sword = true; checkpoint = "CP_B02"; break;
                case CampaignReward.Dash:
                    if (!sword || dash) return false; dash = true; checkpoint = "CP_B05";
                    Collect("BOSS_RASTREADOR_HEART", "container"); break;
                case CampaignReward.PlasmaGun:
                    if (!dash || gun) return false; gun = true; checkpoint = "CP_P05"; ammunition = 3; break;
                case CampaignReward.PlasmaShield:
                    if (!gun || shield) return false; shield = true; checkpoint = "CP_A05";
                    Collect("BOSS_CAIMAN_HEART", "container"); break;
                case CampaignReward.DoubleJump:
                    if (!shield || doubleJump) return false; doubleJump = true; checkpoint = "CP_M06"; break;
                case CampaignReward.Director:
                    if (!shield || completed) return false; completed = true; doubleJump = true; checkpoint = "CP_M06"; break;
                default: return false;
            }
            return true;
        }
        public void OnBeforeSerialize() { }
        public void OnAfterDeserialize()
        {
            if (!doubleJump && defeated != null && defeated.Contains(DirectorDefeatedId)) doubleJump = true;
            if (fastReload && reloadLevel < 1) reloadLevel = 1;
            if (reinforcedShield && shieldLevel < 1) shieldLevel = 1;
            if (reloadLevel > 0) fastReload = true;
            if (shieldLevel > 0) reinforcedShield = true;
            MigrateMansionScene();
        }
        public void MigrateMansionScene()
        {
            if (scene != LaMansionSceneId) return;
            if (checkpoint != MansionArenaCheckpointId && !(hasPosition && x > MansionMigrationThresholdX)) return;
            bool sistersWon = completed || (defeated != null && defeated.Contains(CapatazasDefeatedId));
            scene = MansionArenaSceneId;
            checkpoint = MansionArenaCheckpointId;
            region = MansionArenaRegionName;
            if (sistersWon) { if (!hasPosition || x < MansionArenaSpawnX || x > MansionArenaMaxX) x = MansionArenaPostVictoryX; }
            else x = MansionArenaSpawnX;
            y = SafeGroundY; z = 0f; hasPosition = true;
        }
        public string PurchaseProblem(string id, string shelter)
        {
            if (!rescues.Contains("MARA")) return "El banco se abre al ayudar a Mara.";
            if (IsUpgradeId(id))
            {
                if ((id == "reload" || id == "magazine") && !gun) return "Requiere el disparador de plasma.";
                if (id == "shield" && !shield) return "Requiere el escudo de plasma.";
                if ((id == "swift" || id == "reach") && !sword) return "Requiere la espada de plasma.";
                int level = UpgradeLevel(id);
                if (level >= MaxUpgradeLevel) return "Mejora al nivel máximo.";
                if (gold < UpgradeGoldCost[level] || scrap < UpgradeScrapCost[level]) return "No tienes suficientes recursos.";
                return null;
            }
            if (id == "fruit" && fruit >= 3) return "Ya tienes tres frutas.";
            if (id == "cell" && (!shield || cells >= 3)) return "Requiere escudo y espacio en provisiones.";
            if (id != "fruit" && id != "cell") return "Mejora desconocida.";
            int price = id == "fruit" ? FruitGoldCost : CellGoldCost;
            if (gold < price) return "No tienes suficientes recursos.";
            int stock = purchases.FindAll(p => p.StartsWith(shelter + ":" + id + ":", StringComparison.Ordinal)).Count;
            if ((id == "fruit" && stock >= 2) || (id == "cell" && stock >= 1)) return "Agotado en este refugio.";
            return null;
        }
        public bool Purchase(string id, string shelter)
        {
            if (PurchaseProblem(id, shelter) != null) return false;
            NextPurchaseCost(id, out int price, out int material);
            gold -= price; scrap -= material;
            if (id == "fruit") fruit++;
            if (id == "cell") cells++;
            if (id == "reload") { reloadLevel++; fastReload = true; }
            if (id == "shield") { shieldLevel++; reinforcedShield = true; shieldEnergy = Math.Min(MaximumShield, shieldEnergy + ShieldPerLevel); }
            if (id == "magazine") { magazineLevel++; ammunition = Math.Min(MaximumAmmo, ammunition + 1); }
            if (id == "swift") swiftLevel++;
            if (id == "reach") reachLevel++;
            purchases.Add(shelter + ":" + id + ":" + purchases.Count);
            return true;
        }
        public bool IsValid(out string reason)
        {
            reason = "Datos de campaña inválidos.";
            if (string.IsNullOrEmpty(campaignId) || campaignId.Length > 64 || string.IsNullOrEmpty(region) || region.Length > 80) return false;
            if (scene != "LV1" && scene != "AmazoniaTerrestre" && scene != "AmazoniaAcuatica" && scene != "MinerTown" && scene != LaMansionSceneId && scene != MansionArenaSceneId) return false;
            if (!System.Text.RegularExpressions.Regex.IsMatch(checkpoint ?? "", CheckpointPattern)) return false;
            if (scene == LaMansionSceneId && checkpoint != StreetCheckpoint1 && checkpoint != StreetCheckpoint2 && checkpoint != StreetCheckpoint3) return false;
            if (scene == MansionArenaSceneId && checkpoint != MansionArenaCheckpointId) return false;
            if (maxHearts < 3 || maxHearts > 20 || healthQuarters < 0 || healthQuarters > MaximumHealth || heartPieces < 0 || heartPieces > 3) return false;
            if (gold < 0 || gold > 9999 || scrap < 0 || scrap > 999 || fruit < 0 || fruit > 3 || cells < 0 || cells > 3) return false;
            if (reloadLevel < 0 || reloadLevel > MaxUpgradeLevel || shieldLevel < 0 || shieldLevel > MaxUpgradeLevel || magazineLevel < 0 || magazineLevel > MaxUpgradeLevel || swiftLevel < 0 || swiftLevel > MaxUpgradeLevel || reachLevel < 0 || reachLevel > MaxUpgradeLevel) return false;
            if ((dash && !sword) || (gun && !dash) || (shield && !gun) || (doubleJump && !shield) || (completed && !shield) || ((fastReload || reloadLevel > 0) && !gun) || (magazineLevel > 0 && !gun) || ((reinforcedShield || shieldLevel > 0) && !shield) || (swiftLevel > 0 && !sword) || (reachLevel > 0 && !sword)) return false;
            if (equippedWeapon != "sword" && equippedWeapon != "gun" || equippedWeapon == "gun" && !gun) return false;
            if (assignedConsumable != "fruit" && assignedConsumable != "cell") return false;
            int maxAmmoAllowed = Math.Max(MaximumAmmo, BaseAmmo + magazineLevel);
            int maxShieldAllowed = Math.Max(MaximumShield, BaseShield + shieldLevel * ShieldPerLevel);
            if (ammunition < 0 || ammunition > maxAmmoAllowed || !Finite(reloadRemaining) || reloadRemaining < 0 || reloadRemaining > ReloadSecondsByLevel[0] || !Finite(shieldEnergy) || shieldEnergy < 0 || shieldEnergy > maxShieldAllowed) return false;
            if (!Finite(x) || !Finite(y) || !Finite(z) || Math.Abs(x) > 100000 || Math.Abs(y) > 100000 || Math.Abs(z) > 10000) return false;
            if (double.IsNaN(activeSeconds) || double.IsInfinity(activeSeconds) || activeSeconds < 0 || deaths < 0) return false;
            if (sierraLayout < 0 || double.IsNaN(sierraSeconds) || double.IsInfinity(sierraSeconds) || sierraSeconds < 0 || (sierraFinished && !dash)) return false;
            if (swampLayout < 0 || double.IsNaN(swampStarted) || double.IsInfinity(swampStarted) || swampStarted < 0 || double.IsNaN(swampSeconds) || double.IsInfinity(swampSeconds) || swampSeconds < 0 || (swampFinished && !shield)) return false;
            if(mineLayout<0||!Duration(mineStarted)||!Duration(mineSeconds)||!Duration(campaignSeconds)||(epilogueSeen&&!completed))return false;
            foreach (var list in new[] { collected, defeated, rescues, records, purchases })
            {
                if (list == null || list.Count > 10000 || new HashSet<string>(list).Count != list.Count) return false;
                foreach (var id in list) if (string.IsNullOrWhiteSpace(id) || id.Length > 160) return false;
            }
            if (records.Count > 6 || rescues.Count > 3) return false;
            reason = null; return true;
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Duration(double value)=>!double.IsNaN(value)&&!double.IsInfinity(value)&&value>=0;
    }

    [Serializable] public sealed class SaveRecord
    {
        public string id, savedUtc, kind, label, thumbnail;
        public long revision;
        public CampaignData data;
    }
    [Serializable] public sealed class CampaignArchive
    {
        public int schemaVersion = 4;
        public long revision;
        public List<SaveRecord> manual = new List<SaveRecord>();
        public List<SaveRecord> automatic = new List<SaveRecord>();
        public CampaignArchive Clone() => JsonUtility.FromJson<CampaignArchive>(JsonUtility.ToJson(this));
    }
}
