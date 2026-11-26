public class CancelOrderPayloadDto
{
    public string SourceOrderId { get; set; } = string.Empty;
    public string OrderControl { get; set; } = "CA";
}