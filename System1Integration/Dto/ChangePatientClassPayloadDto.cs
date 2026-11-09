namespace System1Integration.Dto
{
    public class ChangePatientClassPayloadDto
    {

        public string MessageId { get; set; } = string.Empty;

        public string SourcePatientId { get; set; } = string.Empty;

        public string VisitNumber { get; set; } = string.Empty;

        public DateTime ChangeDate { get; set; }

        public TransferLocationDto NewLocation { get; set; } = new();
    }
}
