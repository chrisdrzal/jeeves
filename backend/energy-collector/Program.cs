using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

// Jeeves Energy Collector — one run = at most one actual meter sample.
// No simulated or fabricated readings are ever inserted.

const string defaultDatabase = "/home/drizzzle/jeeves-data/energy/jeeves_energy.db";
var databasePath = Environment.GetEnvironmentVariable("JEEVES_ENERGY_DATABASE_PATH") ?? defaultDatabase;
var mode = args.Length == 0 ? "--once" : args[0];

try
{
    switch (mode)
    {
        case "--check-db":
            CheckExistingDatabase(databasePath);
            return 0;
        case "--test-connection":
            await TestHomeAssistantAsync();
            return 0;
        case "--once":
            await CollectOnceAsync(databasePath);
            return 0;
        default:
            Console.Error.WriteLine("Usage: dotnet run -- [--check-db | --test-connection | --once]");
            return 2;
    }
}
catch (Exception exception)
{
    Console.Error.WriteLine($"{DateTimeOffset.UtcNow:O} ERROR: {exception.Message}");
    return 1;
}

static void CheckExistingDatabase(string databasePath)
{
    using var connection = OpenExistingDatabase(databasePath, SqliteOpenMode.ReadOnly);
    using var command = connection.CreateCommand();
    command.CommandText = "PRAGMA table_info(energy_samples);";

    var actualColumns = new HashSet<string>(StringComparer.Ordinal);
    using (var reader = command.ExecuteReader())
    {
        while (reader.Read())
        {
            actualColumns.Add(reader.GetString(1));
        }
    }

    var requiredColumns = new[]
    {
        "id", "sampled_at_utc", "meter_id", "power_watts",
        "total_import_kilowatt_hours", "total_export_kilowatt_hours", "source"
    };
    var missing = requiredColumns.Where(column => !actualColumns.Contains(column)).ToArray();
    if (missing.Length > 0)
    {
        throw new InvalidOperationException($"Missing database columns: {string.Join(", ", missing)}");
    }

    using var countCommand = connection.CreateCommand();
    countCommand.CommandText = "SELECT COUNT(*) FROM energy_samples;";
    var count = Convert.ToInt64(countCommand.ExecuteScalar(), CultureInfo.InvariantCulture);
    Console.WriteLine($"Database OK: {databasePath} — {count} existing energy samples.");
}

static SqliteConnection OpenExistingDatabase(string databasePath, SqliteOpenMode mode)
{
    if (!File.Exists(databasePath))
    {
        throw new FileNotFoundException("Energy database not found. Create it with the existing SQLite schema first.", databasePath);
    }
    var connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        Mode = mode,
        DefaultTimeout = 10
    };
    var connection = new SqliteConnection(connectionString.ConnectionString);
    connection.Open();
    return connection;
}

static async Task TestHomeAssistantAsync()
{
    using var client = CreateHomeAssistantClient();
    using var response = await client.GetAsync("api/");
    response.EnsureSuccessStatusCode();
    Console.WriteLine("Home Assistant API authentication OK. Meter authorization is a separate step.");
}

