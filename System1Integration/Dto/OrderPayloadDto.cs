
namespace System1Integration.Dto
{
    public class OrderPayloadDto
    {
        public string SourceOrderId { get; set; } = string.Empty;

        public string PatientSourceId { get; set; } = string.Empty;

        public string VisitNumber { get; set; } = string.Empty;

        public string? OrderingDoctorExternalId { get; set; }
        public string OrderControl { get; set; } = "NW";

        public DateTime OrderDate { get; set; }

        public OrderPriority Priority { get; set; }
            = OrderPriority.Routine;

        public List<OrderDetailPayloadDto> OrderDetails { get; set; }
            = new();
    }
}
