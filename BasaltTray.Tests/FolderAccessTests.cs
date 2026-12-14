using System.Security.AccessControl;
using System.Security.Principal;
using BasaltTray.Setup;

namespace BasaltTray.Tests;

public class FolderAccessTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("basalt-tray-tests-").FullName;
    private readonly SecurityIdentifier _account = ServiceIdentity.SidOf("BasaltTrayTests");
    private readonly FolderAccess _access = new();

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void AGrantGivesTheAccountTheRightsOnTheFolderAndItsContent()
    {
        var nested = Directory.CreateDirectory(Path.Combine(_root, "nested")).FullName;

        Assert.True(_access.TryGrant(_root, _account, FileSystemRights.Modify));

        Assert.True(_access.Allows(_root, [_account], FileSystemRights.Modify));
        Assert.True(_access.Allows(nested, [_account], FileSystemRights.Modify));
    }

    [Fact]
    public void AFolderWithoutARuleOfTheAccountAllowsItNothing() =>
        Assert.False(_access.Allows(_root, [_account], FileSystemRights.ReadAndExecute));

    [Fact]
    public void ARuleWithFewerRightsIsNotEnough()
    {
        _access.TryGrant(_root, _account, FileSystemRights.ReadAndExecute);

        Assert.False(_access.Allows(_root, [_account], FileSystemRights.Modify));
    }

    [Fact]
    public void ARevokeTakesTheRulesOfTheAccountBack()
    {
        _access.TryGrant(_root, _account, FileSystemRights.Modify);

        _access.Revoke(_root, _account);

        Assert.False(_access.Allows(_root, [_account], FileSystemRights.ReadAndExecute));
    }
}
