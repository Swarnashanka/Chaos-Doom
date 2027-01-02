using System.Globalization;
using System.Text.Json;
using ChaosDoom.Core.Abilities;
using ChaosDoom.Core.Content;
using ChaosDoom.Core.Modes;
using ChaosDoom.Core.Numerics;
using ChaosDoom.Core.Replication;
using ChaosDoom.Core.Simulation;

// Headless 4v4 TDM driven by the authoritative MatchSimulation.
// This is the same loop Unity/Fusion will drive: build inputs, tick at 30 Hz,
// read state back out.
// Run: dotnet run --project tools/MatchSim
//      dotnet run --project tools/MatchSim -- --count 100

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string root = FindRepositoryRoot();
string dataDir = Path.Combine(root, "game", "Assets", "_Project", "Data");
var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

HeroCatalogData heroCatalog = Read<HeroCatalogData>(Path.Combine(dataDir, "heroes.json"), options);
WeaponCatalogData weaponCatalog = Read<WeaponCatalogData>(Path.Combine(dataDir, "weapons.json"), options);
AbilityCatalogData abilityCatalog = Read<AbilityCatalogData>(Path.Combine(dataDir, "abilities.json"), options);

string[] starters = { "Rook", "Kestrel", "Wisp", "Lumen" };
string[] alternates = { "Magmara", "Volt", "Shade", "Oasis" };

int count = ReadIntArg("--count", 1);
int firstSeed = ReadIntArg("--seed", 20261208);
BotDifficulty difficulty = ParseDifficulty(ReadStringArg("--difficulty"));
bool verbose = count == 1;

bool mirror = HasFlag("--mirror") || (count > 1 && !HasFlag("--roster"));
string[] teamANames = starters;
string[] teamBNames = mirror ? starters : alternates;
if (HasFlag("--swap")) (teamANames, teamBNames) = (teamBNames, teamANames);

string? forcedHero = ReadStringArg("--hero");
if (forcedHero is not null)
{
    teamANames = new[] { forcedHero, forcedHero, forcedHero, forcedHero };
    teamBNames = teamANames;
}

if (HasFlag("--netcode"))
{
    RunNetcode(firstSeed);
    return;
}

if (count > 1)
{
    RunBatch(count, firstSeed, difficulty);
    return;
}

Console.WriteLine("CHAOS DOOM - headless match simulation (authoritative MatchSimulation)");
Console.WriteLine($"Map: Riftyard | Mode: Team Deathmatch | 4v4 | first to 30 | 6:00 limit | Bots: {difficulty}");
Console.WriteLine();

MatchReport report = RunMatch(firstSeed, echoKills: true, difficulty);
PrintSingle(report);
return;

MatchSimulation CreateMatch(int seed)
{
    var simulation = new MatchSimulation(
        seed: seed,
        scoreLimit: 30,
        durationSeconds: 360f,
        suddenDeathSeconds: 90f,
        hitConeDegrees: 2.5f,
        headshotChance: 0.10f);

    AddTeam(simulation, teamANames, TdmMatch.TeamA, spawnX: -18f);
    AddTeam(simulation, teamBNames, TdmMatch.TeamB, spawnX: 18f);
    return simulation;
}

MatchReport RunMatch(int seed, bool echoKills, BotDifficulty botDifficulty)
{
    MatchSimulation simulation = CreateMatch(seed);

    if (echoKills)
    {
        simulation.Killed += kill =>
        {
            string killer = kill.Environmental
                ? "A hazard"
                : simulation.Find(kill.KillerId)?.Name ?? $"#{kill.KillerId}";
            string victim = simulation.Find(kill.VictimId)?.Name ?? $"#{kill.VictimId}";
            Console.WriteLine(
                $"[{FormatClock(simulation.ElapsedSeconds),5}] {killer,-8} eliminated {victim,-8} | " +
                $"A {simulation.Match.TeamAScore,2}-{simulation.Match.TeamBScore,-2} B");
        };
    }

    const int safetyTicks = (int)((370f) * MatchSimulation.TickRate);
    while (!simulation.IsOver && simulation.TickCount < safetyTicks)
    {
        var inputs = new InputCommand[simulation.Combatants.Count];
        for (int i = 0; i < simulation.Combatants.Count; i++)
        {
            inputs[i] = SimpleBot.Decide(simulation, simulation.Combatants[i], simulation.TickCount, botDifficulty);
        }

        simulation.Tick(inputs);
    }

    return new MatchReport(simulation);
}

