using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace ChatSystem.Client.Helpers;

/// <summary>
/// Doan nhanh (offline, khong goi mang) xem 1 tin co dang TIENG VIET hay khong de quyet dinh
/// co hien nut "Dich" hay khong:
///  - co chu cai dac trung tieng Viet (ă ơ ư đ va cac dau thanh) -> tieng Viet;
///  - chu khong phai Latin (Han, Han Quoc, Nga, Thai...) -> khong phai tieng Viet;
///  - chi co chu Latin khong dau -> dem tu tieng Viet khong dau pho bien ("xin chao", "ko", "dc"...).
/// Khong chinh xac tuyet doi; neu doan sai thi khi bam "Dich", Server (tu nhan dien ngon ngu goc)
/// se bao "da bang ngon ngu cua ban" va nut tu bien mat.
/// </summary>
public static class LanguageDetector
{
    private static readonly Regex NonLetters = new(@"[^\p{L}]+", RegexOptions.Compiled);

    // Tu tieng Viet khong dau, it trung voi tieng Anh (da loai: ban, the, can, do, to, me, an, la, co...)
    private static readonly HashSet<string> VietnameseWords = new(StringComparer.Ordinal)
    {
        "khong", "ko", "toi", "minh", "mk", "cua", "nhung", "duoc", "dc", "roi", "nhe", "nha", "vay", "nay",
        "gi", "dau", "nao", "bao", "gio", "cung", "hay", "rat", "lam", "dang", "chua", "muon", "oi", "chao",
        "xin", "cam", "on", "anh", "em", "chi", "khoe", "vui", "buon", "yeu", "thuong", "nho", "biet", "hom",
        "mai", "qua", "truoc", "sau", "ve", "den", "tai", "sao", "thi", "va", "cho", "voi", "nhu", "nhieu",
        "ngay", "dem", "sang", "trua", "chieu", "nguoi", "com", "di", "ne", "nhi", "hen", "gap", "lai", "nua",
        "luon", "thoi", "vang", "da", "ma", "bn", "vs", "ok"
    };

    /// <summary>
    /// true: nen hien nut "Dich". false: tin khong co chu de dich (chi emoji / so) hoac
    /// (khi skipVietnamese = true) nhieu kha nang la tieng Viet.
    /// </summary>
    public static bool ShouldOfferTranslation(string? text, bool skipVietnamese = true)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Normalize(NormalizationForm.FormC);

        bool anyLetter = false, foreignScript = false;
        foreach (char c in text)
        {
            if (!char.IsLetter(c)) continue;
            anyLetter = true;
            if (skipVietnamese && IsVietnameseSpecific(c)) return false;
            if (c > '\u024F' && !(c >= '\u1E00' && c <= '\u1EFF')) foreignScript = true;
        }

        if (!anyLetter) return false;                  // chi emoji / so / dau cau
        if (!skipVietnamese || foreignScript) return true;

        int total = 0, vn = 0;
        foreach (string token in NonLetters.Split(text.ToLowerInvariant()))
        {
            if (token.Length == 0) continue;
            total++;
            if (VietnameseWords.Contains(token)) vn++;
        }
        return !(vn > 0 && vn * 2 >= total);           // da so tu la tieng Viet khong dau -> an nut
    }

    private static bool IsVietnameseSpecific(char c)
        => c is 'ă' or 'Ă' or 'ơ' or 'Ơ' or 'ư' or 'Ư' or 'đ' or 'Đ'
           || (c >= '\u1EA0' && c <= '\u1EF9');        // ả ạ ầ ế ệ ỉ ọ ố ớ ụ ứ ỳ ỹ ...
}
