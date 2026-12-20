using System;

namespace ChatSystem.Shared.Dtos;

/// <summary>Thong bao toan he thong (Admin -> tat ca Client dang online).</summary>
public sealed class BroadcastDto
{
    public string Message { get; set; } = "";
    public DateTime SentAt { get; set; }   // UTC
}
