using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Server.Services;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Helpers;
using ChatSystem.Shared.Protocol;
using Newtonsoft.Json;

namespace ChatSystem.Server.Handlers;

/// <summary>
/// Trang ca nhan: xem ho so (ban be moi thay ngay sinh / SDT), sua ho so, doi / xoa anh dai dien,
/// lay anh dai dien theo lo (co phien ban de khong tai lai), doi mat khau.
/// Moi thay doi hien thi (ten, anh) duoc day cho ban be dang online bang Profile_Changed.
/// </summary>
public sealed class ProfileHandler
{
    private const int MaxAvatarBatch = 40;
    private static readonly Regex PhoneRegex = new(@"^[0-9+\-\s().]{6,20}$", RegexOptions.Compiled);

    private readonly ProfileRepository _profiles;
    private readonly FriendRepository _friends;
    private readonly WordFilterService _filter;
    private readonly FileStorageService _storage;
    private readonly GroupRepository _groups;
    private readonly TcpServerHost _host;

    public ProfileHandler(ProfileRepository profiles, FriendRepository friends, WordFilterService filter,
        FileStorageService storage, GroupRepository groups, TcpServerHost host)
    {
        _groups = groups;
        _profiles = profiles;
        _friends = friends;
        _filter = filter;
        _storage = storage;
        _host = host;
    }

    public void RegisterRoutes()
    {
        var r = _host.Router;
        r.Register(CommandCodes.Profile_Get, HandleGetAsync);
        r.Register(CommandCodes.Profile_Update, HandleUpdateAsync);
        r.Register(CommandCodes.Profile_SetAvatar, HandleSetAvatarAsync);
        r.Register(CommandCodes.Profile_RemoveAvatar, HandleRemoveAvatarAsync);
        r.Register(CommandCodes.Profile_Avatars, HandleAvatarsAsync);
        r.Register(CommandCodes.Profile_ChangePassword, HandleChangePasswordAsync);
    }

    private string AvatarDir => Path.Combine(_storage.Root, "avatars");

    // --------------------------------------------------------------------- GET
    private async Task HandleGetAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ProfileRequest>(p);
        int target = req == null || req.UserId <= 0 ? me : req.UserId;

        var row = await _profiles.GetAsync(target);
        if (row == null) { await Fail(s, p.Command, "Không tìm thấy người dùng."); return; }

        bool self = target == me;
        bool friend = self || await _friends.AreFriendsAsync(me, target);

