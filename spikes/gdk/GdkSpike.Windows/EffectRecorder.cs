// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Stride.Core.Serialization;
using Stride.Rendering;
using Stride.Shaders.Compiler;

namespace GdkSpike;

/// <summary>
/// Keeps the effects the game asks for, for GdkSpike.EffectLog to turn into an effect log. Stride does this only through
/// Game Studio (its remote effect compiler), and the event it uses is internal, hence the reflection.
/// </summary>
internal sealed class EffectRecorder
{
    private readonly List<EffectCompileRequest> requests = [];

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Used in a build that is neither trimmed nor compiled ahead of time.")]
    [DynamicDependency("EffectUsed", typeof(EffectSystem))]
    public EffectRecorder(EffectSystem effectSystem)
    {
        var field = typeof(EffectSystem).GetField("EffectUsed", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(nameof(EffectSystem), "EffectUsed");
        Action<EffectCompileRequest, CompilerResults> record = (request, _) =>
        {
            lock (requests)
                requests.Add(request);
        };
        field.SetValue(effectSystem, Delegate.Combine((Delegate?)field.GetValue(effectSystem), record));
    }

    public int Save(string path)
    {
        using var stream = File.Create(path);
        var writer = new BinarySerializationWriter(stream);
        writer.Context.SerializerSelector = SerializerSelector.AssetWithReuse;
        lock (requests)
        {
            writer.Write(requests.Count);
            foreach (var request in requests)
                writer.SerializeExtended(request, ArchiveMode.Serialize, null);
            return requests.Count;
        }
    }
}
