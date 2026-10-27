namespace System1Integration.Dto
{
    public class ResponseMessageDto
    {
        public string MessageId { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string? ResponsePayload { get; set; }
        public string? ErrorMessage { get; set; }
    }
}
