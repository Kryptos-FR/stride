// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

namespace GdkSpike;

/// <summary>The log and the results of the checks: a Windows game has no console, and a packaged one none to attach.</summary>
internal sealed class SpikeLog : IDisposable
{
    private readonly StreamWriter writer;
    private readonly Lock gate = new();

    public SpikeLog(string directory)
    {
        Directory = System.IO.Directory.CreateDirectory(directory).FullName;
        writer = new StreamWriter(Path.Combine(Directory, "log.txt")) { AutoFlush = true };
    }

    public string Directory { get; }

    public int Failures { get; private set; }

    public void Info(string message) => Write("INFO", message);

    public void Check(string name, bool passed, string detail)
    {
        if (!passed)
            Failures++;
        Write(passed ? "PASS" : "FAIL", $"{name}: {detail}");
    }

    public void Dispose() => writer.Dispose();

    private void Write(string kind, string message)
    {
        lock (gate)
            writer.WriteLine($"[{kind}] {message}");
    }
}
