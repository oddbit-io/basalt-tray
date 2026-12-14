using BasaltTray.Cli;

namespace BasaltTray.Tests;

public class CommandLineTests
{
    [Fact]
    public void NoArgumentsSelectTheTray()
    {
        var commandLine = CommandLine.Parse([]);

        Assert.Equal(Command.Tray, commandLine.Command);
        Assert.Null(commandLine.BasaltDirectory);
        Assert.False(commandLine.StartService);
    }

    [Fact]
    public void InstallReadsItsOptions()
    {
        var commandLine = CommandLine.Parse(
            ["install", CommandLine.DirectoryOption, @"D:\basalt", CommandLine.AutoStartOption, CommandLine.QuietOption]);

        Assert.Equal(Command.Install, commandLine.Command);
        Assert.Equal(@"D:\basalt", commandLine.BasaltDirectory);
        Assert.True(commandLine.AutoStart);
        Assert.True(commandLine.Quiet);
    }

    [Fact]
    public void OptionsAloneKeepTheTray()
    {
        var commandLine = CommandLine.Parse([CommandLine.StartServiceOption]);

        Assert.Equal(Command.Tray, commandLine.Command);
        Assert.True(commandLine.StartService);
    }

    [Fact]
    public void AnUnknownCommandIsRejected() =>
        Assert.Throws<ArgumentException>(() => CommandLine.Parse(["launch"]));

    [Fact]
    public void AnUnknownOptionIsRejected() =>
        Assert.Throws<ArgumentException>(() => CommandLine.Parse(["--verbose"]));

    [Fact]
    public void AnOptionWithoutItsValueIsRejected() =>
        Assert.Throws<ArgumentException>(() => CommandLine.Parse(["install", CommandLine.DirectoryOption]));
}
