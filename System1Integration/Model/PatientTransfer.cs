namespace System1Integration.Model
{
    public class PatientTransfer
    {
        public int Id { get; set; }

        public int PatientVisitId { get; set; }

        public PatientVisit PatientVisit { get; set; } = null!;

        public string PreviousLocation { get; set; } = string.Empty;

        public string NewLocation { get; set; } = string.Empty;

        public DateTime TransferDate { get; set; }

        public bool IsCancelled { get; set; } = false;

    }
}
