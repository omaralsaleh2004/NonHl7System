namespace System1Integration.Dto;

public class OrderIntegrationMessageDto
{
    public string MessageType { get; set; } = "ORM^O01";

    public OrderIntegrationRequestDto Payload { get; set; } = new();
}