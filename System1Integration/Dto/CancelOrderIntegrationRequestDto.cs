namespace System1Integration.Dto
{
    public class CancelOrderIntegrationRequestDto
    {
        public string MessageId { get; set; } = string.Empty;

        public string MessageType { get; set; } = "ORM^O01";

        public CancelOrderPayloadDto Order { get; set; } = new();
    }

}
