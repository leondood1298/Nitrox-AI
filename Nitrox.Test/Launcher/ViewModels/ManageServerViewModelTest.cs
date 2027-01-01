using System.ComponentModel.DataAnnotations;
using Nitrox.Launcher.ViewModels;
using Nitrox.Model.Configuration;

namespace Nitrox.Test.Launcher.ViewModels;

[TestClass]
public sealed class ManageServerViewModelTest
{
    [TestMethod]
    [DataRow(nameof(ManageServerViewModel.ServerMaxPlayers), nameof(SubnauticaServerOptions.MaxConnections))]
    [DataRow(nameof(ManageServerViewModel.ServerPort), nameof(SubnauticaServerOptions.ServerPort))]
    public void TheRangeOfASettingIsTheServers(string launcherProperty, string serverProperty)
    {
        RangeAttribute launcher = typeof(ManageServerViewModel).GetProperty(launcherProperty)!.GetCustomAttribute<RangeAttribute>()!;
        RangeAttribute server = typeof(SubnauticaServerOptions).GetProperty(serverProperty)!.GetCustomAttribute<RangeAttribute>()!;

        launcher.Minimum.Should().Be(server.Minimum);
        launcher.Maximum.Should().Be(server.Maximum);
    }
}
