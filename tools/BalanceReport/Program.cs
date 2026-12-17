using System.Globalization;
using System.Text;
using System.Text.Json;
using ChaosDoom.Core.Combat;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Progression;

// Generates docs/generated/BalanceReport.md from the shipping content catalogs.
// Run: dotnet run --project tools/BalanceReport

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

string root = FindRepositoryRoot();
string dataDir = Path.Combine(root, "game", "Assets", "_Project", "Data");
string outputDir = Path.Combine(root, "docs", "generated");
Directory.CreateDirectory(outputDir);

var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
var heroes = Read<HeroCatalog>(Path.Combine(dataDir, "heroes.json"), options).Heroes;
var weapons = Read<WeaponCatalog>(Path.Combine(dataDir, "weapons.json"), options).Weapons;
var ranks = Read<RankCatalog>(Path.Combine(dataDir, "ranks.json"), options).Tiers;
var abilities = Read<AbilityCatalogData>(Path.Combine(dataDir, "abilities.json"), options).Abilities;

var md = new StringBuilder();
md.AppendLine("# Balance Report (generated)");
md.AppendLine();
md.AppendLine("> Generated from `game/Assets/_Project/Data/*.json` by `tools/BalanceReport`.");
md.AppendLine("> Do not edit by hand. Re-run after any balance change: `dotnet run --project tools/BalanceReport`.");
md.AppendLine();

md.AppendLine("## 1. Hero Stats");
md.AppendLine();
md.AppendLine("| Hero | Role | HP | Speed (m/s) | Difficulty | Effective HP vs 200 dmg* |");
md.AppendLine("|---|---|---:|---:|---:|---:|");
foreach (var hero in heroes)
{
    double effectiveHp = hero.Health / 200.0;
    md.AppendLine($"| {hero.Name} | {hero.Role} | {hero.Health:0} | {hero.Speed:0.0} | {hero.Difficulty} | {effectiveHp:0.00}× |");
}

md.AppendLine();
md.AppendLine("## 2. Role Summary");
md.AppendLine();
md.AppendLine("| Role | Count | Avg HP | Avg Speed | HP Range |");
md.AppendLine("|---|---:|---:|---:|---|");
foreach (var group in heroes.GroupBy(h => h.Role).OrderBy(g => g.Key))
{
    md.AppendLine($"| {group.Key} | {group.Count()} | {group.Average(h => h.Health):0.0} | {group.Average(h => h.Speed):0.00} | {group.Min(h => h.Health):0}–{group.Max(h => h.Health):0} |");
}

md.AppendLine();
md.AppendLine("## 3. Weapon TTK vs 200 HP");
md.AppendLine();
md.AppendLine("TTK assumes every pellet hits, no reload, and no damage falloff. Headshot TTK applies the weapon's headshot multiplier. The design target for most primaries is 0.6–1.4 s; slower weapons trade TTK for range, suppression, or burst.");
md.AppendLine();
md.AppendLine("### 3.1 Direct-fire weapons");
md.AppendLine();
md.AppendLine("| Weapon | Category | Damage/Shot | RPM | Body TTK | Headshot TTK | Range (opt/max) |");
md.AppendLine("|---|---|---:|---:|---:|---:|---|");
foreach (var weapon in weapons.Where(w => w.Category != "Explosive"))
{
    float damagePerShot = weapon.Damage * weapon.Pellets;
    md.AppendLine($"| {weapon.Name} | {weapon.Category} | {damagePerShot:0.#} | {weapon.Rpm:0} | {FormatTtk(200f, damagePerShot, weapon.Rpm)} | {FormatTtk(200f, damagePerShot * weapon.HeadshotMultiplier, weapon.Rpm)} | {weapon.RangeOptimal:0}/{weapon.RangeMax:0} m |");
}

