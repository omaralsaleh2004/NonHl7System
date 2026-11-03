using System.ComponentModel.DataAnnotations;

namespace System1Integration.Dto
{
    public class CreatePatientDto
    {
        [Required]
        [StringLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string LastName { get; set; } = string.Empty;

        public DateOnly? DateOfBirth { get; set; }


        [RegularExpression("^[MF]$",
        ErrorMessage = "Gender must be M or F.")]
        public string? Gender { get; set; }

        public string? Address { get; set; }

        public string? PhoneNumber { get; set; }


        // Visit information
        public string DoctorExternalId { get; set; } = string.Empty;
        public PatientClass PatientClass { get; set; }
        public string? AssignedLocation { get; set; }
        public string? VisitNumber { get; set; }
    }
}
