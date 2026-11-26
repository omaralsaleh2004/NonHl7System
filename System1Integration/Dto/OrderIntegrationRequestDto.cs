
namespace System1Integration.Dto
{
    public class OrderIntegrationRequestDto
    {
        public string MessageId { get; set; } = string.Empty;

        public string MessageType { get; set; } = "ORM^O01";

        public OrderPayloadDto Order { get; set; } = new();
    }
}
