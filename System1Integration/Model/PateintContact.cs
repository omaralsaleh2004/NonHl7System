using System1Integration.Dto;

namespace System1Integration.Model
{
    public class PateintContact
    {
        public int PateintContactId { get; set; }

        public int PatientId { get; set; }
        public Patient Patient { get; set; } = null!;

        public int? SetId { get; set; }

        public string? FirstName { get; set; }
        public string? LastName { get; set; }

        public ContactRelationship? Relationship { get; set; }

        public string? Address { get; set; }
        public string? PhoneNumber { get; set; }
    }
}
