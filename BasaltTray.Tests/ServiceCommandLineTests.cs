using BasaltTray.Setup;

namespace BasaltTray.Tests;

public class ServiceCommandLineTests
{
    [Theory]
    [InlineData(@"D:\ai\basalt")]
    [InlineData(@"C:\Program Files\Basalt Server")]
    [InlineData(@"D:\")]
    public void TheFolderSurvivesFormattingAndReading(string directory)
    {
        var commandLine = ServiceCommandLine.Format(@"C:\Apps\Basalt Tray\basalt-tray.exe", directory);

        Assert.Equal(directory, ServiceCommandLine.ReadBasaltDirectory(commandLine));
    }

    [Fact]
    public void ADriveRootKeepsTheClosingQuoteForTheArgumentParser()
    {
        var commandLine = ServiceCommandLine.Format(@"C:\basalt-tray.exe", @"D:\");

        Assert.EndsWith(@"""D:\\""", commandLine);
    }

    [Fact]
    public void ACommandLineWithoutTheFolderIsRejected() =>
        Assert.Throws<InvalidDataException>(() => ServiceCommandLine.ReadBasaltDirectory(@"""C:\basalt-tray.exe"" service"));
}