void RunNetcode(int seed)
{
    MatchSimulation simulation = CreateMatch(seed);
    var recorder = new MatchRecorder(simulation);
    MatchSnapshot previous = SnapshotCapture.From(simulation);
    int keyframeBytes = SnapshotCodec.Encode(previous).Length;
    var deltaSizes = new List<int>();
    int peakDelta = 0;

    // Measure the actual reliable-data stream at 20 Hz: 2-byte protocol header,
    // a keyframe every 60 packets, and deltas against each client's baseline.
    var broadcaster = new SnapshotBroadcaster { KeyframeInterval = 60 };
    broadcaster.AddPlayer(1);
    var receiver = new SnapshotReceiver();
    var keyframeSizes = new List<int>();
    var networkDeltaSizes = new List<int>();
    float sendAccumulator = 0f;
    int lastSentTick = -1;
    const float snapshotInterval = 1f / 20f;

    const int safetyTicks = (int)(370f * MatchSimulation.TickRate);
    while (!simulation.IsOver && simulation.TickCount < safetyTicks)
    {
        var inputs = new InputCommand[simulation.Combatants.Count];
        for (int i = 0; i < simulation.Combatants.Count; i++)
        {
            inputs[i] = SimpleBot.Decide(simulation, simulation.Combatants[i], simulation.TickCount);
        }

        recorder.Tick(inputs);

        MatchSnapshot current = SnapshotCapture.From(simulation);
        int deltaBytes = SnapshotDelta.Encode(SnapshotDelta.Compute(previous, current)).Length;
        deltaSizes.Add(deltaBytes);
        peakDelta = Math.Max(peakDelta, deltaBytes);
        previous = current;

        sendAccumulator += MatchSimulation.TickSeconds;
        if (sendAccumulator < snapshotInterval) continue;

        sendAccumulator -= snapshotInterval;
        byte[] packet = broadcaster.Build(1, current);
        lastSentTick = current.Tick;
        MatchMessageKind kind = MatchProtocol.ReadKind(packet);
        if (kind == MatchMessageKind.Keyframe) keyframeSizes.Add(packet.Length);
        else networkDeltaSizes.Add(packet.Length);

        if (receiver.Apply(packet) != SnapshotApplyResult.Applied)
        {
            Console.WriteLine($"[netcode] receiver rejected packet at tick {current.Tick}");
        }
    }

    byte[] encodedLog = recorder.Log.Encode();
    InputLog decodedLog = InputLog.Decode(encodedLog);
    MatchSimulation replay = CreateMatch(seed);
    uint replayedHash = ReplayRunner.Run(replay, decodedLog);

    List<int> sorted = deltaSizes.OrderBy(v => v).ToList();
    int median = sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
    int p95Index = sorted.Count == 0 ? 0 : Math.Clamp((int)Math.Ceiling(sorted.Count * 0.95) - 1, 0, sorted.Count - 1);
    int p95 = sorted.Count == 0 ? 0 : sorted[p95Index];
    double average = sorted.Count == 0 ? 0d : sorted.Average();

    List<int> sortedNetwork = networkDeltaSizes.OrderBy(v => v).ToList();
    int networkMedian = sortedNetwork.Count == 0 ? 0 : sortedNetwork[sortedNetwork.Count / 2];
    int networkP95Index = sortedNetwork.Count == 0
        ? 0
        : Math.Clamp((int)Math.Ceiling(sortedNetwork.Count * 0.95) - 1, 0, sortedNetwork.Count - 1);
    int networkP95 = sortedNetwork.Count == 0 ? 0 : sortedNetwork[networkP95Index];
    int networkPeak = sortedNetwork.Count == 0 ? 0 : sortedNetwork[^1];
    double networkAverage = sortedNetwork.Count == 0 ? 0d : sortedNetwork.Average();
    double keyframeAverage = keyframeSizes.Count == 0 ? 0d : keyframeSizes.Average();
    double bytesPerSecond = broadcaster.BytesSent / Math.Max(simulation.ElapsedSeconds, 1f);
    double kilobitsPerSecond = bytesPerSecond * 8d / 1000d;

    Console.WriteLine("CHAOS DOOM - snapshot / replay verification");
    Console.WriteLine("Map: Riftyard | Mode: Team Deathmatch | 4v4 | first to 30 | 6:00 limit");
    Console.WriteLine();
    Console.WriteLine($"Ticks simulated    : {simulation.TickCount:N0} ({simulation.ElapsedSeconds:0.0} s)");
    Console.WriteLine($"Keyframe snapshot  : {keyframeBytes} bytes ({simulation.Combatants.Count} combatants)");
    Console.WriteLine($"Delta snapshot     : avg {average:0.0} B, median {median} B, p95 {p95} B, peak {peakDelta} B");
    Console.WriteLine($"Network packets    : {broadcaster.KeyframesSent + broadcaster.DeltasSent:N0} at 20 Hz, one client");
    Console.WriteLine($"  keyframe         : {keyframeAverage:0} B avg over {keyframeSizes.Count} packets");
    Console.WriteLine($"  delta            : avg {networkAverage:0.0} B, median {networkMedian} B, p95 {networkP95} B, peak {networkPeak} B");
    Console.WriteLine($"  bandwidth        : {bytesPerSecond:0} B/s ({kilobitsPerSecond:0.0} kbit/s) per client");
    Console.WriteLine($"  receiver         : {receiver.KeyframesApplied} keyframes, {receiver.DeltasApplied} deltas, {receiver.RejectedPackets} rejected");
    Console.WriteLine($"  reassembly       : tick {(receiver.Current?.Tick ?? -1):N0} / last sent {lastSentTick:N0} - {(receiver.Current?.Tick == lastSentTick ? "MATCH" : "DIVERGED")}");
    Console.WriteLine($"Input log          : {encodedLog.Length:N0} bytes for {decodedLog.Frames.Count:N0} ticks");
    Console.WriteLine(
        $"Replay hash        : 0x{replayedHash:X8} (live 0x{simulation.StateHash():X8}) - " +
        (replayedHash == simulation.StateHash() ? "MATCH" : "DIVERGED"));
    Console.WriteLine();
    Console.WriteLine("Keyframes are sent on join/resync; deltas are the per-packet replication cost.");
}

