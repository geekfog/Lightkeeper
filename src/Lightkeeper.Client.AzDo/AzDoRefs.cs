namespace Lightkeeper.Client.AzDo;

/// <summary>Git ref names as Azure DevOps sends them.</summary>
public static class AzDoRefs
{
    public const string BranchPrefix = "refs/heads/";

    /// <summary>The branch name without <see cref="BranchPrefix"/>, such as <c>release/2025.01.00</c>; any other ref is returned as sent.</summary>
    public static string BranchName(string refName) =>
        refName.StartsWith(BranchPrefix, StringComparison.Ordinal) ? refName[BranchPrefix.Length..] : refName;
}
