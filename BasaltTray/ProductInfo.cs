using System.Reflection;

namespace BasaltTray;

/// <summary>Name, version and addresses of the product.</summary>
public static class ProductInfo
{
    public const string Name = "Basalt Tray";
    public const string Tagline = "Tray icon and Windows service for a Basalt server";
    public const string Website = "https://basalt-tray.oddbit.io/";
    public const string ReleaseNotes = "https://basalt-tray.oddbit.io/#changelog";
    public const string Studio = "https://oddbit.io/";
    public const string ContactAddress = "contact@oddbit.io";

    /// <summary>The SemVer version the build took from the release tags.</summary>
    public static string Version =>
        typeof(ProductInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? throw new InvalidOperationException("Version of the program is missing.");

    public static string LicensePath => Path.Combine(ProgramLocation.Directory, "COPYING.txt");

    public static string ThirdPartyNoticesPath => Path.Combine(ProgramLocation.Directory, "THIRD-PARTY-NOTICES.txt");
}
