using AdaptiveDashboard.Backend.Security;
using Microsoft.Extensions.Configuration;

namespace AdaptiveDashboard.Tests;

/// <summary>
/// Phase 4.2 — Batch SEC-13: Database Configuration Security.
/// Pure unit tests (no database connection) covering:
///   1. Missing connection string -> fail-fast.
///   2. Valid connection string -> resolves successfully.
///   3. Existing OS env var -> never overwritten by .env.
///   4. Missing env var -> filled from .env in Development.
///   5. Production -> .env never auto-loaded.
///   6. No secret values in exception messages.
///   7. Isolated test-database guard still in effect.
///   8. No fallback to the live database.
/// </summary>
public class Phase42Sec13DatabaseConfigTests : IDisposable
{
    private const string SentinelPassword = "SuperSentinel_Pwd_SEC13_99!";
    private const string SentinelHost = "sentinel-host-13";
    private const string SentinelUser = "sentinel_user_13";
    private const string SentinelDb = "sentinel_db_13";

    private readonly List<(string Key, string? Prev)> _savedEnv = new();
    private readonly string _tempDir;

    public Phase42Sec13DatabaseConfigTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "sec13-dotenv-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        foreach (var (key, prev) in _savedEnv)
        {
            Environment.SetEnvironmentVariable(key, prev);
        }
        try { Directory.Delete(_tempDir, recursive: true); } catch { /* temp cleanup best-effort */ }
    }

    private void SaveEnv(string key) => _savedEnv.Add((key, Environment.GetEnvironmentVariable(key)));
    private static void UnsetEnv(string key) => Environment.SetEnvironmentVariable(key, null);
    private void WriteDotEnvFile(string content) => File.WriteAllText(Path.Combine(_tempDir, ".env"), content);

    private static IConfiguration EmptyConfig() => new ConfigurationBuilder().Build();

    // -------------------------------------------------------------------------
    // 1 & 8: Missing connection string -> fail-fast; no fallback to live DB.
    // -------------------------------------------------------------------------
    [Fact]
    public void Resolver_MissingConnectionString_FailsFast_WithNoFallbackToLiveDatabase()
    {
        SaveEnv(DatabaseConnectionStringResolver.ConnectionStringEnvVar);
        UnsetEnv(DatabaseConnectionStringResolver.ConnectionStringEnvVar);

        var ex = Assert.Throws<InvalidOperationException>(
            () => DatabaseConnectionStringResolver.Resolve(EmptyConfig(), "Development"));

        // Fail-fast guidance mentions the required variable, and never a default/live database.
        Assert.Contains(DatabaseConnectionStringResolver.ConnectionStringEnvVar, ex.Message);
        Assert.DoesNotContain("adaptive_dashboard_db", ex.Message);
        Assert.DoesNotContain("localhost", ex.Message);
        Assert.DoesNotContain("ChangeMe", ex.Message);
        Assert.DoesNotContain("Password=", ex.Message);

        // Blank DefaultConnection (appsettings parity) is also treated as missing.
        var blankCfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = "" })
            .Build();
        Assert.Throws<InvalidOperationException>(
            () => DatabaseConnectionStringResolver.Resolve(blankCfg, "Development"));
    }

    // -------------------------------------------------------------------------
    // 2: Valid connection string -> resolves successfully (env var and config).
    // -------------------------------------------------------------------------
    [Fact]
    public void Resolver_ValidConnectionString_FromEnvVar_ResolvesSuccessfully()
    {
        SaveEnv(DatabaseConnectionStringResolver.ConnectionStringEnvVar);
        var valid = $"Host=127.0.0.1;Port=5443;Database=adaptive_dashboard_test_isolated;Username={SentinelUser};Password={SentinelPassword}";
        Environment.SetEnvironmentVariable(DatabaseConnectionStringResolver.ConnectionStringEnvVar, valid);

        var resolved = DatabaseConnectionStringResolver.Resolve(EmptyConfig(), "Development");
        Assert.Equal(valid, resolved);
    }

    [Fact]
    public void Resolver_ValidConnectionString_FromConfiguration_ResolvesSuccessfully()
    {
        SaveEnv(DatabaseConnectionStringResolver.ConnectionStringEnvVar);
        UnsetEnv(DatabaseConnectionStringResolver.ConnectionStringEnvVar);

        var valid = $"Host=127.0.0.1;Port=5443;Database=adaptive_dashboard_test_isolated;Username={SentinelUser};Password={SentinelPassword}";
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = valid })
            .Build();

        var resolved = DatabaseConnectionStringResolver.Resolve(cfg, "Development");
        Assert.Equal(valid, resolved);
    }

    [Fact]
    public void Resolver_Production_RequiresPassword_ButAcceptsConfiguredPassword()
    {
        SaveEnv(DatabaseConnectionStringResolver.ConnectionStringEnvVar);

        // Production without a password -> fail-fast.
        var noPassword = $"Host={SentinelHost};Database={SentinelDb};Username={SentinelUser}";
        Environment.SetEnvironmentVariable(DatabaseConnectionStringResolver.ConnectionStringEnvVar, noPassword);
        Assert.Throws<InvalidOperationException>(
            () => DatabaseConnectionStringResolver.Resolve(EmptyConfig(), "Production"));

        // Production with a configured password -> accepted (rotation is ROT-01's scope).
        var withPassword = noPassword + $";Password={SentinelPassword}";
        Environment.SetEnvironmentVariable(DatabaseConnectionStringResolver.ConnectionStringEnvVar, withPassword);
        Assert.Equal(withPassword, DatabaseConnectionStringResolver.Resolve(EmptyConfig(), "Production"));
    }

    // -------------------------------------------------------------------------
    // 3: Existing OS env var is never overwritten by .env.
    // -------------------------------------------------------------------------
    [Fact]
    public void DotEnvLoader_ExistingEnvVar_IsNotOverridden()
    {
        const string key = "SEC13_TEST_EXISTING_VAR";
        SaveEnv(key);
        Environment.SetEnvironmentVariable(key, "from-os-docker-ci");
        WriteDotEnvFile($"# test file\n{key}=from-dotenv\n");

        var loaded = DotEnvLoader.LoadDotEnvFiles(_tempDir, "Development");

        Assert.True(loaded);
        Assert.Equal("from-os-docker-ci", Environment.GetEnvironmentVariable(key));
    }

    // -------------------------------------------------------------------------
    // 4: Missing env var receives the value from .env in Development.
    // -------------------------------------------------------------------------
    [Fact]
    public void DotEnvLoader_MissingEnvVar_ReceivesValueFromDotEnv_InDevelopment()
    {
        const string key = "SEC13_TEST_MISSING_VAR";
        SaveEnv(key);
        UnsetEnv(key);
        WriteDotEnvFile($"{key}=from-dotenv-dev\n");

        var loaded = DotEnvLoader.LoadDotEnvFiles(_tempDir, "Development");

        Assert.True(loaded);
        Assert.Equal("from-dotenv-dev", Environment.GetEnvironmentVariable(key));
    }

    // -------------------------------------------------------------------------
    // 5: Production never auto-loads .env.
    // -------------------------------------------------------------------------
    [Fact]
    public void DotEnvLoader_Production_DoesNotLoadDotEnv()
    {
        const string key = "SEC13_TEST_PROD_VAR";
        SaveEnv(key);
        UnsetEnv(key);
        WriteDotEnvFile($"{key}=must-not-be-loaded\n");

        var loaded = DotEnvLoader.LoadDotEnvFiles(_tempDir, "Production");

        Assert.False(loaded);
        Assert.Null(Environment.GetEnvironmentVariable(key));
    }

    // -------------------------------------------------------------------------
    // 6: No secret values in exception messages.
    // -------------------------------------------------------------------------
    [Fact]
    public void Resolver_ErrorMessages_NeverContainSecretValues()
    {
        SaveEnv(DatabaseConnectionStringResolver.ConnectionStringEnvVar);

        // Case A: missing config (no values at all).
        UnsetEnv(DatabaseConnectionStringResolver.ConnectionStringEnvVar);
        var exMissing = Assert.Throws<InvalidOperationException>(
            () => DatabaseConnectionStringResolver.Resolve(EmptyConfig(), "Development"));
        Assert.DoesNotContain(SentinelPassword, exMissing.Message);
        Assert.DoesNotContain(SentinelHost, exMissing.Message);

        // Case B: Production without password — host/user/db must not leak into the message.
        var noPassword = $"Host={SentinelHost};Database={SentinelDb};Username={SentinelUser}";
        Environment.SetEnvironmentVariable(DatabaseConnectionStringResolver.ConnectionStringEnvVar, noPassword);
        var exNoPwd = Assert.Throws<InvalidOperationException>(
            () => DatabaseConnectionStringResolver.Resolve(EmptyConfig(), "Production"));
        Assert.DoesNotContain(SentinelPassword, exNoPwd.Message);
        Assert.DoesNotContain(SentinelHost, exNoPwd.Message);
        Assert.DoesNotContain(SentinelDb, exNoPwd.Message);
        Assert.DoesNotContain(SentinelUser, exNoPwd.Message);
    }

    // -------------------------------------------------------------------------
    // 7: Isolated test-database guard still in effect (untouched by SEC-13).
    // -------------------------------------------------------------------------
    [Fact]
    public void IsolatedTestDatabaseGuard_StillRejectsLiveDatabase_AndAllowsIsolatedDatabase()
    {
        Assert.False(TestInfrastructureFixtureHelper.TryValidateTestConnectionString(
            $"Host=127.0.0.1;Port=5442;Database=adaptive_dashboard_db;Username=u;Password={SentinelPassword}",
            out _, out _));

        Assert.True(TestInfrastructureFixtureHelper.TryValidateTestConnectionString(
            "Host=127.0.0.1;Port=5443;Database=adaptive_dashboard_test_isolated;Username=adaptive_test_user;Password=ignored",
            out var validated, out _));
        Assert.NotNull(validated);
    }
}
