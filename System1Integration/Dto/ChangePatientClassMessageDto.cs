namespace System1Integration.Dto
{
    public class ChangePatientClassMessageDto
    {
        public string MessageType { get; set; } = "ADT^A06";

        public ChangePatientClassPayloadDto Payload { get; set; } = new();

    }
}
