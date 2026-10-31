using System.Text.Json;

namespace System1Integration.Dto;

public class IntegrationMessageDto
{
    public string MessageType { get; set; } = string.Empty;

    public JsonElement Payload { get; set; }
}