using System.Text.Json;

namespace Summarizer;

public static class Secrets
{
    // Public accessors you use from Program.cs
    public static string ApiKey => Require("OPENAI_API_KEY");
    public static string ModelId => Get("OPENAI_MODEL") ?? "gpt-4o-mini";

    // ---- core helpers ----
    private static string Require(string name)
        => Get(name) ?? throw new InvalidOperationException(
            $"Missing secret '{name}'. Set it as an environment variable or in secrets.json");

    private static string? Get(string name)
        => FromEnvironment(name) ?? FromSecretsJson(name);

    private static string? FromEnvironment(string name)
        => Environment.GetEnvironmentVariable(name);

    // Looks for a local secrets.json (gitignored). Example structure:
    // { "OPENAI_API_KEY": "sk-...", "OPENAI_MODEL": "gpt-4o-mini" }
    private static string? FromSecretsJson(string name)
    {
        // Cache the file contents after first read
        var map = _secretsCache ??= LoadSecrets();
        return map != null && map.TryGetValue(name, out var value) ? value : null;
    }

    private static Dictionary<string, string>? _secretsCache;

    private static Dictionary<string, string>? LoadSecrets()
    {
        // Search a few likely places: app base, project root, parent dirs
        foreach (var path in CandidatePaths("secrets.json"))
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                if (dict is { Count: > 0 }) return dict;
            }
        }
        return null;
    }

    private static IEnumerable<string> CandidatePaths(string file)
    {
        // App base dir
        var start = AppContext.BaseDirectory;

        // Walk up to 4 parents to catch project root
        var dir = new DirectoryInfo(start);
        for (int i = 0; i < 5 && dir is not null; i++, dir = dir.Parent)
            yield return Path.Combine(dir.FullName, file);

        // Also try current working directory (just in case)
        yield return Path.Combine(Directory.GetCurrentDirectory(), file);
    }
}
