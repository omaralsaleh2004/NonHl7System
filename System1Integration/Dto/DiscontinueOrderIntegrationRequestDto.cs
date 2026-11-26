namespace System1Integration.Dto
{
    public class DiscontinueOrderIntegrationRequestDto
    {
        public string MessageId { get; set; } = string.Empty;
        public string MessageType { get; set; } = "ORM^O01";
        public DiscontinueOrderPayloadDto Order { get; set; } = new();
    }
}
