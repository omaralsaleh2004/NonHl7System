namespace System1Integration.Dto
{
    public class DischargePatientMessageDto
    {
        public string MessageType { get; set; } = "ADT^A03";

        public DischargePatientPayloadDto Payload { get; set; } = new();
    }
}
