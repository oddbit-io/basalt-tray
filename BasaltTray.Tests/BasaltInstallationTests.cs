namespace BasaltTray.Tests;

public class BasaltInstallationTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("basalt-tray-tests-").FullName;

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void TheAddressComesFromTheServerSection()
    {
        WriteConfig("""{ "server": { "host": "192.168.0.5", "port": 9000 } }""");

        Assert.Equal(new Uri("http://192.168.0.5:9000/"), new BasaltInstallation(_root).ReadServerAddress());
    }

    [Theory]
    [InlineData("0.0.0.0", "http://127.0.0.1:8123/")]
    [InlineData("::", "http://[::1]:8123/")]
    public void AnAddressOfEveryInterfaceBecomesTheLoopbackOfItsFamily(string host, string expected)
    {
        WriteConfig($$"""{ "server": { "host": "{{host}}", "port": 8123 } }""");

        Assert.Equal(new Uri(expected), new BasaltInstallation(_root).ReadServerAddress());
    }

    [Fact]
    public void AConfigurationWithoutTheServerSectionGivesTheDefaultAddress()
    {
        WriteConfig("""
            {
                // Comments and trailing commas are part of the file format.
                "engine": {},
            }
            """);

        Assert.Equal(new Uri("http://127.0.0.1:8080/"), new BasaltInstallation(_root).ReadServerAddress());
    }

    [Fact]
    public void AFolderWithoutTheExecutableFailsTheFileCheck()
    {
        WriteConfig("{}");

        Assert.Throws<FileNotFoundException>(() => new BasaltInstallation(_root).RequireFiles());
    }

    [Fact]
    public void ThePythonHomeComesFromTheVenvConfiguration()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".venv"));
        File.WriteAllText(Path.Combine(_root, ".venv", "pyvenv.cfg"),
            "home = C:\\Python312\ninclude-system-site-packages = false\n");

        Assert.Equal(@"C:\Python312", new BasaltInstallation(_root).PythonHome);
    }

    private void WriteConfig(string json) => File.WriteAllText(Path.Combine(_root, "basalt_config.json"), json);
}
