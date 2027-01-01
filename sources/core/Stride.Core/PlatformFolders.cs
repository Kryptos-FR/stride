// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net) and Silicon Studio Corp. (https://www.siliconstudio.co.jp)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Stride.Core;

/// <summary>
/// Folders used for the running platform.
/// </summary>
public static class PlatformFolders
{
    // TODO: This class should not try to initialize directories...etc. Try to find another way to do this

    /// <summary>
    /// The runtime option that chooses where a desktop application writes: the name of its folder in the folders of the user,
    /// or <see cref="PortableUserDataFolder"/>. The MSBuild property StrideUserDataFolder sets it.
    /// </summary>
    private const string UserDataFolderKey = "Stride.Core.UserDataFolder";

    /// <summary>
    /// The value of <see cref="UserDataFolderKey"/> for an application that writes next to its executable.
    /// </summary>
    private const string PortableUserDataFolder = ".";

    private const string LocalName = "local";
    private const string RoamingName = "roaming";
    private const string CacheName = "cache";

    /// <summary>
    /// The system temporary directory.
    /// </summary>
    public static readonly string TemporaryDirectory = GetTemporaryDirectory();

    /// <summary>
    /// The Application temporary directory.
    /// </summary>
    public static readonly string ApplicationTemporaryDirectory = GetApplicationTemporaryDirectory();

    /// <summary>
    /// The application local directory, where user can write local data (included in backup).
    /// </summary>
    /// <remarks>
    /// On desktop, it is in the folder of the user, under the name of the application or the MSBuild property StrideUserDataFolder.
    /// It stays next to the executable when an earlier version of the application left files there.
    /// </remarks>
    public static readonly string ApplicationLocalDirectory = GetApplicationLocalDirectory();

    /// <summary>
    /// The application roaming directory, where user can write roaming data (included in backup).
    /// </summary>
    /// <remarks>
    /// On desktop, it is in the folder of the user, under the name of the application or the MSBuild property StrideUserDataFolder.
    /// It stays next to the executable when an earlier version of the application left files there.
    /// </remarks>
    public static readonly string ApplicationRoamingDirectory = GetApplicationRoamingDirectory();

    /// <summary>
    /// The application cache directory, where user can write data that won't be backup.
    /// </summary>
    /// <remarks>
    /// On desktop, it is in the folder of the user, under the name of the application or the MSBuild property StrideUserDataFolder.
    /// </remarks>
    public static readonly string ApplicationCacheDirectory = GetApplicationCacheDirectory();

    /// <summary>
    /// The application data directory, where data is deployed.
    /// It could be read-only on some platforms.
    /// </summary>
    public static readonly string ApplicationDataDirectory = GetApplicationDataDirectory();

    /// <summary>
    /// The (optional) application data subdirectory. If not null or empty, /data will be mounted on <see cref="ApplicationDataDirectory"/>/<see cref="ApplicationDataSubDirectory"/>
    /// </summary>
    /// <remarks>This property should not be written after the VirtualFileSystem static initialization. If so, an InvalidOperationExeception will be thrown.</remarks>
    public static string ApplicationDataSubDirectory
    {
        get { return applicationDataSubDirectory; }

        set
        {
            if (IsVirtualFileSystemInitialized)
                throw new InvalidOperationException("ApplicationDataSubDirectory cannot be modified after the VirtualFileSystem has been initialized.");

            applicationDataSubDirectory = value;
        }
    }

    /// <summary>
    /// The application directory, where assemblies are deployed.
    /// It could be read-only on some platforms.
    /// </summary>
    public static readonly string ApplicationBinaryDirectory = GetApplicationBinaryDirectory();

    /// <summary>
    /// Get the path to the application executable.
    /// </summary>
    /// <remarks>Might be null if start executable is unknown.</remarks>
    public static readonly string? ApplicationExecutablePath = GetApplicationExecutablePath();

    private static string applicationDataSubDirectory = string.Empty;

