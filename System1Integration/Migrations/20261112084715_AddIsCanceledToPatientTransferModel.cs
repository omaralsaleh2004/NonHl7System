using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace System1Integration.Migrations
{
    /// <inheritdoc />
    public partial class AddIsCanceledToPatientTransferModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsCancelled",
                table: "PatientTransfers",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsCancelled",
                table: "PatientTransfers");
        }
    }
}
