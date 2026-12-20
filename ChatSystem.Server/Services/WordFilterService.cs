using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ChatSystem.Server.Data.Repositories;

namespace ChatSystem.Server.Services;

/// <summary>Thay tu cam bang "***" (khop nguyen tu, khong phan biet hoa/thuong).</summary>
public sealed class WordFilterService
{
    private readonly BlacklistRepository _repo;
    private volatile Regex? _regex;

    public WordFilterService(BlacklistRepository repo) => _repo = repo;

    /// <summary>Nap lai danh sach tu cam tu DB (goi khi khoi dong va sau moi lan Admin them/xoa).</summary>
    public async Task ReloadAsync()
    {
        var words = (await _repo.GetAllAsync())
            .Select(w => w.Word.Trim())
            .Where(w => w.Length > 0)
            .OrderByDescending(w => w.Length)
            .ToList();

        if (words.Count == 0)
        {
            _regex = null;
            return;
        }

        string pattern = @"(?<![\p{L}\p{N}])(?:" + string.Join("|", words.Select(Regex.Escape)) + @")(?![\p{L}\p{N}])";
        _regex = new Regex(pattern,
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled,
            TimeSpan.FromMilliseconds(200));
    }

    public string Filter(string text)
    {
        var regex = _regex;
        if (regex == null) return text;
        try { return regex.Replace(text, "***"); }
        catch (RegexMatchTimeoutException) { return text; }
    }
}