    public static bool IsVirtualFileSystemInitialized { get; internal set; }

    private static string GetApplicationLocalDirectory()
    {
#if STRIDE_PLATFORM_ANDROID
        var directory = Path.Combine(PlatformAndroid.Context.FilesDir.AbsolutePath, "local");
        Directory.CreateDirectory(directory);
        return directory;
#elif STRIDE_PLATFORM_IOS
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "..", "Library", "Local");
        Directory.CreateDirectory(directory);
        return directory;
#else
        return GetDesktopDirectory(LocalName);
#endif
    }

    private static string GetApplicationRoamingDirectory()
    {
#if STRIDE_PLATFORM_ANDROID
        var directory = Path.Combine(PlatformAndroid.Context.FilesDir.AbsolutePath, "roaming");
        Directory.CreateDirectory(directory);
        return directory;
#elif STRIDE_PLATFORM_IOS
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "..", "Library", "Roaming");
        Directory.CreateDirectory(directory);
        return directory;
#else
        return GetDesktopDirectory(RoamingName);
#endif
    }

    private static string GetApplicationCacheDirectory()
    {
#if STRIDE_PLATFORM_ANDROID
        var directory = Path.Combine(PlatformAndroid.Context.FilesDir.AbsolutePath, "cache");
        Directory.CreateDirectory(directory);
        return directory;
#elif STRIDE_PLATFORM_IOS
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "..", "Library", "Caches");
        Directory.CreateDirectory(directory);
        return directory;
#else
        return GetDesktopDirectory(CacheName);
