using System;
using System.Collections.Generic;
using System.Linq;
using ChatSystem.Shared.Dtos;

namespace ChatSystem.Client.Models;

public sealed record ReactionInfo(int Type, string Glyph, string Name);

public sealed record StickerInfo(string Code, string Glyph);

/// <summary>6 cam xuc: Like, Heart, Haha, Wow, Sad, Angry (Type khop ReactionTypes cua Server).</summary>
public static class ReactionCatalog
{
    public static readonly IReadOnlyList<ReactionInfo> All = new[]
    {
        new ReactionInfo(ReactionTypes.Like,  "\U0001F44D", "Thích"),
        new ReactionInfo(ReactionTypes.Heart, "\u2764\uFE0F", "Yêu thích"),
        new ReactionInfo(ReactionTypes.Haha,  "\U0001F606", "Haha"),
        new ReactionInfo(ReactionTypes.Wow,   "\U0001F62E", "Wow"),
        new ReactionInfo(ReactionTypes.Sad,   "\U0001F622", "Buồn"),
        new ReactionInfo(ReactionTypes.Angry, "\U0001F621", "Phẫn nộ"),
    };

    public static string GlyphOf(int type) => All.FirstOrDefault(r => r.Type == type)?.Glyph ?? "";
}

/// <summary>
/// Sticker: Server chi luu MA (vd "love"), Client doi ra hinh. Hien dang ve bang emoji lon;
/// muon dung hinh that thi chi can sua StickerInfo + template trong MainWindow.xaml.
/// </summary>
public static class StickerCatalog
{
    public static readonly IReadOnlyList<StickerInfo> All = new[]
    {
        new StickerInfo("smile",     "\U0001F600"), new StickerInfo("laugh",     "\U0001F602"),
        new StickerInfo("love",      "\U0001F60D"), new StickerInfo("kiss",      "\U0001F618"),
        new StickerInfo("cool",      "\U0001F60E"), new StickerInfo("wink",      "\U0001F609"),
        new StickerInfo("cry",       "\U0001F62D"), new StickerInfo("angry",     "\U0001F620"),
        new StickerInfo("surprised", "\U0001F631"), new StickerInfo("sleepy",    "\U0001F634"),
        new StickerInfo("party",     "\U0001F973"), new StickerInfo("thinking",  "\U0001F914"),
        new StickerInfo("thumbsup",  "\U0001F44D"), new StickerInfo("clap",      "\U0001F44F"),
        new StickerInfo("pray",      "\U0001F64F"), new StickerInfo("muscle",    "\U0001F4AA"),
        new StickerInfo("heart",     "\u2764\uFE0F"), new StickerInfo("fire",   "\U0001F525"),
        new StickerInfo("star",      "\u2B50"),     new StickerInfo("rocket",    "\U0001F680"),
        new StickerInfo("cake",      "\U0001F382"), new StickerInfo("gift",      "\U0001F381"),
        new StickerInfo("dog",       "\U0001F436"), new StickerInfo("cat",       "\U0001F431"),
    };

    public static string GlyphOf(string code)
        => All.FirstOrDefault(s => string.Equals(s.Code, code, StringComparison.OrdinalIgnoreCase))?.Glyph ?? "\u2754";
}

/// <summary>Bang chon emoji (chen vao o nhap tin).</summary>
public static class EmojiCatalog
{
    public static readonly IReadOnlyList<string> All = (
        "\U0001F600 \U0001F603 \U0001F604 \U0001F601 \U0001F606 \U0001F605 \U0001F602 \U0001F923 \U0001F60A \U0001F607 \U0001F642 \U0001F609 " +
        "\U0001F60D \U0001F970 \U0001F618 \U0001F617 \U0001F61A \U0001F60B \U0001F61B \U0001F61C \U0001F92A \U0001F61D \U0001F911 \U0001F917 " +
        "\U0001F92D \U0001F914 \U0001F928 \U0001F610 \U0001F611 \U0001F636 \U0001F60F \U0001F612 \U0001F644 \U0001F62C \U0001F60C \U0001F614 " +
        "\U0001F62A \U0001F924 \U0001F634 \U0001F637 \U0001F912 \U0001F915 \U0001F922 \U0001F92E \U0001F975 \U0001F976 \U0001F974 \U0001F635 " +
        "\U0001F60E \U0001F913 \U0001F9D0 \U0001F615 \U0001F61F \U0001F641 \U0001F62E \U0001F632 \U0001F633 \U0001F97A \U0001F626 \U0001F628 " +
        "\U0001F630 \U0001F625 \U0001F622 \U0001F62D \U0001F631 \U0001F616 \U0001F623 \U0001F61E \U0001F613 \U0001F629 \U0001F62B \U0001F971 " +
        "\U0001F624 \U0001F621 \U0001F620 \U0001F92C \U0001F608 \U0001F47F \U0001F480 \U0001F4A9 \U0001F921 \U0001F47B \U0001F47D \U0001F916 " +
        "\U0001F44D \U0001F44E \U0001F44C \u270C\uFE0F \U0001F91E \U0001F91F \U0001F918 \U0001F44B \U0001F44F \U0001F64C \U0001F64F \U0001F4AA " +
        "\u2764\uFE0F \U0001F9E1 \U0001F49B \U0001F49A \U0001F499 \U0001F49C \U0001F5A4 \U0001F494 \U0001F495 \U0001F496 \U0001F4AF \U0001F525 " +
        "\u2728 \u2B50 \U0001F389 \U0001F381 \U0001F382 \U0001F340 \U0001F339 \U0001F337 \u2600\uFE0F \U0001F319 \U0001F308 \u2601\uFE0F"
    ).Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
