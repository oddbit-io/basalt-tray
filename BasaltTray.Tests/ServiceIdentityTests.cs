namespace BasaltTray.Tests;

public class ServiceIdentityTests
{
    [Fact]
    public void TheSidOfAServiceAccountComesFromTheServiceName() =>
        Assert.Equal("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464",
            ServiceIdentity.SidOf("TrustedInstaller").Value);

    [Fact]
    public void TheSidIgnoresTheCaseOfTheServiceName() =>
        Assert.Equal(ServiceIdentity.SidOf("TrustedInstaller"), ServiceIdentity.SidOf("trustedinstaller"));
}
