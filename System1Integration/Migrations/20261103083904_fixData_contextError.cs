using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace System1Integration.Migrations
{
    /// <inheritdoc />
    public partial class fixData_contextError : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PateintContact_Patients_PatientId",
                table: "PateintContact");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientVisit_Doctor_DoctorId",
                table: "PatientVisit");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientVisit_Patients_PatientId",
                table: "PatientVisit");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PatientVisit",
                table: "PatientVisit");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PateintContact",
                table: "PateintContact");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Doctor",
                table: "Doctor");

            migrationBuilder.RenameTable(
                name: "PatientVisit",
                newName: "PatientVisits");

            migrationBuilder.RenameTable(
                name: "PateintContact",
                newName: "PateintContacts");

            migrationBuilder.RenameTable(
                name: "Doctor",
                newName: "Doctors");

            migrationBuilder.RenameIndex(
                name: "IX_PatientVisit_PatientId",
                table: "PatientVisits",
                newName: "IX_PatientVisits_PatientId");

            migrationBuilder.RenameIndex(
                name: "IX_PatientVisit_DoctorId",
                table: "PatientVisits",
                newName: "IX_PatientVisits_DoctorId");

            migrationBuilder.RenameIndex(
                name: "IX_PateintContact_PatientId",
                table: "PateintContacts",
                newName: "IX_PateintContacts_PatientId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PatientVisits",
                table: "PatientVisits",
                column: "PatientVisitId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PateintContacts",
                table: "PateintContacts",
                column: "PateintContactId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Doctors",
                table: "Doctors",
                column: "DoctorId");

            migrationBuilder.AddForeignKey(
                name: "FK_PateintContacts_Patients_PatientId",
                table: "PateintContacts",
                column: "PatientId",
                principalTable: "Patients",
                principalColumn: "PatientId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PatientVisits_Doctors_DoctorId",
                table: "PatientVisits",
                column: "DoctorId",
                principalTable: "Doctors",
                principalColumn: "DoctorId");

            migrationBuilder.AddForeignKey(
                name: "FK_PatientVisits_Patients_PatientId",
                table: "PatientVisits",
                column: "PatientId",
                principalTable: "Patients",
                principalColumn: "PatientId",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PateintContacts_Patients_PatientId",
                table: "PateintContacts");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientVisits_Doctors_DoctorId",
                table: "PatientVisits");

            migrationBuilder.DropForeignKey(
                name: "FK_PatientVisits_Patients_PatientId",
                table: "PatientVisits");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PatientVisits",
                table: "PatientVisits");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PateintContacts",
                table: "PateintContacts");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Doctors",
                table: "Doctors");

            migrationBuilder.RenameTable(
                name: "PatientVisits",
                newName: "PatientVisit");

            migrationBuilder.RenameTable(
                name: "PateintContacts",
                newName: "PateintContact");

            migrationBuilder.RenameTable(
                name: "Doctors",
                newName: "Doctor");

            migrationBuilder.RenameIndex(
                name: "IX_PatientVisits_PatientId",
                table: "PatientVisit",
                newName: "IX_PatientVisit_PatientId");

            migrationBuilder.RenameIndex(
                name: "IX_PatientVisits_DoctorId",
                table: "PatientVisit",
                newName: "IX_PatientVisit_DoctorId");

            migrationBuilder.RenameIndex(
                name: "IX_PateintContacts_PatientId",
                table: "PateintContact",
                newName: "IX_PateintContact_PatientId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PatientVisit",
                table: "PatientVisit",
                column: "PatientVisitId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PateintContact",
                table: "PateintContact",
                column: "PateintContactId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Doctor",
                table: "Doctor",
                column: "DoctorId");

            migrationBuilder.AddForeignKey(
                name: "FK_PateintContact_Patients_PatientId",
                table: "PateintContact",
                column: "PatientId",
                principalTable: "Patients",
                principalColumn: "PatientId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PatientVisit_Doctor_DoctorId",
                table: "PatientVisit",
                column: "DoctorId",
                principalTable: "Doctor",
                principalColumn: "DoctorId");

            migrationBuilder.AddForeignKey(
                name: "FK_PatientVisit_Patients_PatientId",
                table: "PatientVisit",
                column: "PatientId",
                principalTable: "Patients",
                principalColumn: "PatientId",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
