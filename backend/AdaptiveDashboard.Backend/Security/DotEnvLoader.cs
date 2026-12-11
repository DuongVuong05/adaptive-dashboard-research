namespace AdaptiveDashboard.Backend.Security;

/// <summary>
/// Phase 4.2 — SEC-13.2 (Batch B): Safe .env file loader.
///
/// Rules:
///   - Production: .env files are NEVER auto-loaded. Sensitive configuration in production
///     must come from the OS / Docker / CI-CD orchestrator.
///   - Development/Testing: .env is loaded only to fill variables that are NOT already set.
///     Environment variables provided by the OS, Docker or CI/CD always take precedence
///     (no overwrite).
///   - Values read from .env are never written to logs.
/// </summary>
public static class DotEnvLoader
{
    /// <summary>
    /// Loads the first existing .env file among the standard candidate locations.
    /// Returns true when a .env file was found and processed, false otherwise
    /// (including the Production no-load case).
    /// </summary>
    public static bool LoadDotEnvFiles(string baseDirectory, string? environmentName)
    {
        if (DatabaseConnectionStringResolver.IsProductionEnvironment(environmentName))
        {
            // SEC-13.2: Production must not auto-load .env files.
            return false;
        }

        var candidates = new[]
        {
            Path.Combine(baseDirectory, ".env"),
            Path.Combine(baseDirectory, "..", ".env"),
            Path.Combine(baseDirectory, "..", "..", ".env"),
            Path.Combine(AppContext.BaseDirectory, ".env"),
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".env")
        };

        foreach (var path in candidates)
        {
            if (!File.Exists(path))
            {
                continue;
            }

            foreach (var line in File.ReadAllLines(path))
            {
                var trimmed = line.Trim();
                if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith('#'))
                {
                    continue;
                }

                var eqIdx = trimmed.IndexOf('=');
                if (eqIdx <= 0)
                {
                    continue;
                }

                var key = trimmed[..eqIdx].Trim();
                var val = trimmed[(eqIdx + 1)..].Trim();
                if (string.IsNullOrEmpty(key))
                {
                    continue;
                }

                // SEC-13.2: only fill variables that are not already present in the process
                // environment. OS / Docker / CI-CD values are never overwritten.
                if (Environment.GetEnvironmentVariable(key) is null)
                {
                    Environment.SetEnvironmentVariable(key, val);
                }
            }

            return true;
        }

        return false;
    }
}
