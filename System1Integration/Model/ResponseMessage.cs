namespace System1Integration.Model
{
    public class ResponseMessage
    {
        public int Id { get; set; }

        public string MessageId { get; set; }
            = string.Empty;
        // The original request's MessageId

        public bool Success { get; set; }

        public string? ResponsePayload { get; set; }

        public string? ErrorMessage { get; set; }

        public DateTime ReceivedAt { get; set; }
            = DateTime.UtcNow;
    }
}
