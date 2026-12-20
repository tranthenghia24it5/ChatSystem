using System.Text;
using Newtonsoft.Json;

namespace ChatSystem.Shared.Protocol;

/// <summary>Ma lenh dung chung cho Client va Server.</summary>
public static class CommandCodes
{
    public const ushort Auth_Register = 0x0001;
    public const ushort Auth_Login = 0x0002;
    public const ushort Auth_Logout = 0x0003;

    public const ushort Chat_Text = 0x0010;        // Client->Server: gui | Server->Client: tin den
    public const ushort Chat_Typing = 0x0011;      // hai chieu: dang go
    public const ushort Chat_Reaction = 0x0012;
    public const ushort Chat_RecallMessage = 0x0013;
    public const ushort Chat_History = 0x0014;     // request/response: lich su 1-1
    public const ushort Chat_Status = 0x0015;      // Server->Client: ack da gui / da xem
    public const ushort Chat_MarkSeen = 0x0016;    // Client->Server: toi da doc
    public const ushort Chat_RecallNotify = 0x0017;    // Server->Client: mot tin da bi nguoi gui thu hoi
    public const ushort Chat_ReactionNotify = 0x0018;  // Server->Client: reaction cua mot tin vua doi
    public const ushort Chat_DeleteMessage = 0x0019;   // request/response: xoa tin phia minh
    public const ushort Chat_Translate = 0x001A;       // request/response: dich 1 tin nhan nhan duoc
    public const ushort Chat_SearchMessages = 0x001B;  // request/response: tim tin trong hoi thoai
    public const ushort Chat_ForwardMessage = 0x001C;  // request/response: chuyen tiep tin nhan

    public const ushort File_Transfer_Start = 0x0020;
    public const ushort File_Transfer_Chunk = 0x0021;     // Client->Server: [16B UploadId][du lieu]
    public const ushort File_Download = 0x0022;           // request/response: xin tai file / anh thu nho
    public const ushort File_Download_Chunk = 0x0023;     // Server->Client: [16B TransferId][du lieu]

    public const ushort Call_Request = 0x0030;
    public const ushort Call_Response = 0x0031;
    public const ushort Call_Stream_Data = 0x0032;

    public const ushort Post_Create = 0x00B0;           // request/response: dang bai len trang ca nhan
    public const ushort Post_List = 0x00B1;             // request/response: bai viet cua 1 nguoi (co phan trang)
    public const ushort Post_Delete = 0x00B2;           // request/response: xoa bai cua minh
    public const ushort Post_React = 0x00B3;            // request/response: tha / doi / go cam xuc tren bai
    public const ushort Post_Image = 0x00B4;            // request/response: lay anh cua bai viet

    public const ushort Profile_Get = 0x00A0;           // request/response: xem trang ca nhan
    public const ushort Profile_Update = 0x00A1;        // request/response: sua ten, gioi thieu, gioi tinh, ngay sinh, SDT
    public const ushort Profile_SetAvatar = 0x00A2;     // request/response: doi anh dai dien
    public const ushort Profile_Avatars = 0x00A3;       // request/response: lay anh dai dien cua nhieu nguoi (co phien ban)
    public const ushort Profile_ChangePassword = 0x00A4; // request/response: doi mat khau
    public const ushort Profile_Changed = 0x00A5;       // Server->Client: ban be vua doi ten / anh / gioi thieu
    public const ushort Profile_RemoveAvatar = 0x00A6;  // request/response: xoa anh dai dien

    public const ushort Group_Create = 0x0060;       // request/response: tao nhom
    public const ushort Group_List = 0x0061;         // request/response: cac nhom cua toi
    public const ushort Group_Send = 0x0062;         // Client->Server: gui tin vao nhom (ack bang Chat_Status)
    public const ushort Group_Message = 0x0063;      // Server->Client: tin nhom den
    public const ushort Group_History = 0x0064;      // request/response: lich su nhom
    public const ushort Group_Members = 0x0065;      // request/response: thanh vien nhom
    public const ushort Group_Leave = 0x0066;        // request/response: roi nhom
    public const ushort Group_AddMembers = 0x0067;   // request/response: them thanh vien (truong nhom)
    public const ushort Group_Notify = 0x0068;       // Server->Client: nhom moi / doi / giai tan / bi xoa khoi nhom
    public const ushort Group_Recall = 0x0069;       // request/response: thu hoi tin trong nhom
    public const ushort Group_Delete = 0x006A;       // request/response: xoa tin phia minh trong nhom
    public const ushort Group_React = 0x006B;        // request/response: tha cam xuc tin nhom
    public const ushort Group_RecallNotify = 0x006C; // Server->Client: tin nhom bi thu hoi (PeerUserId = -GroupId)
    public const ushort Group_ReactionNotify = 0x006D; // Server->Client: reaction tin nhom doi (PeerUserId = -GroupId)
    public const ushort Group_Typing = 0x006E;       // hai chieu: dang go trong nhom
    public const ushort Group_MarkRead = 0x006F;     // Client->Server: da doc nhom (luu vao DB)
    public const ushort Group_SetRole = 0x0070;      // request/response: bo nhiem / go quan tri vien
    public const ushort Group_SetApproval = 0x0071;  // request/response: bat / tat phe duyet thanh vien moi
    public const ushort Group_Requests = 0x0072;     // request/response: yeu cau them thanh vien dang cho duyet
    public const ushort Group_Respond = 0x0073;      // request/response: duyet / tu choi yeu cau
    public const ushort Group_Rename = 0x0074;       // request/response: doi ten nhom
    public const ushort Group_RemoveMember = 0x0075; // request/response: moi quan tri vien go thanh vien
    public const ushort Group_SearchMessages = 0x0076; // request/response: tim tin trong nhom

    public const ushort Friend_Search = 0x0050;    // request/response
    public const ushort Friend_Request = 0x0051;   // request/response: gui loi moi
    public const ushort Friend_Respond = 0x0052;   // request/response: chap nhan / tu choi
    public const ushort Friend_List = 0x0053;      // request/response: ban be + loi moi
    public const ushort Friend_Notify = 0x0055;    // Server->Client: co loi moi / da thanh ban
    public const ushort Presence_Update = 0x0056;  // Server->Client: ban online/offline
    public const ushort Friend_SetNickname = 0x0057; // request/response: dat/xoa biet danh (chi minh thay)

    public const ushort Admin_WordFilter = 0x0080;
    public const ushort Admin_BroadcastNotification = 0x0090;
    public const ushort Admin_ForceLogout = 0x9999;

    public const ushort Error = 0x00FF;
}

/// <summary>
/// Mot goi tin: [Command 2B][Length 4B][Payload].
/// Payload la UTF-8 JSON hoac byte[] tho (file chunk, audio, video).
/// </summary>
public sealed class Packet
{
    public ushort Command { get; }
    public byte[] Payload { get; }

    public Packet(ushort command, byte[]? payload = null)
    {
        Command = command;
        Payload = payload ?? Array.Empty<byte>();
    }

    public static Packet FromObject(ushort command, object data)
        => new(command, Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(data)));

    public static Packet FromText(ushort command, string text)
        => new(command, Encoding.UTF8.GetBytes(text));

    public string GetText() => Encoding.UTF8.GetString(Payload);

    public T? GetObject<T>() => JsonConvert.DeserializeObject<T>(GetText());

    public override string ToString() => $"Packet(0x{Command:X4}, {Payload.Length} bytes)";
}