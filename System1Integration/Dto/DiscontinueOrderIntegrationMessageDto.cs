namespace System1Integration.Dto
{
    public class DiscontinueOrderIntegrationMessageDto
    {
        public string MessageType { get; set; } = "ORM^O01";
        public DiscontinueOrderIntegrationRequestDto Payload { get; set; } = new();
    }
}