md.AppendLine();
md.AppendLine("### 3.2 Explosive weapons");
md.AppendLine();
md.AppendLine("Burst TTK assumes one direct hit plus full splash and excludes projectile travel time. Real TTK depends on range, arc, and whether the target is in the blast.");
md.AppendLine();
md.AppendLine("| Weapon | Direct | Splash | Burst | RPM | Burst TTK | Radius |");
md.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
foreach (var weapon in weapons.Where(w => w.Category == "Explosive"))
{
    float burst = weapon.Damage + weapon.SplashDamage + weapon.ImpactBonus;
    md.AppendLine($"| {weapon.Name} | {weapon.Damage:0} | {weapon.SplashDamage:0} | {burst:0} | {weapon.Rpm:0} | {FormatTtk(200f, burst, weapon.Rpm)} | {weapon.SplashRadius:0.#} m |");
}

md.AppendLine();
md.AppendLine("## 4. Account Progression");
md.AppendLine();
md.AppendLine("| Level | XP to next | Cumulative XP |");
md.AppendLine("|---:|---:|---:|");
foreach (int level in new[] { 1, 10, 25, 50, 75, 99, 100 })
{
    int next = AccountProgression.XpToNext(level);
    long cumulative = AccountProgression.TotalXpToReach(level);
    md.AppendLine($"| {level} | {next:N0} | {cumulative:N0} |");
}

md.AppendLine();
md.AppendLine($"- Total XP to level 100: **{AccountProgression.TotalXpToReach(100):N0}**");
md.AppendLine($"- Hero mastery XP to 20: **{MasteryProgression.HeroTotalToMax():N0}**");
md.AppendLine($"- Weapon mastery XP to 20: **{MasteryProgression.WeaponTotalToMax():N0}**");
md.AppendLine($"- Chaos Pass total XP: **{ChaosPass.TotalXp:N0}** ({ChaosPass.TierCount} tiers × {ChaosPass.XpPerTier:N0})");

md.AppendLine();
md.AppendLine("## 5. Ranked Tiers");
md.AppendLine();
md.AppendLine("| Tier | MMR Range | Divisions |");
md.AppendLine("|---|---|---:|");
foreach (var rank in ranks)
{
    string range = rank.MaxMmrExclusive is null
        ? $"{rank.MinMmr:N0}+"
        : $"{rank.MinMmr:N0}–{rank.MaxMmrExclusive.Value - 1:N0}";
    md.AppendLine($"| {rank.Name} | {range} | {rank.Divisions} |");
}

md.AppendLine();
md.AppendLine("## 6. Capacity Model (1M registered)");
md.AppendLine();
const int peakCcu = 6_000;
const int playersPerMatch = 8;
const double headroom = 1.30;
const double bandwidthKbPerClient = 25.0;
int concurrentMatches = peakCcu / playersPerMatch;
double servers = Math.Ceiling(concurrentMatches * headroom);
double bandwidthMbPerSecond = concurrentMatches * playersPerMatch * bandwidthKbPerClient / 1024.0;
double bandwidthWithHeadroom = bandwidthMbPerSecond * headroom;
md.AppendLine($"- Peak CCU: **{peakCcu:N0}**");
md.AppendLine($"- Concurrent 8-player matches: **{concurrentMatches:N0}**");
md.AppendLine($"- Servers at 30% headroom: **{servers:N0}**");
md.AppendLine($"- Match egress: **{bandwidthMbPerSecond:N1} MB/s** ({bandwidthWithHeadroom:N1} MB/s with headroom)");
md.AppendLine($"- At 30k DAU this is a 20% peak ratio; queue supply should be modeled per region.");
md.AppendLine();

