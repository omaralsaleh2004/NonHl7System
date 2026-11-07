namespace System1Integration.Dto
{
    public class DischargePatientPayloadDto
    {
        public string MessageId { get; set; } = string.Empty;

        public string SourcePatientId { get; set; } = string.Empty;

        public string VisitNumber { get; set; } = string.Empty;

        public DateTime DischargeDate { get; set; }
    }
}
