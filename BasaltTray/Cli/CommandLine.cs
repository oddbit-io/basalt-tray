namespace BasaltTray.Cli;

/// <summary>The parsed arguments of the program.</summary>
public class CommandLine
{
    public const string DirectoryOption = "--basalt-dir";
    public const string UserOption = "--user-sid";
    public const string AutoStartOption = "--auto-start";
    public const string StartServiceOption = "--start-service";
    public const string QuietOption = "--quiet";

    public Command Command { get; private set; } = Command.Tray;

    public string? BasaltDirectory { get; private set; }

    public string? UserSid { get; private set; }

    public bool AutoStart { get; private set; }

    /// <summary>The tray starts the stopped service at its own start, as after an update that stopped it.</summary>
    public bool StartService { get; private set; }

    /// <summary>Install and uninstall end without a message box.</summary>
    public bool Quiet { get; private set; }

    public static CommandLine Parse(string[] args)
    {
        var result = new CommandLine();
        var index = 0;
        if (args.Length > 0 && !args[0].StartsWith('-'))
        {
            result.Command = ReadCommand(args[0]);
            index = 1;
        }
        for (; index < args.Length; index++)
        {
            switch (args[index])
            {
                case DirectoryOption:
                    result.BasaltDirectory = ReadValue(args, ref index);
                    break;
                case UserOption:
                    result.UserSid = ReadValue(args, ref index);
                    break;
                case AutoStartOption:
                    result.AutoStart = true;
                    break;
                case StartServiceOption:
                    result.StartService = true;
                    break;
                case QuietOption:
                    result.Quiet = true;
                    break;
                default:
                    throw new ArgumentException($"Argument '{args[index]}' is unknown.");
            }
        }
        return result;
    }

    /// <summary>Matches the argument against the whole name of one command, ignoring case.</summary>
    private static Command ReadCommand(string argument)
    {
        foreach (var command in Enum.GetValues<Command>())
        {
            if (argument.Equals(command.ToString(), StringComparison.OrdinalIgnoreCase))
                return command;
        }
        throw new ArgumentException($"Command '{argument}' is unknown.");
    }

    private static string ReadValue(string[] args, ref int index)
    {
        var option = args[index];
        return ++index < args.Length ? args[index] : throw new ArgumentException($"Value of '{option}' is missing.");
    }
}
