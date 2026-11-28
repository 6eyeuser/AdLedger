namespace AdLedger.Data;

/// <summary>
/// Minimal KEY=VALUE reader for the repo's .env file. Values already present in
/// the environment win, so a container or CI can override the file.
/// </summary>
public static class EnvFile
{
    public static void LoadFrom(string startDirectory, string fileName = ".env")
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, fileName);
            if (File.Exists(candidate))
            {
                Apply(File.ReadAllLines(candidate));
                return;
            }

            directory = directory.Parent;
        }
    }

    private static void Apply(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            var separator = trimmed.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0)
            {
                continue;
            }

            var key = trimmed[..separator].Trim();
            var value = trimmed[(separator + 1)..].Trim();
            if (key.Length == 0 || Environment.GetEnvironmentVariable(key) is not null)
            {
                continue;
            }

            Environment.SetEnvironmentVariable(key, value);
        }
    }
}
