namespace System1Integration.Dto
{
    public class IntegrationRequestDto
    {
        public string MessageId { get; set; } = string.Empty;

        public PatientPayloadDto Patient { get; set; } = new();
    }
}
