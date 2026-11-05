namespace System1Integration.Dto
{
    public class ResponseMessageDto
    {
        public string MessageId { get; set; } = string.Empty;
        public string MessageType { get; set; } = string.Empty;
        public MessageStatus Status { get; set; }
        public string? Message { get; set; }
    }
}
