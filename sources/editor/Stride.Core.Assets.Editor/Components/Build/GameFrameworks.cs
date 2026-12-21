// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Text.Json;

namespace Stride.Core.Assets.Editor.Components.Build;

/// <summary>
/// The shared frameworks a built game runs on (<c>Microsoft.NETCore.App</c>, <c>Microsoft.WindowsDesktop.App</c>...), as its
/// <c>.runtimeconfig.json</c> lists them: a runner checks that the layer it starts the game in has them.
/// </summary>
internal static class GameFrameworks
{
    /// <summary>
    /// Reads the frameworks of a built game, with the major version each needs.
    /// </summary>
    /// <param name="assemblyPath">The assembly of the game's executable project.</param>
    /// <returns>The frameworks, by name; empty when the game has no runtime configuration (a self-contained game).</returns>
    public static IReadOnlyList<(string Name, int MajorVersion)> Read(string assemblyPath)
    {
        var configPath = Path.ChangeExtension(assemblyPath, ".runtimeconfig.json");
        if (!File.Exists(configPath))
            return [];

        using var document = JsonDocument.Parse(File.ReadAllText(configPath), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        if (!document.RootElement.TryGetProperty("runtimeOptions", out var options))
            return [];

        var frameworks = new List<(string, int)>();
        if (options.TryGetProperty("framework", out var framework))
            Add(framework);
        if (options.TryGetProperty("frameworks", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in list.EnumerateArray())
                Add(item);
        }
        return frameworks;

        void Add(JsonElement element)
        {
            if (element.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 } frameworkName
                && element.TryGetProperty("version", out var version) && Version.TryParse(version.GetString(), out var frameworkVersion))
                frameworks.Add((frameworkName, frameworkVersion.Major));
        }
    }
}