void RunBatch(int matches, int seed, BotDifficulty botDifficulty)
{
    var reports = new List<MatchReport>(matches);
    for (int i = 0; i < matches; i++) reports.Add(RunMatch(seed + i, echoKills: false, botDifficulty));

    var durations = reports.Select(r => r.DurationSeconds).OrderBy(d => d).ToList();
    int teamAWins = reports.Count(r => r.Winner == TdmMatch.TeamA);
    int teamBWins = reports.Count(r => r.Winner == TdmMatch.TeamB);
    int draws = reports.Count(r => r.Winner is null);
    int close = reports.Count(r => Math.Abs(r.TeamAScore - r.TeamBScore) <= 5);
    int timeLimit = reports.Count(r => !r.ScoreLimitReached);

    Console.WriteLine($"CHAOS DOOM - {matches} simulated TDM matches on the authoritative sim (seeds {seed}-{seed + matches - 1})");
    Console.WriteLine($"Map: Riftyard | Mode: Team Deathmatch | 4v4 | first to 30 | 6:00 limit | Bots: {botDifficulty}");
    Console.WriteLine();
    Console.WriteLine($"Average duration  : {durations.Average():0.0} s ({FormatClock(durations.Average())})");
    Console.WriteLine($"Median duration   : {durations[durations.Count / 2]:0.0} s ({FormatClock(durations[durations.Count / 2])})");
    Console.WriteLine($"Shortest / longest: {durations[0]:0.0} s / {durations[^1]:0.0} s");
    Console.WriteLine($"Close matches (<=5): {Percent(close, matches)}");
    Console.WriteLine($"Hit 6:00 limit    : {Percent(timeLimit, matches)}");
    Console.WriteLine($"Team A / B / draw : {Percent(teamAWins, matches)} / {Percent(teamBWins, matches)} / {Percent(draws, matches)}");
    Console.WriteLine();
    Console.WriteLine("Design target: 6:00 ceiling, close matches 60-70%, no large side bias.");
}

