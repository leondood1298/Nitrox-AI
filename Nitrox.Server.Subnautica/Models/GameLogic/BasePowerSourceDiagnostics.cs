using System.Collections.Generic;
using Nitrox.Model.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <param name="SinceLastUpdate">An owner reports at least every thirty seconds, so a larger value means its simulation of the source is not running.</param>
internal readonly record struct BasePowerSourceDiagnostics(
    SessionId? LastOwner,
    TimeSpan? SinceLastUpdate,
    long AcceptedUpdates,
    long RejectedUpdates,
    string? LastRejection,
    IReadOnlyList<BasePowerConsumerDiagnostics> Consumers,
    long HandBacks = 0);
