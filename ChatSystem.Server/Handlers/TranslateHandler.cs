using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ChatSystem.Server.Core;
using ChatSystem.Server.Data.Repositories;
using ChatSystem.Server.Services;
using ChatSystem.Shared.Dtos;
using ChatSystem.Shared.Protocol;
using Newtonsoft.Json;

namespace ChatSystem.Server.Handlers;

/// <summary>
/// Dich tin nhan: Client gui MessageId, Server kiem tra quyen, lay noi dung tu DB, goi dich vu dich
/// roi tra ban dich ve (lam sach tu cam). Khong luu ban dich, khong gui cho nguoi kia.
/// </summary>
public sealed class TranslateHandler
{
    private static readonly Regex LangRegex = new("^[a-zA-Z]{2,3}(-[a-zA-Z]{2,4})?$", RegexOptions.Compiled);

    private readonly MessageRepository _messages;
    private readonly GroupRepository _groups;
    private readonly TranslationService _translator;
    private readonly WordFilterService _filter;
    private readonly TcpServerHost _host;

    public TranslateHandler(MessageRepository messages, GroupRepository groups, TranslationService translator,
        WordFilterService filter, TcpServerHost host)
    {
        _groups = groups;
        _messages = messages;
        _translator = translator;
        _filter = filter;
        _host = host;
    }

    public void RegisterRoutes()
        => _host.Router.Register(CommandCodes.Chat_Translate, HandleAsync);

    private async Task HandleAsync(ClientSession s, Packet p)
    {
        int me = s.UserId!.Value;
        var req = TryParse<TranslateRequest>(p);
        string target = (req?.TargetLang ?? "").Trim();

        if (req == null || !LangRegex.IsMatch(target))
        { await Fail(s, p.Command, req?.MessageId ?? 0, "Ngôn ngữ dịch không hợp lệ."); return; }

        // Tin chat 1-1 (minh la nguoi nhan) hoac tin nhom (minh la thanh vien, khong phai nguoi gui)
        long messageId; int recalled, msgType; string? content;
        var info = await _messages.GetInfoAsync(req.MessageId);
        if (info != null)
        {
            if (info.ReceiverId != me)
            { await Fail(s, p.Command, req.MessageId, "Chỉ dịch được tin nhắn bạn nhận."); return; }
            (messageId, recalled, msgType, content) = (info.Id, info.IsRecalled, info.MessageType, info.Content);
        }
        else
        {
            var g = await _groups.GetMessageAsync(req.MessageId);
            if (g == null || g.SenderId == me || !await _groups.IsMemberAsync(g.GroupId, me))
            { await Fail(s, p.Command, req.MessageId, "Chỉ dịch được tin nhắn bạn nhận."); return; }
            (messageId, recalled, msgType, content) = (g.Id, g.IsRecalled, g.MessageType, g.Content);
        }

        if (recalled != 0)
        { await Fail(s, p.Command, req.MessageId, "Tin nhắn đã bị thu hồi."); return; }
        if (msgType != ChatMessageTypes.Text || string.IsNullOrWhiteSpace(content))
        { await Fail(s, p.Command, req.MessageId, "Tin nhắn này không có nội dung chữ để dịch."); return; }

        var result = await _translator.TranslateAsync(content, target);
        if (result == null)
        { await Fail(s, p.Command, req.MessageId, "Dịch vụ dịch hiện không khả dụng, vui lòng thử lại."); return; }

        await s.SendAsync(Packet.FromObject(p.Command, new TranslateResponse
        {
            Success = true,
            MessageId = messageId,
            TranslatedText = _filter.Filter(result.Text),   // ban dich cung bi che tu cam
            SourceLang = result.SourceLang,
            TargetLang = target
        }));
    }

    private static Task Fail(ClientSession s, ushort command, long messageId, string message)
        => s.SendAsync(Packet.FromObject(command,
            new TranslateResponse { Success = false, Message = message, MessageId = messageId }));

    private static T? TryParse<T>(Packet p) where T : class
    {
        try { return p.GetObject<T>(); }
        catch (JsonException) { return null; }
    }
}
