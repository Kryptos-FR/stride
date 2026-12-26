// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Runtime.CompilerServices;
using GdkSpike;
using Stride.Core.Diagnostics;
using Stride.Games;

var options = SpikeOptions.Parse(args);
using var log = new SpikeLog(options.OutputDirectory);
try
{
    log.Info($"NativeAOT: {!RuntimeFeature.IsDynamicCodeSupported}; folder: {AppContext.BaseDirectory}");
    GlobalLogger.GlobalMessageLogged += message =>
    {
        if (message.Type >= LogMessageType.Warning)
            log.Info($"Stride {message.Type}: [{message.Module}] {message.Text} {(message as LogMessage)?.Exception}");
    };

    // Stride's own window source reads gamepads through SDL, and has no public setting to turn that off
    foreach (var backend in new[] { "SDL_XINPUT_ENABLED", "SDL_DIRECTINPUT_ENABLED", "SDL_JOYSTICK_RAWINPUT", "SDL_JOYSTICK_HIDAPI", "SDL_JOYSTICK_WGI" })
        Environment.SetEnvironmentVariable(backend, "0");

    using var session = new GdkSession(log);
    using (var game = new SpikeGame(options, log, session))
        game.Run(GameContextFactory.NewGameContext(AppContextType.DesktopSDL));

    log.Check("Exit", true, "the game closed by itself or by its window");
}
catch (Exception e)
{
    log.Check("Run", false, e.ToString());
}

return log.Failures;
