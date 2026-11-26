namespace System1Integration.Dto
{
    public class ChangeOrderPayloadDto
    {
        public string SourceOrderId { get; set; } = string.Empty;

        public string OrderControl { get; set; } = "XO";

        public string PatientSourceId { get; set; } = string.Empty;

        public string VisitNumber { get; set; } = string.Empty;

        public DateTime OrderDate { get; set; }

        public string? OrderingDoctorExternalId { get; set; }

        public OrderPriority Priority { get; set; } = OrderPriority.Routine;

        public List<OrderDetailPayloadDto> OrderDetails { get; set; } = new();
    }
}