md.AppendLine("## 7. Ability Kits");
md.AppendLine();
int exactCount = abilities.Count(a => a.RuntimeReady);
int approximateCount = abilities.Count - exactCount;
double averageUltimateCost = abilities.Where(a => a.Slot == "Ultimate").Average(a => a.UltimateCost);
md.AppendLine($"- Entries: **{abilities.Count}** ({heroes.Count} heroes × 3 slots)");
md.AppendLine($"- Runtime-exact: **{exactCount}**; documented approximations: **{approximateCount}**");
md.AppendLine($"- Average ultimate cost: **{averageUltimateCost:0}** charge");
md.AppendLine();
md.AppendLine("| Hero | Ability 1 | Ability 2 | Ultimate | Ult cost | Fidelity |");
md.AppendLine("|---|---|---|---|---:|---|");
foreach (var hero in heroes)
{
    var kit = abilities.Where(a => a.HeroId == hero.Id).ToList();
    string a1 = kit.FirstOrDefault(a => a.Slot == "Ability1")?.Name ?? "—";
    string a2 = kit.FirstOrDefault(a => a.Slot == "Ability2")?.Name ?? "—";
    var ultimate = kit.FirstOrDefault(a => a.Slot == "Ultimate");
    string ult = ultimate?.Name ?? "—";
    string cost = ultimate is null ? "—" : ultimate.UltimateCost.ToString("0", CultureInfo.InvariantCulture);
    int ready = kit.Count(a => a.RuntimeReady);
    string fidelity = ready == kit.Count ? "exact" : $"{ready}/{kit.Count} exact";
    md.AppendLine($"| {hero.Name} | {a1} | {a2} | {ult} | {cost} | {fidelity} |");
}

md.AppendLine();
md.AppendLine("*\"Documented approximation\" means the ability uses the current effect primitives (damage, heal, shield, dash, knockback, cleanse, status, fuel, ultimate charge) and names the missing system in `notes`. It is playable and server-validated, but not yet fully faithful to the hero design.*");
md.AppendLine();
md.AppendLine("*\"Effective HP vs 200 dmg\" is a readability metric only: how many 200-damage bursts a hero survives. It is not used in the damage pipeline.");

string outputPath = Path.Combine(outputDir, "BalanceReport.md");
File.WriteAllText(outputPath, md.ToString());
Console.WriteLine($"Wrote {outputPath}");
Console.WriteLine($"Heroes: {heroes.Count}, weapons: {weapons.Count}, abilities: {abilities.Count}, ranks: {ranks.Count}");

static T Read<T>(string path, JsonSerializerOptions options)
{
    if (!File.Exists(path)) throw new FileNotFoundException($"Missing catalog: {path}", path);
    return JsonSerializer.Deserialize<T>(File.ReadAllText(path), options)
           ?? throw new InvalidOperationException($"Could not parse {path}");
}

static string FormatTtk(float hitPoints, float damagePerShot, float roundsPerMinute)
{
    int shots = CombatMath.ShotsToKill(hitPoints, damagePerShot);
    if (shots == 0) return "0 s";
    if (shots == 1) return "1 shot";
    if (roundsPerMinute <= 0f) return "∞";

    float ttk = CombatMath.TimeToKill(hitPoints, damagePerShot, roundsPerMinute);
    return ttk.ToString("0.00", CultureInfo.InvariantCulture) + " s";
}

static string FindRepositoryRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "ChaosDoom.sln")) ||
            File.Exists(Path.Combine(directory.FullName, "ChaosDoom.slnx")))
        {
            return directory.FullName;
        }

        directory = directory.Parent;
    }

    throw new InvalidOperationException("Could not find ChaosDoom.sln. Run from inside the repository.");
}

internal sealed class HeroCatalog
{
    public List<HeroDto> Heroes { get; set; } = new();
}

internal sealed class HeroDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public float Health { get; set; }
    public float Speed { get; set; }
    public int Difficulty { get; set; }
}

internal sealed class WeaponCatalog
{
    public List<WeaponDto> Weapons { get; set; } = new();
}

internal sealed class WeaponDto
{
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public float Damage { get; set; }
    public int Pellets { get; set; }
    public float HeadshotMultiplier { get; set; }
    public float Rpm { get; set; }
    public float RangeOptimal { get; set; }
    public float RangeMax { get; set; }
    public float SplashDamage { get; set; }
    public float ImpactBonus { get; set; }
    public float SplashRadius { get; set; }
}

internal sealed class RankCatalog
{
    public List<RankDto> Tiers { get; set; } = new();
}

internal sealed class RankDto
{
    public string Name { get; set; } = string.Empty;
    public int MinMmr { get; set; }
    public int? MaxMmrExclusive { get; set; }
    public int Divisions { get; set; }
}