static async Task CollectOnceAsync(string databasePath)
{
    CheckExistingDatabase(databasePath);

    var importEntityId = Environment.GetEnvironmentVariable("JEEVES_ENERGY_IMPORT_ENTITY_ID");
    if (string.IsNullOrWhiteSpace(importEntityId))
    {
        Console.WriteLine("Collector ready; no sample recorded. Set JEEVES_ENERGY_IMPORT_ENTITY_ID after the Xcel meter becomes available.");
        return;
    }

    // A cumulative import counter is required for reliable interval energy accounting.
    using var client = CreateHomeAssistantClient();
    var totalImport = await ReadSensorAsync(client, importEntityId, SensorKind.Energy);
    if (totalImport is null)
    {
        Console.WriteLine("No sample recorded: cumulative import sensor is unavailable or unknown.");
        return;
    }

    var powerEntityId = Environment.GetEnvironmentVariable("JEEVES_ENERGY_POWER_ENTITY_ID");
    var exportEntityId = Environment.GetEnvironmentVariable("JEEVES_ENERGY_EXPORT_ENTITY_ID");
    var powerWatts = string.IsNullOrWhiteSpace(powerEntityId)
        ? null : await ReadSensorAsync(client, powerEntityId, SensorKind.Power);
    var totalExport = string.IsNullOrWhiteSpace(exportEntityId)
        ? null : await ReadSensorAsync(client, exportEntityId, SensorKind.Energy);
    var meterId = Environment.GetEnvironmentVariable("JEEVES_ENERGY_METER_ID") ?? "xcel_main";
    var sampledAtUtc = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    using var connection = OpenExistingDatabase(databasePath, SqliteOpenMode.ReadWrite);
    using var command = connection.CreateCommand();
    command.CommandText = """
        INSERT INTO energy_samples (
            sampled_at_utc, meter_id, power_watts,
            total_import_kilowatt_hours, total_export_kilowatt_hours, source
        ) VALUES (
            $sampled_at_utc, $meter_id, $power_watts,
            $total_import_kilowatt_hours, $total_export_kilowatt_hours, 'home_assistant'
        );
        """;
    command.Parameters.AddWithValue("$sampled_at_utc", sampledAtUtc);
    command.Parameters.AddWithValue("$meter_id", meterId);
    command.Parameters.AddWithValue("$power_watts", (object?)powerWatts ?? DBNull.Value);
    command.Parameters.AddWithValue("$total_import_kilowatt_hours", totalImport.Value);
    command.Parameters.AddWithValue("$total_export_kilowatt_hours", (object?)totalExport ?? DBNull.Value);
    await command.ExecuteNonQueryAsync();

    Console.WriteLine($"Saved {sampledAtUtc}: import={totalImport.Value:F3} kWh, power={(powerWatts.HasValue ? powerWatts.Value.ToString("F0", CultureInfo.InvariantCulture) : "n/a")} watts.");
}

static HttpClient CreateHomeAssistantClient()
{
    var url = Environment.GetEnvironmentVariable("JEEVES_HOME_ASSISTANT_URL") ?? "http://127.0.0.1:8123/";
    var token = Environment.GetEnvironmentVariable("JEEVES_HOME_ASSISTANT_TOKEN");
    if (string.IsNullOrWhiteSpace(token))
        throw new InvalidOperationException("Set JEEVES_HOME_ASSISTANT_TOKEN in the private collector.env file first.");

    var client = new HttpClient { BaseAddress = new Uri(url.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(20) };
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    return client;
}

static async Task<double?> ReadSensorAsync(HttpClient client, string entityId, SensorKind kind)
{
    if (!Regex.IsMatch(entityId, @"^sensor\.[a-z0-9_]+$", RegexOptions.CultureInvariant))
        throw new InvalidOperationException($"Invalid sensor entity ID: {entityId}");

    using var response = await client.GetAsync("api/states/" + entityId);
    if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        throw new InvalidOperationException($"Sensor {entityId} not found in Home Assistant. Check the entity ID.");
    response.EnsureSuccessStatusCode();

    using var json = await response.Content.ReadFromJsonAsync<JsonDocument>();
    if (json is null)
        throw new InvalidOperationException($"Home Assistant returned no JSON for {entityId}.");
    var root = json.RootElement;
    var valueText = root.GetProperty("state").GetString();
    if (string.IsNullOrWhiteSpace(valueText) || valueText is "unknown" or "unavailable")
        return null;
    if (!double.TryParse(valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out var rawValue)
        || !double.IsFinite(rawValue))
        throw new InvalidOperationException($"Unexpected numeric state for {entityId}: {valueText}");

    var attributes = root.GetProperty("attributes");
    var unit = attributes.TryGetProperty("unit_of_measurement", out var unitElement)
        ? unitElement.GetString() : null;

    return (kind, unit) switch
    {
        (SensorKind.Power, "W") => rawValue,
        (SensorKind.Power, "kW") => rawValue * 1000,
        (SensorKind.Energy, "Wh") => rawValue / 1000,
        (SensorKind.Energy, "kWh") => rawValue,
        (SensorKind.Energy, "MWh") => rawValue * 1000,
        _ => throw new InvalidOperationException($"Unsupported unit for {entityId}: '{unit ?? "missing"}'. Expected W/kW or Wh/kWh/MWh.")
    };
}

enum SensorKind { Power, Energy }
