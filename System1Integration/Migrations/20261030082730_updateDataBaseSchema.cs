using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace System1Integration.Migrations
{
    /// <inheritdoc />
    public partial class updateDataBaseSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ErrorMessage",
                table: "ResponseMessages",
                newName: "Message");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Message",
                table: "ResponseMessages",
                newName: "ErrorMessage");
        }
    }
}
