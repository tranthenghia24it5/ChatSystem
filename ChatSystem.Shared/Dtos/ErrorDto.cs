namespace ChatSystem.Shared.Dtos;

/// <summary>Payload cua goi CommandCodes.Error do Server gui ve.</summary>
public sealed class ErrorDto
{
    public string Code { get; set; } = "";
    public string Message { get; set; } = "";
}