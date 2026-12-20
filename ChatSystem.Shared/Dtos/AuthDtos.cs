namespace ChatSystem.Shared.Dtos;

public sealed class RegisterRequest
{
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";   // SHA256 hex pre-hash sent by Client
    public string DisplayName { get; set; } = "";
}

public sealed class LoginRequest
{
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
}

/// <summary>Phan hoi cho Register / Login / Logout (dung cung ma lenh voi request).</summary>
public sealed class AuthResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int Role { get; set; }                    // 0 = User, 1 = Admin
}