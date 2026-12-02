using System.Reflection;
using NitroxClient.GameLogic.FMOD;

namespace Nitrox.Test.Client.GameLogic.FMOD;

[TestClass]
public sealed class VFXStopBroadcastTest
{
    private const string STOP = "Stop";

    [TestMethod]
    public void AMethodWithoutParametersReceivesTheMessage()
    {
        MethodInfo? receiver = VFXStopBroadcast.GetReceiver(typeof(StopsItself), STOP);

        receiver.Should().NotBeNull();
        receiver!.DeclaringType.Should().Be(typeof(StopsItself));
    }

    [TestMethod]
    public void APrivateMethodOfABaseTypeReceivesTheMessage()
    {
        MethodInfo? receiver = VFXStopBroadcast.GetReceiver(typeof(InheritsStop), STOP);

        receiver.Should().NotBeNull();
        receiver!.DeclaringType.Should().Be(typeof(StopsItself));
    }

    [TestMethod]
    public void AMethodThatNeedsAParameterDoesNotReceiveTheMessage()
    {
        VFXStopBroadcast.GetReceiver(typeof(StopsWithMode), STOP).Should().BeNull();
    }

    [TestMethod]
    public void AMethodWithParametersInTheTypeItselfHidesTheBaseMethod()
    {
        VFXStopBroadcast.GetReceiver(typeof(HidesStopWithMode), STOP).Should().BeNull();
    }

    [TestMethod]
    public void AnOverloadWithoutParametersIsPreferred()
    {
        MethodInfo? receiver = VFXStopBroadcast.GetReceiver(typeof(StopsBothWays), STOP);

        receiver.Should().NotBeNull();
        receiver!.GetParameters().Should().BeEmpty();
    }

    [TestMethod]
    public void ATypeWithoutTheMethodHasNoReceiver()
    {
        VFXStopBroadcast.GetReceiver(typeof(object), STOP).Should().BeNull();
    }

    private class StopsItself
    {
        public bool Stopped { get; private set; }

        private void Stop() => Stopped = true;
    }

    private class InheritsStop : StopsItself;

    private class StopsWithMode
    {
        public void Stop(int mode) { }
    }

    private class HidesStopWithMode : StopsItself
    {
        public void Stop(int mode) { }
    }

    private class StopsBothWays
    {
        public void Stop(int mode) { }

        public void Stop() { }
    }
}