        var dto = new ProfileDto
        {
            UserId = row.Id, Username = row.Username, DisplayName = row.DisplayName, Bio = row.Bio ?? "",
            Gender = row.Gender, AvatarVersion = row.AvatarVersion,
            CreatedAt = DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc),
            LastSeenAt = row.LastSeenAt.HasValue ? DateTime.SpecifyKind(row.LastSeenAt.Value, DateTimeKind.Utc) : null,
            IsOnline = row.IsOnline != 0 || _host.Sessions.IsOnline(row.Id),
            IsSelf = self, IsFriend = friend && !self,
            FriendCount = await _profiles.CountFriendsAsync(target),
            MutualFriends = self ? 0 : await _profiles.CountMutualFriendsAsync(me, target)
        };

        if (friend)                                   // thong tin rieng tu chi chu nhan + ban be thay
        {
            dto.BirthDate = row.BirthDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            dto.Phone = row.Phone;
        }
        if (self) dto.GroupCount = await _profiles.CountGroupsAsync(target);

        await s.SendAsync(Packet.FromObject(p.Command, new ProfileResponse { Success = true, Profile = dto }));
    }

    // ------------------------------------------------------------------ UPDATE
    private async Task HandleUpdateAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ProfileUpdateRequest>(p);
        if (req == null) { await Fail(s, p.Command, "Dữ liệu không hợp lệ."); return; }

        string name = (req.DisplayName ?? "").Trim();
        string bio = (req.Bio ?? "").Trim();
        string? phone = string.IsNullOrWhiteSpace(req.Phone) ? null : req.Phone.Trim();

        if (name.Length == 0 || name.Length > ProfileLimits.MaxDisplayName)
        { await Fail(s, p.Command, $"Tên hiển thị phải từ 1 đến {ProfileLimits.MaxDisplayName} ký tự."); return; }
        if (bio.Length > ProfileLimits.MaxBio)
        { await Fail(s, p.Command, $"Giới thiệu tối đa {ProfileLimits.MaxBio} ký tự."); return; }
        if (req.Gender < Genders.Unspecified || req.Gender > Genders.Other)
        { await Fail(s, p.Command, "Giới tính không hợp lệ."); return; }
        if (phone != null && !PhoneRegex.IsMatch(phone))
        { await Fail(s, p.Command, "Số điện thoại không hợp lệ."); return; }

        DateTime? birth = null;
        if (!string.IsNullOrWhiteSpace(req.BirthDate))
        {
            if (!DateTime.TryParseExact(req.BirthDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var b)
                || b > DateTime.UtcNow.Date || b < DateTime.UtcNow.Date.AddYears(-120))
            { await Fail(s, p.Command, "Ngày sinh không hợp lệ."); return; }
            birth = b.Date;
        }

        // Ten / gioi thieu chua tu cam (theo bo loc Admin) bi tu choi thay vi bi che *** de khong ra ten la
        if (_filter.Filter(name) != name || _filter.Filter(bio) != bio)
        { await Fail(s, p.Command, "Nội dung chứa từ không phù hợp."); return; }

        await _profiles.UpdateAsync(me, name, bio, req.Gender, birth, phone);
        _host.Log.Info($"{s.Username} cập nhật trang cá nhân.");

        await NotifyFriendsAsync(me);
        await SendOwnProfileAsync(s, p.Command, me);
    }

    // ------------------------------------------------------------------ AVATAR
    private async Task HandleSetAvatarAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<AvatarUploadRequest>(p);
        byte[]? jpeg = req == null ? null : AvatarProcessor.Normalize(req.Data);
        if (jpeg == null) { await Fail(s, p.Command, "Ảnh không hợp lệ hoặc quá lớn (tối đa 1 MB)."); return; }

        if (req!.GroupId > 0) { await SetGroupAvatarAsync(s, p, me, req.GroupId, jpeg); return; }

        Directory.CreateDirectory(AvatarDir);
        var old = await _profiles.GetAsync(me);

        // Ten file chua so phien ban: Client cache theo phien ban nen khong bao gio nhin thay anh cu
        string name = $"{me}_{Guid.NewGuid():N}.jpg";
        await File.WriteAllBytesAsync(Path.Combine(AvatarDir, name), jpeg);
        await _profiles.SetAvatarAsync(me, "avatars/" + name);
        DeleteAvatarFile(old?.AvatarPath);

        _host.Log.Info($"{s.Username} đổi ảnh đại diện.");
        await NotifyFriendsAsync(me);
        await SendOwnProfileAsync(s, p.Command, me);
    }

    private async Task HandleRemoveAvatarAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var remove = TryParse<RemoveAvatarRequest>(p);
        if (remove != null && remove.GroupId > 0) { await RemoveGroupAvatarAsync(s, p, me, remove.GroupId); return; }

        var old = await _profiles.GetAsync(me);
        await _profiles.SetAvatarAsync(me, null);
        DeleteAvatarFile(old?.AvatarPath);

        await NotifyFriendsAsync(me);
        await SendOwnProfileAsync(s, p.Command, me);
    }

    /// <summary>Lay anh theo lo: Client gui (UserId, phien ban dang co); chi nhung anh moi hon moi kem du lieu.</summary>
    private async Task HandleAvatarsAsync(ClientSession s, Packet p)
    {
        var req = TryParse<AvatarsRequest>(p);
        if (req == null)
        {
            await s.SendAsync(Packet.FromObject(p.Command, new AvatarsResponse { Success = false, Message = "Dữ liệu không hợp lệ." }));
            return;
        }

        int me = s.UserId!.Value;
        var items = req.Items.Take(MaxAvatarBatch).ToList();
        var rows = (await _profiles.GetAvatarsAsync(items.Where(i => i.UserId > 0).Select(i => i.UserId))).ToDictionary(r => r.Id);
        // Id am = anh nhom: chi thanh vien cua nhom do moi lay duoc
        var groupRows = (await _profiles.GetGroupAvatarsAsync(items.Where(i => i.UserId < 0).Select(i => -i.UserId))).ToDictionary(r => r.Id);
        var result = new AvatarsResponse { Success = true };

        foreach (var item in items)
        {
            AvatarRow? row;
            int key = item.UserId;
            if (key < 0)
            {
                if (!groupRows.TryGetValue(-key, out row) || !await _groups.IsMemberAsync(-key, me)) continue;
            }
            else if (!rows.TryGetValue(key, out row)) continue;

            var dto = new AvatarItemDto { UserId = key, Version = row.Version, HasAvatar = !string.IsNullOrEmpty(row.AvatarPath) };
            if (item.KnownVersion == row.Version) dto.NotModified = true;
            else if (dto.HasAvatar)
            {
                try { dto.Data = await File.ReadAllBytesAsync(ResolveAvatar(row.AvatarPath!)); }
                catch (Exception) { dto.HasAvatar = false; }          // file bi mat: coi nhu chua co anh
            }
            result.Items.Add(dto);
        }

        await s.SendAsync(Packet.FromObject(p.Command, result));
    }

    // ------------------------------------------------------------- ANH CUA NHOM
    /// <summary>Doi anh nhom: truong nhom hoac quan tri vien. Bao cho moi thanh vien (UserId am trong Profile_Changed).</summary>
    private async Task SetGroupAvatarAsync(ClientSession s, Packet p, int me, int groupId, byte[] jpeg)
    {
        if (await _groups.GetRoleAsync(groupId, me) < GroupRoles.Admin)
        { await Fail(s, p.Command, "Chỉ trưởng nhóm hoặc quản trị viên mới đổi được ảnh nhóm."); return; }

        Directory.CreateDirectory(AvatarDir);
        var old = (await _profiles.GetGroupAvatarsAsync(new[] { groupId })).FirstOrDefault();

        string name = $"g{groupId}_{Guid.NewGuid():N}.jpg";
        await File.WriteAllBytesAsync(Path.Combine(AvatarDir, name), jpeg);
        int version = await _profiles.SetGroupAvatarAsync(groupId, "avatars/" + name);
        DeleteAvatarFile(old?.AvatarPath);

        _host.Log.Info($"{s.Username} đổi ảnh nhóm #{groupId}.");
        await NotifyGroupAsync(groupId, version);
        await s.SendAsync(Packet.FromObject(p.Command, new ProfileResponse { Success = true, Message = "Đã đổi ảnh nhóm." }));
    }

    private async Task RemoveGroupAvatarAsync(ClientSession s, Packet p, int me, int groupId)
    {
        if (await _groups.GetRoleAsync(groupId, me) < GroupRoles.Admin)
        { await Fail(s, p.Command, "Chỉ trưởng nhóm hoặc quản trị viên mới xóa được ảnh nhóm."); return; }

        var old = (await _profiles.GetGroupAvatarsAsync(new[] { groupId })).FirstOrDefault();
        int version = await _profiles.SetGroupAvatarAsync(groupId, null);
        DeleteAvatarFile(old?.AvatarPath);

        await NotifyGroupAsync(groupId, version);
        await s.SendAsync(Packet.FromObject(p.Command, new ProfileResponse { Success = true, Message = "Đã xóa ảnh nhóm." }));
    }

    private async Task NotifyGroupAsync(int groupId, int version)
    {
        var group = await _groups.GetAsync(groupId);
        var packet = Packet.FromObject(CommandCodes.Profile_Changed,
            new ProfileChangedDto { UserId = -groupId, DisplayName = group?.Name ?? "", AvatarVersion = version });

        foreach (int uid in await _groups.GetMemberIdsAsync(groupId))
            await _host.Sessions.SendToUserAsync(uid, packet);
    }

    // ---------------------------------------------------------------- PASSWORD
    private async Task HandleChangePasswordAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<ChangePasswordRequest>(p);
        if (req == null || !PasswordHasher.IsValidHash(req.OldPasswordHash) || !PasswordHasher.IsValidHash(req.NewPasswordHash))
        { await Fail(s, p.Command, "Dữ liệu không hợp lệ."); return; }

        string? current = await _profiles.GetPasswordHashAsync(me);
        if (current == null || !PasswordHasher.Verify(current, req.OldPasswordHash.ToLowerInvariant()))
        { await Fail(s, p.Command, "Mật khẩu hiện tại không đúng."); return; }

        if (string.Equals(req.OldPasswordHash, req.NewPasswordHash, StringComparison.OrdinalIgnoreCase))
        { await Fail(s, p.Command, "Mật khẩu mới phải khác mật khẩu hiện tại."); return; }

        await _profiles.SetPasswordHashAsync(me, PasswordHasher.Hash(req.NewPasswordHash.ToLowerInvariant()));
        _host.Log.Info($"{s.Username} đã đổi mật khẩu.");
        await s.SendAsync(Packet.FromObject(p.Command, new ProfileResponse { Success = true, Message = "Đã đổi mật khẩu." }));
    }

    // ----------------------------------------------------------------- HELPERS
    private async Task SendOwnProfileAsync(ClientSession s, ushort command, int me)
    {
        var row = await _profiles.GetAsync(me);
        if (row == null) { await Fail(s, command, "Không tìm thấy người dùng."); return; }

        var dto = new ProfileDto
        {
            UserId = row.Id, Username = row.Username, DisplayName = row.DisplayName, Bio = row.Bio ?? "",
            Gender = row.Gender, AvatarVersion = row.AvatarVersion, IsSelf = true, IsOnline = true,
            BirthDate = row.BirthDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Phone = row.Phone,
            CreatedAt = DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc),
            FriendCount = await _profiles.CountFriendsAsync(me), GroupCount = await _profiles.CountGroupsAsync(me)
        };
        await s.SendAsync(Packet.FromObject(command, new ProfileResponse { Success = true, Message = "Đã lưu.", Profile = dto }));
    }

    /// <summary>Bao cho ban be dang online biet ten / anh moi de cap nhat danh sach chat ngay.</summary>
    private async Task NotifyFriendsAsync(int userId)
    {
        var row = await _profiles.GetAsync(userId);
        if (row == null) return;

        var packet = Packet.FromObject(CommandCodes.Profile_Changed,
            new ProfileChangedDto { UserId = userId, DisplayName = row.DisplayName, AvatarVersion = row.AvatarVersion });

        foreach (int friendId in await _friends.GetFriendIdsAsync(userId))
            await _host.Sessions.SendToUserAsync(friendId, packet);
    }

    private string ResolveAvatar(string relative)
    {
        string full = Path.GetFullPath(Path.Combine(_storage.Root, relative));
        if (!full.StartsWith(Path.GetFullPath(AvatarDir), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Duong dan anh khong hop le.");
        return full;
    }

    private void DeleteAvatarFile(string? relative)
    {
        if (string.IsNullOrEmpty(relative)) return;
        try { File.Delete(ResolveAvatar(relative)); } catch { }
    }

    private static Task Fail(ClientSession s, ushort command, string message)
        => s.SendAsync(Packet.FromObject(command, new ProfileResponse { Success = false, Message = message }));

    private static T? TryParse<T>(Packet p) where T : class
    {
        try { return p.GetObject<T>(); }
        catch (JsonException) { return null; }
    }
}
