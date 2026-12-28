using System.Xml.Linq;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Architecture;

/// <summary>Keeps dependencies pointing inward (ADR-001).</summary>
public sealed class DependencyRuleTests
{
    [Theory]
    [InlineData("ZubeClaim.Domain", "")]
    [InlineData("ZubeClaim.Application", "ZubeClaim.Domain")]
    [InlineData("ZubeClaim.Infrastructure", "ZubeClaim.Application,ZubeClaim.Domain")]
    [InlineData("ZubeClaim.Api", "ZubeClaim.Application,ZubeClaim.Infrastructure")]
    public void Projects_reference_only_what_the_architecture_allows(string project, string allowed)
    {
        var references = Load(project).Descendants("ProjectReference")
            .Select(item => Path.GetFileNameWithoutExtension(item.Attribute("Include")!.Value)).Order();

        Assert.Equal(allowed.Split(',', StringSplitOptions.RemoveEmptyEntries), references);
    }

    [Theory]
    [InlineData("ZubeClaim.Domain")]
    [InlineData("ZubeClaim.Application")]
    public void Inner_projects_use_no_packages_or_web_framework(string project)
    {
        var file = Load(project);

        Assert.Empty(file.Descendants("PackageReference"));
        Assert.Empty(file.Descendants("FrameworkReference"));
        Assert.Equal("Microsoft.NET.Sdk", file.Root!.Attribute("Sdk")!.Value);
    }

    private static XDocument Load(string project) =>
        XDocument.Load(Path.Combine(Repository.Root, "backend", "src", project, project + ".csproj"));
}
