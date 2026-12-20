using System;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;
using Newtonsoft.Json;

namespace ChatSystem.Server.Services;

/// <summary>
/// Khi 1 cuoc goi ket thuc, ghi 1 tin nhan "Cuoc goi ..." (Type = CallLog) vao doan chat / nhom va day cho cac ben dang online
/// de dong thoi gian xuat hien ngay trong khung chat (cuoc goi nho, bi tu choi, da noi chuyen kem thoi luong...).
/// Nguoi khoi xuong cuoc goi la "nguoi gui" tin nhan nen moi ben tu suy ra cach hien thi theo goc nhin cua minh.
/// </summary>
public sealed class CallLogService
{
    private readonly MessageRepository _messages;
    private readonly GroupRepository _groups;
    private readonly TcpServerHost _host;

    public CallLogService(MessageRepository messages, GroupRepository groups, TcpServerHost host)
    {
        _messages = messages;
        _groups = groups;
        _host = host;
    }

    public async Task WriteAsync(CallSession call, string result, int seconds)
    {
        try
        {
            var log = new CallLogDto
            {
                Video = call.Video, IsGroup = call.IsGroup, Result = result,
                Seconds = Math.Max(0, seconds), GroupName = call.GroupName
            };
            string json = JsonConvert.SerializeObject(log);
            DateTime now = DateTime.UtcNow;

            if (call.IsGroup)
            {
                long id = await _groups.InsertMessageAsync(call.GroupId, call.StarterId, json, ChatMessageTypes.CallLog, now);
                var packet = Packet.FromObject(CommandCodes.Group_Message, new ChatMessageDto
                {
                    MessageId = id, FromUserId = call.StarterId, ToUserId = 0, GroupId = call.GroupId,
                    SenderName = call.StarterName, Text = json, Type = ChatMessageTypes.CallLog, SentAt = now
                });
                foreach (int uid in await _groups.GetMemberIdsAsync(call.GroupId))
                    await _host.Sessions.SendToUserAsync(uid, packet);
            }
            else
            {
                long id = await _messages.InsertAsync(call.StarterId, call.DirectPeerId, json, 0, now,
                    ChatMessageTypes.CallLog);
                var packet = Packet.FromObject(CommandCodes.Chat_Text, new ChatMessageDto
                {
                    MessageId = id, FromUserId = call.StarterId, ToUserId = call.DirectPeerId,
                    Text = json, Type = ChatMessageTypes.CallLog, SentAt = now
                });
                await _host.Sessions.SendToUserAsync(call.StarterId, packet);
                await _host.Sessions.SendToUserAsync(call.DirectPeerId, packet);
            }
        }
        catch (Exception ex)
        {
            _host.Log.Warn($"Không ghi được nhật ký cuộc gọi vào khung chat: {ex.Message}");
        }
    }
}
