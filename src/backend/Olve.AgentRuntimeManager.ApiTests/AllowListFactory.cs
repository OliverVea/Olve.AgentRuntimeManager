namespace Olve.AgentRuntimeManager.ApiTests;

/// <summary>An in-process host with an <c>Auth:Allow</c> list: one login and one subject.</summary>
public sealed class AllowListFactory : ApiFactory
{
    public const string AllowedUser = "OliverVea";
    public const string AllowedSubject = "olve-arm-check";

    protected override IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
    {
        ["Auth:Allow:Users:0"] = AllowedUser,
        ["Auth:Allow:Subjects:0"] = AllowedSubject,
    };
}
