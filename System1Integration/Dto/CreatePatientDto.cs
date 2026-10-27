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

        [Required]
        public DateOnly? DateOfBirth { get; set; }

        [Required]
        [RegularExpression("^[MF]$",
        ErrorMessage = "Gender must be M or F.")]
        public string? Gender { get; set; }
    }
}
