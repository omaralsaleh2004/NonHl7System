using Microsoft.EntityFrameworkCore;
using System1Integration.Model;

namespace System1Integration.Data
{
    public class DataContext : DbContext
    {
        public DataContext(DbContextOptions<DataContext> options)
         : base(options)
        {

        }

        public DbSet<RequestMessage> RequestMessages { get; set; }
        public DbSet<ResponseMessage> ResponseMessages { get; set; }
        public DbSet<Patient> Patients { get; set; }

        public DbSet<PatientVisit> PatientVisits { get; set; }
        public DbSet<PateintContact> PateintContacts { get; set; }

        public DbSet<Doctor> Doctors { get; set; }

        public DbSet<PatientTransfer> PatientTransfers { get; set; }

        public DbSet<Order> Orders { get; set; }

        public DbSet<OrderDetail> OrderDetails { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);



            modelBuilder.Entity<RequestMessage>()
                .Property(r => r.Status)
                .HasConversion<string>();

            modelBuilder.Entity<PatientVisit>()
             .Property(v => v.PatientClass)
             .HasConversion<string>();

            modelBuilder.Entity<PatientVisit>()
                .Property(v => v.Status)
                .HasConversion<string>();

            modelBuilder.Entity<PateintContact>()
                .Property(c => c.Relationship)
                .HasConversion<string>();

            modelBuilder.Entity<PatientTransfer>()
             .HasOne(t => t.PatientVisit)
            .WithMany(v => v.Transfers)
            .HasForeignKey(t => t.PatientVisitId)
            .OnDelete(DeleteBehavior.Restrict);

            // Store OrderPriority as a string.
            modelBuilder.Entity<Order>()
                .Property(o => o.Priority)
                .HasConversion<string>();

            // Store OrderStatus as a string.
            modelBuilder.Entity<Order>()
                .Property(o => o.Status)
                .HasConversion<string>();

            // Order → PatientVisit relationship.
            modelBuilder.Entity<Order>()
                .HasOne(o => o.PatientVisit)
                .WithMany(v => v.Orders)
                .HasForeignKey(o => o.PatientVisitId)
                .OnDelete(DeleteBehavior.Restrict);

            // Order → OrderDetail relationship.
            modelBuilder.Entity<OrderDetail>()
                .HasOne(d => d.Order)
                .WithMany(o => o.OrderDetails)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

        }
    }
}
