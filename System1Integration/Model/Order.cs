
using System1Integration.Dto;

namespace System1Integration.Model
{
    public class Order
    {
        public int OrderId { get; set; }

        // Identifier assigned by the sending system.
        public string SourceOrderId { get; set; } = string.Empty;

        // The visit this order belongs to.
        public int PatientVisitId { get; set; }
        public PatientVisit PatientVisit { get; set; } = null!;

        // Doctor who requested the laboratory tests.
        public int? OrderingDoctorId { get; set; }
        public Doctor? OrderingDoctor { get; set; }

        public DateTime OrderDate { get; set; }

        public OrderPriority Priority { get; set; } = OrderPriority.Routine;

        public OrderStatus Status { get; set; } = OrderStatus.New;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<OrderDetail> OrderDetails { get; set; }
            = new List<OrderDetail>();
    }
}
