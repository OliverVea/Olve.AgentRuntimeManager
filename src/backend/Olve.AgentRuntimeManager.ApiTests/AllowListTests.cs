using System.Net;
using System.Net.Http.Headers;

namespace Olve.AgentRuntimeManager.ApiTests;

/// <summary>
/// With <c>Auth:Allow</c> set, a valid token gets in only for a listed login or subject; anyone else
/// signed in is refused with 403, and the anonymous operations stay open.
/// </summary>
[ClassDataSource<AllowListFactory>(Shared = SharedType.PerClass)]
public class AllowListTests(AllowListFactory factory)
{
    public static IEnumerable<Func<((string Type, string Value)[] Claims, HttpStatusCode Expected)>> Callers()
    {
        yield return () => ([("preferred_username", AllowListFactory.AllowedUser)], HttpStatusCode.OK);
        yield return () => ([("preferred_username", AllowListFactory.AllowedUser.ToLowerInvariant())], HttpStatusCode.OK);
        yield return () => ([("sub", AllowListFactory.AllowedSubject)], HttpStatusCode.OK);
        yield return () => ([("preferred_username", "stranger")], HttpStatusCode.Forbidden);
        // Catches: a subject entry matched against the login, which anyone could pick.
        yield return () => ([("preferred_username", AllowListFactory.AllowedSubject)], HttpStatusCode.Forbidden);
        yield return () => ([], HttpStatusCode.Forbidden);
    }

    [Test]
    [MethodDataSource(nameof(Callers))]
    public async Task ServerInfo_OnlyForAllowedCallers((string Type, string Value)[] claims, HttpStatusCode expected)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ApiFactory.Tokens.Mint(claims));

        using var response = await client.GetAsync("/api/server-info");

        await Assert.That(response.StatusCode).IsEqualTo(expected);
    }

    [Test]
    [Arguments("/api/auth-config")]
    [Arguments("/health")]
    public async Task AnonymousOperations_StayOpen(string path)
    {
        using var response = await factory.CreateClient().GetAsync(path);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }
}
