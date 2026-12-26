using Stride.Core.Yaml.Serialization;

namespace Thornwick.Tests;

/// <summary>
/// A template description (<c>.sdtpl</c>), read as the YAML it is: Stride has no public class for it.
/// </summary>
internal sealed class TemplateFile
{
    private readonly YamlMappingNode root;

    public TemplateFile(string path)
    {
        var stream = new YamlStream();
        using (var reader = new StreamReader(path))
        {
            stream.Load(reader);
        }
        root = (YamlMappingNode)stream.Documents.Single().RootNode;
    }

    /// <summary>
    /// The kind of template, such as <c>!TemplateSample</c>.
    /// </summary>
    public string Tag => root.Tag;

    /// <summary>
    /// The value of a key, or null without it.
    /// </summary>
    public string? Value(string key) => (Node(key) as YamlScalarNode)?.Value;

    /// <summary>
    /// The items of a list, none without its key.
    /// </summary>
    public string[] List(string key) => Node(key) is YamlSequenceNode list ? [.. list.Children.Select(item => ((YamlScalarNode)item).Value)] : [];

    private YamlNode? Node(string key)
        => root.Children.FirstOrDefault(entry => entry.Key is YamlScalarNode name && name.Value == key).Value;
}
