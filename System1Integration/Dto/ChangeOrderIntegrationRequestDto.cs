namespace System1Integration.Dto
{
    public class ChangeOrderIntegrationRequestDto
    {
        public string MessageId { get; set; } = string.Empty;

        public string MessageType { get; set; } = "ORM^O01";

        public ChangeOrderPayloadDto Order { get; set; } = new();
    }
}
