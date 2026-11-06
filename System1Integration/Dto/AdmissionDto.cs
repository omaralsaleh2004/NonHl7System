namespace System1Integration.Dto
{
    public class AdmissionDto
    {
        public string SourcePatientId { get; set; }
        public DateTime AdmissionDate { get; set; }

        public PatientClass PatientClass { get; set; }

        public string DepartmentCode { get; set; }

        public string RoomNumber { get; set; }

        public string BedNumber { get; set; }

        public string DoctorExternalId { get; set; }

        public string AdmissionReason { get; set; }
        public string VisitNumber { get; set; }
    }
}
