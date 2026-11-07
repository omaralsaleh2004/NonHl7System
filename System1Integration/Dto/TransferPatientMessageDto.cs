namespace System1Integration.Dto
{
    public class TransferPatientMessageDto
    {
        public string MessageType { get; set; } = "ADT^A02";

        public TransferPatientPayloadDto Payload { get; set; } = new();
    }
}
