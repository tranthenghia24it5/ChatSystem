using ChatSystem.Client.ViewModels;

namespace ChatSystem.Client.Models;

/// <summary>Mot tab o thanh ben trai (Glyph la ky tu Segoe MDL2 Assets). HasBadge = hien cham do.</summary>
public sealed class TabItemModel : ViewModelBase
{
    private bool _hasBadge;

    public string Key { get; init; } = "";
    public string Title { get; init; } = "";
    public string Glyph { get; init; } = "";

    public bool HasBadge { get => _hasBadge; set => SetProperty(ref _hasBadge, value); }
}