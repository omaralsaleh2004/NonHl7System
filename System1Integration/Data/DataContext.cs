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

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<RequestMessage>()
                .Property(r => r.Status)
                .HasConversion<string>();
        }
    }
}
