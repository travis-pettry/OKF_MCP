namespace OkfMcp.Models;

public sealed class OkfBundleLoadException(IReadOnlyList<string> diagnostics)
    : Exception(CreateMessage(diagnostics))
{
    public IReadOnlyList<string> Diagnostics { get; } = diagnostics;

    private static string CreateMessage(IReadOnlyList<string> diagnostics) =>
        $"The OKF documentation bundle could not be loaded:{Environment.NewLine}" +
        string.Join(Environment.NewLine, diagnostics.Select(diagnostic => $"- {diagnostic}"));
}
