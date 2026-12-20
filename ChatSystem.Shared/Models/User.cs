namespace ChatSystem.Shared.Models;

/// <summary>Anh xa bang Users. Cac cot TINYINT doc ra int de tranh loi chuyen kieu.</summary>
public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? AvatarPath { get; set; }
    public int Role { get; set; }
    public int IsOnline { get; set; }
    public int IsBanned { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
}