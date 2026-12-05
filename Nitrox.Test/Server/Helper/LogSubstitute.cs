using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.Core;

namespace Nitrox.Test.Server.Helper;

internal static class LogSubstitute
{
    /// <summary>
    ///     Formats each line during the call: ZLogger returns the state to its pool right after it.
    /// </summary>
    public static ILogger<T> Capturing<T>(List<(LogLevel Level, string Message)> entries)
    {
        ILogger<T> logger = Substitute.For<ILogger<T>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        WhenLogging(logger).Do(call =>
        {
            string message = (string)((Delegate)call[4]).DynamicInvoke(call[2], call[3])!;
            lock (entries)
            {
                entries.Add(((LogLevel)call[0], message));
            }
        });
        return logger;
    }

    public static ILogger<T> Throwing<T>()
    {
        ILogger<T> logger = Substitute.For<ILogger<T>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        WhenLogging(logger).Do(_ => throw new InvalidOperationException("log sink is gone"));
        return logger;
    }

    private static WhenCalled<ILogger<T>> WhenLogging<T>(ILogger<T> logger) =>
        logger.When(log => log.Log(Arg.Any<LogLevel>(), Arg.Any<EventId>(), Arg.Any<Arg.AnyType>(), Arg.Any<Exception?>(), Arg.Any<Func<Arg.AnyType, Exception?, string>>()));
}
