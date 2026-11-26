namespace System1Integration.Dto
{
    public class ChangeOrderIntegrationMessageDto
    {
        public string MessageType { get; set; } = "ORM^O01";

        public ChangeOrderIntegrationRequestDto Payload { get; set; } = new();
    }
}
