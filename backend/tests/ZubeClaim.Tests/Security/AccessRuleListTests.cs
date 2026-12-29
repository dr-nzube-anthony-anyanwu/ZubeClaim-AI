using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Security;

/// <summary>
/// access-rules.txt lists every address with the rule that guards it. A new or changed address fails this test until
/// somebody writes its rule down on purpose, so that a missing rule is seen in the review and not by an attacker.
/// </summary>
public sealed class AccessRuleListTests
{
    [Fact]
    public async Task Every_address_has_the_access_rule_that_was_written_down()
    {
        await using var factory = new ApiFactory();

        var actual = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["ANY"])
                .Select(method => $"{method} {endpoint.RoutePattern.RawText!.TrimEnd('/')} {Rule(endpoint)}"))
            .Order(StringComparer.Ordinal).ToList();
        var written = (await File.ReadAllLinesAsync(
                Path.Combine(Repository.Root, "backend/tests/ZubeClaim.Tests/Security/access-rules.txt"), TestContext.Current.CancellationToken))
            .Where(line => line.Length > 0 && line[0] != '#').ToList();

        Assert.True(actual.SequenceEqual(written),
            $"Not written down:\n{string.Join('\n', actual.Except(written))}\nNo longer there:\n{string.Join('\n', written.Except(actual))}");
    }

    private static string Rule(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
            ? "public"
            : string.Join('+', endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(rule => rule.Policy ?? "signed-in").Distinct().Order(StringComparer.Ordinal))
                is { Length: > 0 } named ? named : "signed-in";
}
