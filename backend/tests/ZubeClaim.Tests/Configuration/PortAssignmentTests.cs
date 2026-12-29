using System.Text.Json;
using System.Text.RegularExpressions;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Configuration;

/// <summary>Every file that names a port must agree with config/local-ports.env (ADR-014).</summary>
public sealed partial class PortAssignmentTests
{
    private static readonly Dictionary<string, string> Ports = File
        .ReadLines(Path.Combine(Repository.Root, "config", "local-ports.env"))
        .Where(line => line.StartsWith("ZUBECLAIM_", StringComparison.Ordinal))
        .Select(line => line.Split('=', 2))
        .ToDictionary(parts => parts[0], parts => parts[1].Trim());

    [Fact]
    public void Owner_assigned_ports_are_recorded()
    {
        Assert.Equal("3071", Ports["ZUBECLAIM_WEB_PORT"]);
        Assert.Equal("8071", Ports["ZUBECLAIM_API_PORT"]);
        Assert.Equal("8072", Ports["ZUBECLAIM_AI_PORT"]);
        Assert.Equal("8073", Ports["ZUBECLAIM_SCANNER_PORT"]);
        Assert.Equal("5433", Ports["ZUBECLAIM_DB_PORT"]);
    }

    [Fact]
    public void Api_settings_use_the_assigned_port_on_loopback()
    {
        var expected = $"http://127.0.0.1:{Ports["ZUBECLAIM_API_PORT"]}";
        using var settings = JsonDocument.Parse(Read("backend/src/ZubeClaim.Api/appsettings.json"));
        using var launch = JsonDocument.Parse(Read("backend/src/ZubeClaim.Api/Properties/launchSettings.json"));

        Assert.Equal(expected, settings.RootElement.GetProperty("Kestrel").GetProperty("Endpoints")
            .GetProperty("LocalHttp").GetProperty("Url").GetString());
        Assert.Equal(("127.0.0.1", Ports["ZUBECLAIM_SCANNER_PORT"]), (
            settings.RootElement.GetProperty("Scanner").GetProperty("Host").GetString(),
            settings.RootElement.GetProperty("Scanner").GetProperty("Port").ToString()));
        Assert.Equal($"http://127.0.0.1:{Ports["ZUBECLAIM_AI_PORT"]}", settings.RootElement.GetProperty("Intelligence").GetProperty("Url").GetString());
        Assert.All(launch.RootElement.GetProperty("profiles").EnumerateObject(), profile =>
            Assert.Equal(expected, profile.Value.GetProperty("applicationUrl").GetString()));
        Assert.Contains($"\"{expected}\"", Read("frontend/lib/api-status.ts"), StringComparison.Ordinal);
        Assert.Contains($"ZUBECLAIM_API_URL={expected}", Read(".env.example"), StringComparison.Ordinal);
    }

    [Fact]
    public void Website_and_database_use_their_assigned_ports_on_loopback()
    {
        using var package = JsonDocument.Parse(Read("frontend/package.json"));
        var scripts = package.RootElement.GetProperty("scripts");
        foreach (var name in new[] { "dev", "start" })
        {
            Assert.EndsWith($"--hostname 127.0.0.1 --port {Ports["ZUBECLAIM_WEB_PORT"]}",
                scripts.GetProperty(name).GetString(), StringComparison.Ordinal);
        }

        Assert.Contains("\"127.0.0.1:${ZUBECLAIM_SCANNER_PORT:?", Read("infrastructure/compose.yaml"), StringComparison.Ordinal);
        Assert.Contains("\"127.0.0.1:${ZUBECLAIM_AI_PORT:?", Read("infrastructure/compose.yaml"), StringComparison.Ordinal);
        Assert.Contains("\"127.0.0.1:${ZUBECLAIM_DB_PORT:?", Read("infrastructure/compose.yaml"), StringComparison.Ordinal);
    }

    [Fact]
    public void Old_ports_do_not_return()
    {
        string[] folders = ["backend/src", "frontend/app", "frontend/lib", "infrastructure", "scripts", ".github"];
        string[] single = ["README.md", "IMPLEMENTATION.md", ".env.example", "frontend/package.json",
            "frontend/proxy.ts", "frontend/next.config.ts", "docs/19-DEPLOYMENT.md", "docs/22-LOCAL-SETUP.md"];

        var files = folders
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(Repository.Root, folder), "*", SearchOption.AllDirectories))
            .Where(file => !BuildOutput().IsMatch(file) && !file.EndsWith("packages.lock.json", StringComparison.Ordinal))
            .Concat(single.Select(file => Path.Combine(Repository.Root, file)));

        Assert.Empty(files.Where(file => OldPort().IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetRelativePath(Repository.Root, file)));
    }

    private static string Read(string path) => File.ReadAllText(Path.Combine(Repository.Root, path));

    [GeneratedRegex(@"(?:localhost|127\.0\.0\.1|port)[ :=]+(?:3000|8000|8080)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OldPort();

    [GeneratedRegex(@"[\\/](?:bin|obj)[\\/]")]
    private static partial Regex BuildOutput();
}
