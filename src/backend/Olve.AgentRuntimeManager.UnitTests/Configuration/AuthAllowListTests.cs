using System.Security.Claims;
using Olve.AgentRuntimeManager.Configuration;

namespace Olve.AgentRuntimeManager.UnitTests.Configuration;

// Who gets in besides holding a valid token (Auth:Allow); the same rules as Olve.Template.Api's.
public class AuthAllowListTests
{
    private static ClaimsPrincipal User(params (string Type, string Value)[] claims) =>
        new(new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)), "test"));

    private static AuthAllowList Allow(string[]? users = null, string[]? orgs = null, string[]? emails = null, string[]? subjects = null) =>
        new(subjects ?? [], users ?? [], orgs ?? [], emails ?? []);

    [Test]
    public async Task Empty_AllowsAnyone() =>
        await Assert.That(Allow().Allows(User(("preferred_username", "someone")))).IsTrue();

    [Test]
    public async Task Users_MatchPreferredUsername_IgnoringCase()
    {
        var allow = Allow(users: ["OliverVea"]);
        await Assert.That(allow.Allows(User(("preferred_username", "olivervea")))).IsTrue();
        await Assert.That(allow.Allows(User(("preferred_username", "someone")))).IsFalse();
        await Assert.That(allow.Allows(User(("sub", "OliverVea")))).IsFalse();
    }

    // Catches: an allow-list entry that a renamed-and-re-registered login would still satisfy.
    [Test]
    public async Task Subjects_MatchSubExactly_NotTheLogin()
    {
        var allow = Allow(subjects: ["CgcxMjM0NTY3EgZnaXRodWI"]);
        await Assert.That(allow.Allows(User(("sub", "CgcxMjM0NTY3EgZnaXRodWI"), ("preferred_username", "anyone")))).IsTrue();
        await Assert.That(allow.Allows(User((ClaimTypes.NameIdentifier, "CgcxMjM0NTY3EgZnaXRodWI")))).IsTrue();
        await Assert.That(allow.Allows(User(("sub", "cgcxmjm0nty3egznaxrodwi")))).IsFalse();
        await Assert.That(allow.Allows(User(("preferred_username", "CgcxMjM0NTY3EgZnaXRodWI")))).IsFalse();
    }

    [Test]
    public async Task Orgs_MatchTheOrgOrAnyOfItsTeams_AndOrgTeamOnlyThatTeam()
    {
        await Assert.That(Allow(orgs: ["ovea"]).Allows(User(("groups", "ovea:admins")))).IsTrue();
        await Assert.That(Allow(orgs: ["ovea"]).Allows(User(("groups", "ovea")))).IsTrue();
        await Assert.That(Allow(orgs: ["ovea"]).Allows(User(("groups", "oveax")))).IsFalse();
        await Assert.That(Allow(orgs: ["ovea:admins"]).Allows(User(("groups", "ovea:admins")))).IsTrue();
        await Assert.That(Allow(orgs: ["ovea:admins"]).Allows(User(("groups", "ovea:guests")))).IsFalse();
    }

    // Catches: an empty list read as "no restriction" for its own kind (All on an empty list is true).
    [Test]
    [Arguments("groups", "ovea")]
    [Arguments("email", "me@example.com")]
    public async Task AClaimWithoutAListOfItsKind_AdmitsNobody(string claim, string value) =>
        await Assert.That(Allow(users: ["olivervea"]).Allows(User((claim, value), ("email_verified", "true")))).IsFalse();

    [Test]
    public async Task Emails_NeedAVerifiedEmail()
    {
        var allow = Allow(emails: ["me@example.com"]);
        await Assert.That(allow.Allows(User(("email", "me@example.com"), ("email_verified", "true")))).IsTrue();
        await Assert.That(allow.Allows(User(("email", "me@example.com"), ("email_verified", "false")))).IsFalse();
        await Assert.That(allow.Allows(User(("email", "me@example.com")))).IsFalse();
    }
}
