using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StajEvrakSistemi.Migrations
{
    /// <inheritdoc />
    public partial class AddInternshipInfoToStudentRecord : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompanyAddress",
                table: "StudentRecords",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CompanyName",
                table: "StudentRecords",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "InternshipDays",
                table: "StudentRecords",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InternshipEndDate",
                table: "StudentRecords",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "InternshipStartDate",
                table: "StudentRecords",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAbroad",
                table: "StudentRecords",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompanyAddress",
                table: "StudentRecords");

            migrationBuilder.DropColumn(
                name: "CompanyName",
                table: "StudentRecords");

            migrationBuilder.DropColumn(
                name: "InternshipDays",
                table: "StudentRecords");

            migrationBuilder.DropColumn(
                name: "InternshipEndDate",
                table: "StudentRecords");

            migrationBuilder.DropColumn(
                name: "InternshipStartDate",
                table: "StudentRecords");

            migrationBuilder.DropColumn(
                name: "IsAbroad",
                table: "StudentRecords");
        }
    }
}
