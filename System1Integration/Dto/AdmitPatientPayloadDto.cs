namespace System1Integration.Dto
{
    public class AdmitPatientPayloadDto
    {
        public string MessageId { get; set; }

        public AdmissionDto Admission { get; set; } = new();
    }
}
