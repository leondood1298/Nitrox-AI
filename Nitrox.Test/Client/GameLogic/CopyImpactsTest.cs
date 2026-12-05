using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public class CopyImpactsTest
{
    private const int DEALER = 1;
    private const int COPY = 2;

    [TestMethod]
    public void IsNewContact_PushAgainstACopy_OnlyTheFirstContactCounts()
    {
        CopyImpacts impacts = new();
        float[] contactTimes = [10f, 10.06f, 10.2f, 10.26f, 10.4f, 11.3f, 12.2f];

        bool[] counted = contactTimes.Select(time => impacts.IsNewContact(DEALER, COPY, time)).ToArray();

        counted.Should().Equal(true, false, false, false, false, false, false);
    }

    [TestMethod]
    public void IsNewContact_RamAfterTheGap_Counts()
    {
        CopyImpacts impacts = new();
        impacts.IsNewContact(DEALER, COPY, 10f);

        impacts.IsNewContact(DEALER, COPY, 10f + CopyImpacts.NEW_CONTACT_GAP).Should().BeTrue();
    }

    [TestMethod]
    public void IsNewContact_AnotherDealerOrCopy_CountsOnItsOwn()
    {
        CopyImpacts impacts = new();
        impacts.IsNewContact(DEALER, COPY, 10f);

        impacts.IsNewContact(DEALER + 10, COPY, 10.1f).Should().BeTrue();
        impacts.IsNewContact(DEALER, COPY + 10, 10.1f).Should().BeTrue();
        impacts.IsNewContact(DEALER, COPY, 10.1f).Should().BeFalse();
    }
}
