using System;
using System.Collections.Generic;

namespace ChatSystem.Shared.Dtos;

/// <summary>Loai noi dung cua tin nhan (cot Messages.MessageType).</summary>
public static class ChatMessageTypes
{
    public const int Text = 0;
    public const int Sticker = 1;   // Text chua MA sticker (vd "love"); Client tu ve hinh
    public const int Image = 2;     // Text la JSON FileAttachmentDto (anh, co anh thu nho)
    public const int File = 3;      // Text la JSON FileAttachmentDto (tep bat ky)
    public const int CallLog = 4;   // Text la JSON CallLogDto: dong "Cuoc goi ..." Server tu tao khi cuoc goi ket thuc
    public const int VoiceMessage = 5; // Text la JSON FileAttachmentDto (tep am thanh co the phat trong chat)
}

/// <summary>Cam xuc (reaction) tren 1 tin nhan. None = go cam xuc cua minh.</summary>
public static class ReactionTypes
{
    public const int None = 0;
    public const int Like = 1;
    public const int Heart = 2;
    public const int Haha = 3;
    public const int Wow = 4;
    public const int Sad = 5;
    public const int Angry = 6;

    public static bool IsValid(int type) => type >= Like && type <= Angry;
    public static bool IsValidOrNone(int type) => type == None || IsValid(type);
}

/// <summary>Client -> Server: gui 1 tin. TempId do Client tao de doi chieu ack. Type: xem ChatMessageTypes.</summary>
public sealed class ChatSendDto
{
    public int ToUserId { get; set; }
    public string Text { get; set; } = "";
    public string TempId { get; set; } = "";
    public int Type { get; set; }
    public long? ReplyToMessageId { get; set; }
}

/// <summary>Mot cam xuc: UserId da tha cam xuc Type (1..6) len tin.</summary>
public sealed class ReactionItemDto
{
    public int UserId { get; set; }
    public int Type { get; set; }
}

/// <summary>Status: 0 = Da gui, 1 = Da nhan, 2 = Da xem.</summary>
public sealed class ChatMessageDto
{
    public long MessageId { get; set; }
    public int FromUserId { get; set; }
    public int ToUserId { get; set; }
    public string Text { get; set; } = "";
    public DateTime SentAt { get; set; }             // UTC
    public int Status { get; set; }
    public int Type { get; set; }                    // ChatMessageTypes
    public int GroupId { get; set; }                 // > 0: tin cua nhom (ToUserId = 0)
    public string SenderName { get; set; } = "";     // ten nguoi gui (chat nhom)
    public bool IsRecalled { get; set; }             // true: Text de trong, Client hien "Tin nhan da bi thu hoi"
    public long? ReplyToMessageId { get; set; }
    public string ReplyToText { get; set; } = "";
    public string ReplyToSenderName { get; set; } = "";
    public bool IsForwarded { get; set; }
    public string ForwardedFromSenderName { get; set; } = "";
    public List<ReactionItemDto> Reactions { get; set; } = new();
}

/// <summary>
/// Server -> Client.
/// - Ack tin minh gui: TempId co gia tri, PeerUserId = nguoi nhan, Status 0/1, hoac -1 neu loi.
/// - Da xem: TempId rong, PeerUserId = nguoi vua doc, Status = 2, MessageId = tin lon nhat da doc.
/// </summary>
public sealed class ChatStatusDto
{
    public string? TempId { get; set; }
    public long MessageId { get; set; }
    public int PeerUserId { get; set; }
    public int Status { get; set; }
    public string? Error { get; set; }
}

public sealed class ChatHistoryRequest
{
    public int PeerUserId { get; set; }
    public long? BeforeMessageId { get; set; }
    public int Limit { get; set; } = 50;
}

public sealed class ChatHistoryResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public List<ChatMessageDto> Messages { get; set; } = new();
}

public sealed class MessageSearchRequest
{
    public int PeerUserId { get; set; }
    public int GroupId { get; set; }
    public string Keyword { get; set; } = "";
    public int Limit { get; set; } = 50;
}

public sealed class MessageForwardRequest
{
    public long MessageId { get; set; }
    public int ToUserId { get; set; }
    public int GroupId { get; set; }
}

public sealed class MessageForwardResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public ChatMessageDto? ForwardedMessage { get; set; }
}

public sealed class ChatSeenRequest
{
    public int PeerUserId { get; set; }
}

/// <summary>Client->Server: UserId = nguoi nhan. Server->Client: UserId = nguoi dang go.</summary>
public sealed class ChatTypingDto
{
    public int UserId { get; set; }
    public bool IsTyping { get; set; }
}

/// <summary>Client->Server (Chat_RecallMessage): thu hoi tin cua chinh minh, hai ben deu thay "da bi thu hoi".</summary>
public sealed class ChatRecallRequest
{
    public long MessageId { get; set; }
}

/// <summary>Server->Client (Chat_RecallNotify): PeerUserId = nguoi vua thu hoi tin.</summary>
public sealed class ChatRecallNotifyDto
{
    public long MessageId { get; set; }
    public int PeerUserId { get; set; }
}

/// <summary>Client->Server (Chat_DeleteMessage): chi an tin tren may minh, nguoi kia van thay.</summary>
public sealed class ChatDeleteRequest
{
    public long MessageId { get; set; }
}

/// <summary>Client->Server (Chat_Reaction): Type 1..6 de tha / doi, 0 de go cam xuc cua minh.</summary>
public sealed class ChatReactRequest
{
    public long MessageId { get; set; }
    public int Type { get; set; }
}

/// <summary>
/// Trang thai reaction day du cua 1 tin (de Client thay the, khong cong tru).
/// Phan hoi cho nguoi tha: PeerUserId = nguoi con lai cua hoi thoai.
/// Chat_ReactionNotify gui cho nguoi kia: PeerUserId = nguoi vua tha cam xuc.
/// </summary>
public sealed class ChatReactionDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public long MessageId { get; set; }
    public int PeerUserId { get; set; }
    public List<ReactionItemDto> Reactions { get; set; } = new();
}

public sealed class ForceLogoutDto
{
    public string Reason { get; set; } = "";
}