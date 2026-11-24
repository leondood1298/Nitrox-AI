using System.Net;
using Nitrox.Model.DataStructures.GameLogic;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

internal static class PlayerRanks
{
    /// <summary>
    ///     A granted rank is kept only when the joining client proved the key the name was already tied to, so nobody
    ///     inherits a rank by taking a free name. Localhost admin is added on top and never kept.
    /// </summary>
    public static Perms OnJoin(Player player, Perms defaultPerms, bool localhostIsAdmin, IPAddress? address) =>
        OnJoin(player.IdentityVerifiedThisSession, player.GrantedPermissions, defaultPerms, localhostIsAdmin, address);

    public static Perms OnJoin(bool keyVerified, Perms? granted, Perms defaultPerms, bool localhostIsAdmin, IPAddress? address)
    {
        Perms rank = keyVerified && granted.HasValue ? granted.Value : defaultPerms;
        if (localhostIsAdmin && IsLoopback(address) && rank < Perms.ADMIN)
        {
            rank = Perms.ADMIN;
        }
        return rank;
    }

    // The host's other addresses are also what any player on the same network could appear as
    public static bool IsLoopback(IPAddress? address) => address != null && IPAddress.IsLoopback(address.TryExtractMappedIPv4());

    public static void Grant(Player player, Perms rank)
    {
        player.Permissions = rank;
        player.GrantedPermissions = rank;
    }

    public static void Revoke(Player player, Perms defaultPerms)
    {
        player.GrantedPermissions = null;
        player.Permissions = defaultPerms;
    }

    // The rank goes with the key, since the next client to join with the name may be anyone's
    public static void Untie(Player player)
    {
        player.IdentityPublicKey = null;
        player.GrantedPermissions = null;
    }

    public static bool MayActOn(Perms actor, Perms target) => actor > target;

    public static Perms RankOf(Player player, Perms defaultPerms) => player.IsOnline ? player.Permissions : player.GrantedPermissions ?? defaultPerms;
}
