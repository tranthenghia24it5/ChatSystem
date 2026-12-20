using System;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;

namespace ChatSystem.Server.Services;

/// <summary>Bao cho BAN BE dang online biet khi mot nguoi online/offline.</summary>
public sealed class PresenceService
{
    private readonly FriendRepository _friends;
    private readonly TcpServerHost _host;

    public PresenceService(FriendRepository friends, TcpServerHost host)
    {
        _friends = friends;
        _host = host;
    }

    public async Task BroadcastAsync(int userId, bool online)
    {
        var friendIds = await _friends.GetFriendIdsAsync(userId);
        var packet = Packet.FromObject(CommandCodes.Presence_Update,
            new PresenceDto { UserId = userId, IsOnline = online });

        foreach (int id in friendIds)
            await _host.Sessions.SendToUserAsync(id, packet);
    }
}