void PrintSingle(MatchReport report)
{
    MatchSimulation simulation = report.Simulation;

    Console.WriteLine();
    Console.WriteLine($"RESULT: {report.ResultText}");
    Console.WriteLine();
    Console.WriteLine("Scoreboard");
    Console.WriteLine("Team  Hero      Role       K   D   A   DMG");
    Console.WriteLine("----  --------  ---------  --  --  --  -----");
    foreach (CombatantState player in simulation.Combatants
                 .OrderByDescending(c => c.Kills)
                 .ThenBy(c => c.Deaths))
    {
        string team = player.Team == TdmMatch.TeamA ? "A" : "B";
        Console.WriteLine(
            $"{team,-4}  {player.Name,-8}  {player.Role,-9}  {player.Kills,2}  {player.Deaths,2}  {player.Assists,2}  {player.DamageDealt,5:0}");
    }

    Console.WriteLine();
    Console.WriteLine(
        $"Simulated {simulation.ElapsedSeconds:0.0} s at 30 Hz ({simulation.TickCount:N0} ticks). " +
        $"State hash: 0x{simulation.StateHash():X8}");
}

void AddTeam(MatchSimulation simulation, string[] names, int team, float spawnX)
{
    for (int i = 0; i < names.Length; i++)
    {
        HeroEntryData hero = heroCatalog.FindByName(names[i])
                             ?? throw new InvalidOperationException($"Hero '{names[i]}' not found in catalog");

        var spawn = new Vec3(spawnX, 0f, (i - 1.5f) * 6f);
        simulation.AddCombatant(HeroLoadoutFactory.CreateCombatant(
            hero,
            id: team * 100 + i,
            team: team,
            spawnPoint: spawn,
            weapons: weaponCatalog,
            abilities: abilityCatalog,
            rosterIndex: i));
    }
}

static T Read<T>(string path, JsonSerializerOptions options)
{
    if (!File.Exists(path)) throw new FileNotFoundException($"Missing catalog: {path}", path);
    return JsonSerializer.Deserialize<T>(File.ReadAllText(path), options)
           ?? throw new InvalidOperationException($"Could not parse {path}");
}

static string Percent(int value, int total) =>
    total == 0 ? "0.0%" : $"{(100.0 * value / total):0.0}% ({value}/{total})";

static string FormatClock(double seconds)
{
    int total = (int)Math.Round(seconds);
    return $"{total / 60}:{total % 60:00}";
}

static BotDifficulty ParseDifficulty(string? value)
{
    if (string.IsNullOrWhiteSpace(value)) return BotDifficulty.Normal;
    return value.Trim().ToLowerInvariant() switch
    {
        "easy" or "recruit" => BotDifficulty.Easy,
        "hard" or "veteran" => BotDifficulty.Hard,
        "normal" or "standard" => BotDifficulty.Normal,
        _ => throw new InvalidOperationException($"Unknown --difficulty value '{value}' (use easy, normal or hard).")
    };
}

static bool HasFlag(string name) =>
    Environment.GetCommandLineArgs().Any(arg => arg == name);

static string? ReadStringArg(string name)
{
    string[] args = Environment.GetCommandLineArgs();
    for (int i = 0; i < args.Length - 1; i++)
    {
        if (args[i] == name) return args[i + 1];
    }

    return null;
}

static int ReadIntArg(string name, int fallback)
{
    string[] args = Environment.GetCommandLineArgs();
    for (int i = 0; i < args.Length - 1; i++)
    {
        if (args[i] == name && int.TryParse(args[i + 1], out int value)) return value;
    }

    return fallback;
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

    throw new InvalidOperationException("Could not find the repository root.");
}

internal sealed class MatchReport
{
    public MatchSimulation Simulation { get; }
    public float DurationSeconds => Simulation.ElapsedSeconds;
    public int TeamAScore => Simulation.Match.TeamAScore;
    public int TeamBScore => Simulation.Match.TeamBScore;
    public int? Winner => Simulation.Match.WinningTeam;
    public bool ScoreLimitReached => TeamAScore >= 30 || TeamBScore >= 30;

    public MatchReport(MatchSimulation simulation) => Simulation = simulation;

    public string ResultText
    {
        get
        {
            if (!Simulation.Match.IsOver) return $"Match did not finish ({TeamAScore}-{TeamBScore})";

            string winner = Winner switch
            {
                TdmMatch.TeamA => "Team A",
                TdmMatch.TeamB => "Team B",
                _ => "Draw"
            };
            return $"{winner} wins {TeamAScore}-{TeamBScore} in {FormatClock(DurationSeconds)}";
        }
    }

    private static string FormatClock(double seconds)
    {
        int total = (int)Math.Round(seconds);
        return $"{total / 60}:{total % 60:00}";
    }
}
