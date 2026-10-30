using System1Integration.Dto;

namespace System1Integration.Model
{
    public class RequestMessage
    {
        public int Id { get; set; }

        public string MessageId { get; set; }
            = Guid.NewGuid().ToString();

        public string PatientIdentifier { get; set; }
            = string.Empty;

        public string MessageType { get; set; }
            = string.Empty;
        // Example: ADT^A04

        public string Payload { get; set; }
            = string.Empty;
        // The actual JSON or HL7 request

        public MessageStatus Status { get; set; } = MessageStatus.Pending;

        // Pending, Success, Failed

        public DateTime CreatedAt { get; set; }
            = DateTime.UtcNow;

        public DateTime? RespondedAt { get; set; }
    }
}
