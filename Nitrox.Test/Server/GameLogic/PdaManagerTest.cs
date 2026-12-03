using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

[TestClass]
public sealed class PdaManagerTest
{
    private static readonly NitroxTechType fragment = new("SeamothFragment");
    private static readonly NitroxTechType otherFragment = new("SeamothFragmentAlternative");

    private PdaManager pdaManager;

    [TestInitialize]
    public void Init()
    {
        pdaManager = new PdaManager(NullLogger<PdaManager>.Instance);
    }

    [TestMethod]
    public void AddScannedFragment_TwoScansOfDifferentFragmentsAtOnce_BothCount()
    {
        pdaManager.AddScannedFragment(fragment, 3, out bool firstResearched).Should().Be(1);
        pdaManager.AddScannedFragment(fragment, 3, out bool secondResearched).Should().Be(2);

        firstResearched.Should().BeFalse();
        secondResearched.Should().BeFalse();
        pdaManager.GetInitialPDAData().ScannerPartial.Should().ContainSingle().Which.Unlocked.Should().Be(2);
    }

    [TestMethod]
    public void TryAddScannedFragment_TheSameFragmentTwice_CountsOnce()
    {
        NitroxId fragmentId = new();

        pdaManager.TryAddScannedFragment(fragmentId, true, fragment, 2, out int first, out bool firstResearched).Should().BeTrue();
        pdaManager.TryAddScannedFragment(fragmentId, true, fragment, 2, out int second, out bool secondResearched).Should().BeFalse();

        first.Should().Be(1);
        second.Should().Be(1);
        firstResearched.Should().BeFalse();
        secondResearched.Should().BeFalse();
        pdaManager.ContainsCompletelyScannedTech(fragment).Should().BeFalse();
    }

    [TestMethod]
    public void TryAddScannedFragment_TheSameLastFragmentTwice_TellsTheLaterScanItIsResearched()
    {
        NitroxId fragmentId = new();
        pdaManager.TryAddScannedFragment(new NitroxId(), true, fragment, 2, out _, out _);
        pdaManager.TryAddScannedFragment(fragmentId, true, fragment, 2, out _, out _);

        pdaManager.TryAddScannedFragment(fragmentId, true, fragment, 2, out int unlocked, out bool fullyResearched).Should().BeFalse();

        unlocked.Should().Be(2);
        fullyResearched.Should().BeTrue();
    }

    [TestMethod]
    public void TryAddScannedFragment_AFragmentThatStays_IsKeptAsScanned()
    {
        NitroxId fragmentId = new();

        pdaManager.TryAddScannedFragment(fragmentId, false, fragment, 3, out _, out _).Should().BeTrue();

        pdaManager.GetInitialPDAData().ScannerFragments.Should().Equal(fragmentId);
        pdaManager.TryAddScannedFragment(fragmentId, false, fragment, 3, out int unlocked, out _).Should().BeFalse();
        unlocked.Should().Be(1);
    }

    [TestMethod]
    public void TryAddScannedFragment_WithoutAnId_AlwaysCounts()
    {
        pdaManager.TryAddScannedFragment(null, true, fragment, 3, out _, out _).Should().BeTrue();
        pdaManager.TryAddScannedFragment(null, true, fragment, 3, out int unlocked, out _).Should().BeTrue();

        unlocked.Should().Be(2);
    }

    [TestMethod]
    public void AddScannedFragment_ReachingTheTotal_MarksTheTechResearched()
    {
        pdaManager.AddScannedFragment(fragment, 2, out _);

        pdaManager.AddScannedFragment(fragment, 2, out bool fullyResearched).Should().Be(2);

        fullyResearched.Should().BeTrue();
        pdaManager.ContainsCompletelyScannedTech(fragment).Should().BeTrue();
        pdaManager.GetInitialPDAData().ScannerPartial.Should().BeEmpty();
    }

    [TestMethod]
    public void AddScannedFragment_AlreadyResearched_StaysCappedAtTheTotal()
    {
        pdaManager.AddScannedFragment(fragment, 1, out _);

        pdaManager.AddScannedFragment(fragment, 1, out bool fullyResearched).Should().Be(1);

        fullyResearched.Should().BeTrue();
        pdaManager.GetInitialPDAData().ScannerPartial.Should().BeEmpty();
    }

    [TestMethod]
    public void AddKnownTechType_CompletesTheScannerEntriesOfTheBlueprint()
    {
        NitroxTechType blueprint = new("Seamoth");
        pdaManager.AddScannedFragment(fragment, 3, out _);

        pdaManager.AddKnownTechType(blueprint, [fragment, otherFragment]);

        InitialPDAData data = pdaManager.GetInitialPDAData();
        data.ScannerPartial.Should().BeEmpty();
        data.ScannerComplete.Should().BeEquivalentTo([fragment, otherFragment]);
        data.KnownTechTypes.Should().Equal(blueprint);
    }
}
