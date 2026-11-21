namespace System1Integration.Dto;

public class IntegrationConfirmationDto
{
    public string MessageId { get; set; } = string.Empty;

    public string MessageType { get; set; } = string.Empty;

    public string AckCode { get; set; } = string.Empty;

    public string? ErrorMessage { get; set; }

    public DateTime ProcessedAt { get; set; }
}