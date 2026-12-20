using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Helpers;
using ChatSystem.Shared.Protocol;

namespace ChatSystem.Server.Services;

/// <summary>Cac thao tac quan tri do Admin bam tren giao dien Server.</summary>
public sealed class AdminService
{
    public const string DefaultPassword = "123456";

    private readonly TcpServerHost _host;
    private readonly UserRepository _users;
    private readonly BlacklistRepository _blacklist;
    private readonly WordFilterService _filter;
    private readonly GroupRepository _groups;

    public AdminService(TcpServerHost host, UserRepository users, BlacklistRepository blacklist,
        WordFilterService filter, GroupRepository groups)
    {
        _groups = groups;
        _host = host;
        _users = users;
        _blacklist = blacklist;
        _filter = filter;
    }

    // ------------------------------------------------------------ KET NOI
    public async Task KickAsync(ClientSession session, string? reason = null)
    {
        string who = session.Describe();
        await session.KickAsync(reason ?? "Bạn đã bị quản trị viên ngắt kết nối.");
        _host.Log.Warn($"Admin đã ngắt kết nối {who}.");
    }

    // ----------------------------------------------------------- NGUOI DUNG
    public async Task SetBannedAsync(int userId, string username, bool banned)
    {
        await _users.SetBannedAsync(userId, banned);

        if (banned)
        {
            if (_host.Sessions.TryGetByUserId(userId, out var session) && session != null)
                await session.KickAsync("Tài khoản của bạn đã bị khóa bởi quản trị viên.");
            _host.Log.Warn($"Admin đã khóa tài khoản {username}.");
        }
        else
        {
            _host.Log.Info($"Admin đã mở khóa tài khoản {username}.");
        }
    }

    public async Task ResetPasswordAsync(int userId, string username)
    {
        await _users.ResetPasswordAsync(userId, PasswordHasher.Hash(PasswordHasher.Sha256Hex(DefaultPassword)));
        _host.Log.Warn($"Admin đã đặt lại mật khẩu của {username} về mặc định.");
    }

    // -------------------------------------------------------------- NHOM CHAT
    /// <summary>
    /// Giai tan nhom: danh dau IsDisbanded roi bao NGAY cho moi thanh vien dang online
    /// (Client go nhom khoi danh sach va hien thong bao). Thanh vien offline thay nhom bien mat o lan dang nhap sau.
    /// </summary>
    public async Task DisbandGroupAsync(int groupId, string groupName)
    {
        var memberIds = await _groups.GetMemberIdsAsync(groupId);
        await _groups.DisbandAsync(groupId);

        var packet = Packet.FromObject(CommandCodes.Group_Notify, new GroupNotifyDto
        {
            Kind = "disbanded",
            GroupId = groupId,
            Message = $"Nhóm \"{groupName}\" đã bị quản trị viên giải tán."
        });
        foreach (int id in memberIds)
            await _host.Sessions.SendToUserAsync(id, packet);

        _host.Log.Warn($"Admin đã giải tán nhóm \"{groupName}\" (#{groupId}, {memberIds.Count} thành viên).");
    }

    // --------------------------------------------------------- THONG BAO
    /// <summary>Gui thong bao toi moi Client dang dang nhap. Tra ve so nguoi nhan du kien.</summary>
    public async Task<int> BroadcastAsync(string message)
    {
        int recipients = _host.Sessions.OnlineUserCount;
        var packet = Packet.FromObject(CommandCodes.Admin_BroadcastNotification,
            new BroadcastDto { Message = message, SentAt = DateTime.UtcNow });

        await _host.Sessions.BroadcastAsync(packet);
        _host.Log.Info($"Admin gửi thông báo toàn hệ thống tới {recipients} người dùng.");
        return recipients;
    }

    // ------------------------------------------------------------- TU CAM
    public Task<List<BlacklistWord>> GetWordsAsync() => _blacklist.GetAllAsync();

    public async Task<bool> AddWordAsync(string word)
    {
        bool added = await _blacklist.AddAsync(word);
        if (added)
        {
            await _filter.ReloadAsync();
            _host.Log.Info($"Admin thêm từ cấm: \"{word}\".");
        }
        return added;
    }

    public async Task RemoveWordAsync(BlacklistWord word)
    {
        await _blacklist.RemoveAsync(word.Id);
        await _filter.ReloadAsync();
        _host.Log.Info($"Admin xóa từ cấm: \"{word.Word}\".");
    }
}
