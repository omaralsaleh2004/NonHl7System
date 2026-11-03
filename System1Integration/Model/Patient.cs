namespace System1Integration.Model
{
    public class Patient
    {
        public int PatientId { get; set; }

        public string SourcePatientId { get; set; } = string.Empty;

        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        public DateOnly? DateOfBirth { get; set; }

        public string? Gender { get; set; }

        public string? Address { get; set; }

        public string? PhoneNumber { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<PatientVisit> Visits { get; set; }
     = new List<PatientVisit>();
    }
}
