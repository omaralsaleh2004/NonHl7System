using System.Numerics;
using System1Integration.Dto;

namespace System1Integration.Model
{
    public class PatientVisit
    {
        public int PatientVisitId { get; set; }

        public int PatientId { get; set; }
        public Patient Patient { get; set; } = null!;

        public int? DoctorId { get; set; }
        public Doctor? Doctor { get; set; }

        public PatientClass PatientClass { get; set; }

        public string? AssignedLocation { get; set; }

        public string? VisitNumber { get; set; }

        public DateTime? VisitDate { get; set; }

        public VisitStatus Status { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<PatientTransfer> Transfers { get; set; }
       = new List<PatientTransfer>();
        public ICollection<Order> Orders { get; set; }
    = new List<Order>();

    }
}
