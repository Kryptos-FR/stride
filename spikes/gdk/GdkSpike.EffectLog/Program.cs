// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Runtime.CompilerServices;
using Stride.Assets.Effect;
using Stride.Core.Serialization;
using Stride.Shaders.Compiler;

// The effects have parameters of these assemblies, whose module initializers register them
foreach (var type in new[] { typeof(Stride.Engine.Entity), typeof(Stride.Particles.ParticleSystem), typeof(Stride.UI.UIElement), typeof(EffectLogStore) })
    RuntimeHelpers.RunModuleConstructor(type.Module.ModuleHandle);

using var input = File.OpenRead(args[0]);
var reader = new BinarySerializationReader(input);
reader.Context.SerializerSelector = SerializerSelector.AssetWithReuse;
var count = reader.ReadInt32();

using var output = new MemoryStream();
using (var store = new EffectLogStore(output))
{
    for (var i = 0; i < count; i++)
    {
        EffectCompileRequest request = null!;
        reader.SerializeExtended(ref request, ArchiveMode.Deserialize, null);
        if (!store.Contains(request))
            store[request] = true;
    }

    Console.WriteLine($"{count} requests, {store.GetValues().Length} effects");
    File.WriteAllBytes(args[1], output.ToArray());
}