#endif
    }

    private static string GetDesktopDirectory(string name)
    {
        return GetDesktopDirectory(name, GetApplicationBinaryDirectory(), GetUserRoot(name), AppContext.GetData(UserDataFolderKey) as string, GetApplicationName());
    }

    /// <summary>
    /// Gets a folder where a desktop application writes, and makes it when it doesn't exist.
    /// </summary>
    /// <param name="name">The name of the folder: <c>local</c>, <c>roaming</c> or <c>cache</c>.</param>
    /// <param name="binaryDirectory">The folder of the executable, which can be read-only.</param>
    /// <param name="userRoot">The folder of the user for the files of every application; empty when the system has none.</param>
    /// <param name="userDataFolder">The value of <see cref="UserDataFolderKey"/>.</param>
    /// <param name="applicationName">The name to use without <paramref name="userDataFolder"/>.</param>
    internal static string GetDesktopDirectory(string name, string binaryDirectory, string userRoot, string? userDataFolder, string applicationName)
    {
        var portableDirectory = Path.Combine(binaryDirectory, name);
        var directory = userDataFolder == PortableUserDataFolder || string.IsNullOrEmpty(userRoot)
            ? portableDirectory
            : Path.Combine(userRoot, string.IsNullOrEmpty(userDataFolder) ? applicationName : userDataFolder, name);

        // Files next to the executable are the saves of a game made with Stride 4.5 or earlier, then updated in place.
        // A cache holds nothing to keep.
        if (directory != portableDirectory && name != CacheName && HoldsWritableFiles(portableDirectory))
            return portableDirectory;

        try
        {
            Directory.CreateDirectory(directory);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // This runs in a static constructor: an exception would stop an application that may never write there.
            // One that does gets the error of its own write.
        }
        return directory;
    }

    /// <summary>
    /// Gets the folder where the applications of the user keep files of the given kind.
    /// </summary>
    private static string GetUserRoot(string name)
    {
        // .NET has no special folder for caches: on Windows they go with the local data
        if (name == CacheName && !OperatingSystem.IsWindows())
        {
            if (!OperatingSystem.IsMacOS() && Environment.GetEnvironmentVariable("XDG_CACHE_HOME") is { } cacheHome && Path.IsPathRooted(cacheHome))
                return cacheHome;

            var home = GetSpecialFolder(Environment.SpecialFolder.UserProfile);
            if (home.Length == 0)
                return home;
            return OperatingSystem.IsMacOS() ? Path.Combine(home, "Library", "Caches") : Path.Combine(home, ".cache");
        }

        // Only Windows has roaming data. On Linux, ApplicationData is for configuration files (~/.config).
        return GetSpecialFolder(name == RoamingName && OperatingSystem.IsWindows()
            ? Environment.SpecialFolder.ApplicationData
            : Environment.SpecialFolder.LocalApplicationData);

        // DoNotVerify: the default option gives an empty path for a folder that doesn't exist yet
        static string GetSpecialFolder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
    }

    private static string GetApplicationName()
    {
        // No entry assembly when a native program hosts .NET
        return Assembly.GetEntryAssembly()?.GetName().Name
            ?? Path.GetFileNameWithoutExtension(Environment.ProcessPath)
            ?? "Stride";
    }

    private static bool HoldsWritableFiles(string directory)
    {
        try
        {
            if (!Directory.Exists(directory) || !Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Any())
                return false;

            using var probe = new FileStream(Path.Combine(directory, $"{Guid.NewGuid():N}.tmp"), FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    [UnconditionalSuppressMessage("SingleFile", "IL3000", Justification = "Falls back to Environment.ProcessPath when Location is empty.")]
    private static string? GetApplicationExecutablePath()
    {
#if STRIDE_PLATFORM_ANDROID
        return PlatformAndroid.Context.PackageCodePath;
#elif STRIDE_PLATFORM_DESKTOP || STRIDE_PLATFORM_MONO_MOBILE
        var appPath = Assembly.GetEntryAssembly()?.Location;
        if (string.IsNullOrEmpty(appPath))
        {
            appPath = Environment.ProcessPath;
        }
        return appPath;
#else
        return null;
#endif
    }

    private static string GetTemporaryDirectory()
    {
        return GetApplicationTemporaryDirectory();
    }

    private static string GetApplicationTemporaryDirectory()
    {
#if STRIDE_PLATFORM_ANDROID
        return PlatformAndroid.Context.CacheDir.AbsolutePath;
#elif STRIDE_PLATFORM_IOS
        return Path.Combine (Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "..", "tmp");
#else
        return Path.GetTempPath();
#endif
    }

    private static string GetApplicationBinaryDirectory()
    {
#if STRIDE_PLATFORM_ANDROID
        return GetApplicationExecutableDirectory();
#elif STRIDE_PLATFORM_DESKTOP
        return Path.GetDirectoryName(AppContext.BaseDirectory)!;
#else
        return Path.GetDirectoryName(typeof(PlatformFolders).Assembly.Location);
#endif
    }

    private static string GetApplicationExecutableDirectory()
    {
#if STRIDE_PLATFORM_DESKTOP || STRIDE_PLATFORM_MONO_MOBILE
        var executableName = GetApplicationExecutablePath();
        if (!string.IsNullOrEmpty(executableName))
        {
            return Path.GetDirectoryName(executableName)!;
        }
#if STRIDE_RUNTIME_CORECLR
        return AppContext.BaseDirectory;
#else
        return AppDomain.CurrentDomain.BaseDirectory;
#endif
#else
        throw new NotImplementedException();
#endif
    }

    private static string GetApplicationDataDirectory()
    {
#if STRIDE_PLATFORM_ANDROID
        return Android.OS.Environment.ExternalStorageDirectory.AbsolutePath + "/Android/data/" + PlatformAndroid.Context.PackageName + "/data";
#elif STRIDE_PLATFORM_IOS
        return Foundation.NSBundle.MainBundle.BundlePath + "/data";
#else
        // macOS .app: assemblies live in Contents/MonoBundle, bundled assets in Contents/Resources.
        if (OperatingSystem.IsMacOS())
        {
            var baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            if (Path.GetFileName(baseDir) == "MonoBundle")
                return Path.GetFullPath(Path.Combine(baseDir, "..", "Resources", "data"));
        }
        return Path.Combine(GetApplicationBinaryDirectory(), "data");
#endif
    }
}
