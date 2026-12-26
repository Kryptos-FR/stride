// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

namespace GdkSpike;

internal sealed class SpikeOptions
{
    /// <summary>Runs the checks with an invented gamepad, then exits.</summary>
    public bool Test { get; private init; }

    /// <summary>Fails on an effect that the asset build did not compile, as a console does.</summary>
    public bool NoShaderCompiler { get; private init; }

    /// <summary>Signs the default Xbox account in, and saves and loads a value. Needs a title identity.</summary>
    public bool SignIn { get; private init; }

    /// <summary>Writes the effects the game used to effects.bin (not under NativeAOT).</summary>
    public bool RecordEffects { get; private init; }

    /// <summary>Where the log and the screenshots go. The default works for an installed package too.</summary>
    public required string OutputDirectory { get; init; }

    private static string DefaultOutputDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StrideGdkSpike");

    public static SpikeOptions Parse(string[] args)
    {
        var output = Array.IndexOf(args, "--output");
        return new SpikeOptions
        {
            Test = args.Contains("--test"),
            NoShaderCompiler = args.Contains("--no-shader-compiler"),
            SignIn = args.Contains("--sign-in"),
            RecordEffects = args.Contains("--record-effects"),
            OutputDirectory = output >= 0 ? args[output + 1] : DefaultOutputDirectory,
        };
    }
}
