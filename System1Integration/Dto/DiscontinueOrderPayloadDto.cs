namespace System1Integration.Dto
{
    public class DiscontinueOrderPayloadDto
    {
        public string SourceOrderId { get; set; } = string.Empty;

        public string OrderControl { get; set; } = "DC";
    }
}
