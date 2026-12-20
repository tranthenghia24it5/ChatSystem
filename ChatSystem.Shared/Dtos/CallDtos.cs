using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace ChatSystem.Shared.Dtos;

/// <summary>
/// Hanh dong bao hieu cuoc goi (di qua socket CHINH bang Call_Request / Call_Response).
/// Client xu ly ca hai ma lenh nhu nhau; Server day invite / cancel bang Call_Request, con lai bang Call_Response.
/// </summary>
public static class CallActions
{
    public const string Invite = "invite";     // Client->Server: goi (hoac tham gia cuoc goi nhom dang co) | Server->Client: co cuoc goi den
    public const string Cancel = "cancel";     // nguoi goi huy khi chua ai nghe | Server->Client: cuoc goi nho
    public const string Accept = "accept";     // nguoi nhan bam Nghe / Tham gia
    public const string Reject = "reject";     // nguoi nhan tu choi
    public const string Busy = "busy";         // nguoi nhan dang ban (tu dong tu choi)
    public const string End = "end";           // roi / ket thuc cuoc goi dang dien ra
    public const string Ringing = "ringing";   // Server->nguoi goi: dang do chuong
    public const string Offline = "offline";   // Server->nguoi goi: nguoi kia khong online
    public const string Timeout = "timeout";   // Server->nguoi goi: khong ai nghe may / tham gia
    public const string Ready = "ready";       // Server->nguoi vua vao cuoc goi: kem thong tin ket noi media + danh sach nguoi dang trong cuoc goi
    public const string Joined = "joined";     // Server->cac nguoi dang trong cuoc goi nhom: co nguoi vua vao
    public const string Left = "left";         // Server->cac nguoi dang trong cuoc goi nhom: co nguoi vua roi
    public const string Error = "error";
}

public sealed class CallParticipantDto
{
    public int UserId { get; set; }
    public string Name { get; set; } = "";
}

/// <summary>
/// Mot thong diep bao hieu. Cuoc goi 1-1: PeerUserId = nguoi con lai. Cuoc goi nhom: GroupId > 0,
/// PeerUserId = nguoi khoi xuong cuoc goi.
/// </summary>
public sealed class CallSignalDto
{
    public string Action { get; set; } = "";
    public string CallId { get; set; } = "";       // Guid dang "N"
    public int PeerUserId { get; set; }
    public string PeerName { get; set; } = "";
    public bool Video { get; set; }
    public string Message { get; set; } = "";

    public int GroupId { get; set; }               // > 0: cuoc goi nhom
    public string GroupName { get; set; } = "";
    public int ParticipantId { get; set; }         // joined / left: nguoi vua vao / roi
    public string ParticipantName { get; set; } = "";

    // Chi co trong Ready: Client mo them 1 socket TCP RIENG toi MediaPort de gui / nhan am thanh + hinh anh
    public string MediaToken { get; set; } = "";   // Guid dang "N", rieng cho moi nguoi
    public int MediaPort { get; set; }
    public List<CallParticipantDto> Participants { get; set; } = new();   // nhung nguoi KHAC dang trong cuoc goi
}

/// <summary>
/// Frame tren socket media (cung dinh dang Packet: ma lenh Call_Stream_Data).
///  Client -> Server:  [1 byte loai][du lieu]
///  Server -> Client:  [1 byte loai][UserId nguoi gui, 4 byte big-endian][du lieu]   (de gop nhieu nguoi trong cuoc goi nhom)
/// Hello (Client->Server): [0][CallId 16B][Token 16B]. Audio: PCM 16-bit mono. Video: anh JPEG.
/// </summary>
public static class MediaKinds
{
    public const byte Hello = 0;
    public const byte Audio = 1;
    public const byte Video = 2;
}

public static class CallAudio
{
    public const int SampleRate = 16000;   // 16 kHz, 16-bit, mono = 32 KB/s
    public const int Bits = 16;
    public const int Channels = 1;
    public const int FrameMs = 20;         // 1 frame = 20 ms = 640 byte (nho de khu vong va giam tre)
}

public static class CallVideo
{
    public const int Width = 320;
    public const int Height = 240;
    public const int FramesPerSecond = 12;
    public const int JpegQuality = 60;
}

// ====================================================================== NHAT KY CUOC GOI
/// <summary>Noi dung (JSON) cua tin nhan Type = CallLog.</summary>
public sealed class CallLogDto
{
    public bool Video { get; set; }
    public bool IsGroup { get; set; }
    public string Result { get; set; } = CallLogResults.Ended;
    public int Seconds { get; set; }
    public string GroupName { get; set; } = "";
}

public static class CallLogResults
{
    public const string Ended = "ended";           // da noi chuyen (kem thoi luong)
    public const string Cancelled = "cancelled";   // nguoi goi huy truoc khi ai nghe
    public const string NoAnswer = "no_answer";    // het gio ma khong ai nghe
    public const string Declined = "declined";     // nguoi nhan tu choi
    public const string Busy = "busy";             // nguoi nhan dang ban
    public const string Missed = "missed";         // cuoc goi nhom ma khong ai tham gia
}

/// <summary>Cach hien thi dong nhat ky cuoc goi, tinh theo goc nhin nguoi xem (nguoi goi hay nguoi nhan).</summary>
public static class CallLogFormatter
{
    public static CallLogDto? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonConvert.DeserializeObject<CallLogDto>(json); }
        catch (JsonException) { return null; }
    }

    private static string Kind(CallLogDto l) => l.IsGroup ? "Cuộc gọi nhóm" : l.Video ? "Cuộc gọi video" : "Cuộc gọi thoại";

    public static string Duration(int seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss");
    }

    /// <summary>Cuoc goi nho: nguoi nhan khong nghe duoc (khong tinh nguoi tu tay tu choi).</summary>
    public static bool IsMissedFor(CallLogDto l, bool viewerIsCaller)
        => !viewerIsCaller && l.Result is CallLogResults.Cancelled or CallLogResults.NoAnswer
                                         or CallLogResults.Busy or CallLogResults.Missed;

    public static string Describe(CallLogDto l, bool viewerIsCaller)
    {
        string kind = Kind(l);
        string missed = l.IsGroup ? "Cuộc gọi nhóm nhỡ" : l.Video ? "Cuộc gọi video nhỡ" : "Cuộc gọi thoại nhỡ";

        return l.Result switch
        {
            CallLogResults.Ended => $"{kind} · {Duration(l.Seconds)}",
            CallLogResults.Cancelled => viewerIsCaller ? "Bạn đã hủy cuộc gọi" : missed,
            CallLogResults.NoAnswer => viewerIsCaller ? "Không có người trả lời" : missed,
            CallLogResults.Busy => viewerIsCaller ? "Người nhận đang bận" : missed,
            CallLogResults.Declined => viewerIsCaller ? "Cuộc gọi bị từ chối" : "Bạn đã từ chối cuộc gọi",
            CallLogResults.Missed => viewerIsCaller ? "Không có ai tham gia" : missed,
            _ => kind
        };
    }

    /// <summary>Dong xem truoc trong danh sach doan chat.</summary>
    public static string Preview(string? json, bool viewerIsCaller)
    {
        var l = TryParse(json);
        return l == null ? "Cuộc gọi" : Describe(l, viewerIsCaller);
    }
}
