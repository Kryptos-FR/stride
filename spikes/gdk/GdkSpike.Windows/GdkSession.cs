// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using GDK.Net;
using GDK.Net.GameSave;
using GDK.Net.Package;
using GDK.Net.Users;

namespace GdkSpike;

/// <summary>The Gaming Runtime for the life of the game: its start, sign-in, and one save made and read again.</summary>
internal sealed class GdkSession(SpikeLog log) : IDisposable
{
    private GameRuntime? runtime;

    /// <summary>Starts the Gaming Runtime. Without it (no Gaming Services on the machine) the game still runs.</summary>
    public void Start()
    {
        try
        {
            runtime = GameRuntime.Initialize();
            log.Info($"Gaming Runtime: started; packaged process: {GamePackage.IsPackagedProcess}");
            foreach (var feature in new[] { GameRuntimeFeature.User, GameRuntimeFeature.GameSave, GameRuntimeFeature.Package })
                log.Info($"Gaming Runtime feature {feature}: {runtime.IsFeatureAvailable(feature)}");
        }
        catch (Exception e)
        {
            log.Info($"Gaming Runtime: not started: {e.GetType().Name} 0x{e.HResult:X8}: {e.Message}");
            log.Info($"xgameruntime.dll in System32: {File.Exists(Path.Combine(Environment.SystemDirectory, "xgameruntime.dll"))}; {DescribeLoad("xgameruntime.thunks.dll")}");
        }
    }

    public async Task SignInAndSaveAsync()
    {
        if (runtime == null)
        {
            log.Check("Sign-in", false, "the Gaming Runtime did not start");
            return;
        }

        try
        {
            var user = await AddUserAsync(runtime);
            log.Check("Sign-in", true, "an Xbox account is signed in");

            var written = Guid.NewGuid().ToString();
            using var provider = await GameSaveProvider.InitializeAsync(user, ServiceConfigurationId());
            using var container = provider.CreateContainer("spike");
            using (var update = container.CreateUpdate("Stride GDK spike"))
            {
                update.Write("value", Encoding.UTF8.GetBytes(written));
                await update.SubmitAsync();
            }

            var blobs = await container.ReadBlobsAsync(["value"]);
            var read = Encoding.UTF8.GetString(blobs[0].Data.ToArray());
            log.Check("Save", read == written, $"wrote and read {read.Length} characters");
        }
        catch (Exception e)
        {
            log.Check("Sign-in and save", false, $"{e.GetType().Name} 0x{e.HResult:X8}: {e.Message}");
        }
    }

    public void Dispose() => runtime?.Dispose();

    private static string DescribeLoad(string library)
    {
        var path = Path.Combine(AppContext.BaseDirectory, library);
        if (!File.Exists(path))
            return $"{library} is missing";

        try
        {
            NativeLibrary.Free(NativeLibrary.Load(path));
            return $"{library} loads";
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }

    private static async Task<User> AddUserAsync(GameRuntime runtime)
    {
        try
        {
            return await runtime.Users.AddAsync(UserAddOptions.AddDefaultUserSilently);
        }
        catch (GameRuntimeException)
        {
            return await runtime.Users.AddAsync(UserAddOptions.AddDefaultUserAllowingUI);
        }
    }

    // A title that names no other id has the one made from its title id
    private static string ServiceConfigurationId()
    {
        var config = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "MicrosoftGame.config"));
        var titleId = config.Root?.Element("TitleId")?.Value ?? throw new InvalidOperationException("MicrosoftGame.config has no TitleId");
        return $"00000000-0000-0000-0000-0000{titleId.ToLowerInvariant()}";
    }
}
