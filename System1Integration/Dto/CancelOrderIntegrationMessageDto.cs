namespace System1Integration.Dto
{
    public class CancelOrderIntegrationMessageDto
    {
        public string MessageType { get; set; } = "ORM^O01";

        public CancelOrderIntegrationRequestDto Payload { get; set; } = new();
    }
}
