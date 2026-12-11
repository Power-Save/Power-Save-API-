using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PowerSave.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddGenericDefaultsCatalogFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "DutyCycle",
                table: "UserAppliances",
                type: "float",
                nullable: false,
                defaultValue: 1.0);

            migrationBuilder.AddColumn<double>(
                name: "MonthlyKwhAllowance",
                table: "UserAppliances",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ParetoTier",
                table: "UserAppliances",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "Confidence",
                table: "ApplianceCatalogs",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "medium");

            migrationBuilder.AddColumn<string>(
                name: "DeviceCode",
                table: "ApplianceCatalogs",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DutyCycle",
                table: "ApplianceCatalogs",
                type: "float",
                nullable: false,
                defaultValue: 1.0);

            migrationBuilder.AddColumn<string>(
                name: "GenericId",
                table: "ApplianceCatalogs",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsInverter",
                table: "ApplianceCatalogs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<double>(
                name: "MonthlyKwhMedium",
                table: "ApplianceCatalogs",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ParetoTier",
                table: "ApplianceCatalogs",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "Variant",
                table: "ApplianceCatalogs",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "default");

            migrationBuilder.CreateIndex(
                name: "IX_ApplianceCatalogs_GenericId",
                table: "ApplianceCatalogs",
                column: "GenericId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ApplianceCatalogs_GenericId",
                table: "ApplianceCatalogs");

            migrationBuilder.DropColumn(
                name: "DutyCycle",
                table: "UserAppliances");

            migrationBuilder.DropColumn(
                name: "MonthlyKwhAllowance",
                table: "UserAppliances");

            migrationBuilder.DropColumn(
                name: "ParetoTier",
                table: "UserAppliances");

            migrationBuilder.DropColumn(
                name: "Confidence",
                table: "ApplianceCatalogs");

            migrationBuilder.DropColumn(
                name: "DeviceCode",
                table: "ApplianceCatalogs");

            migrationBuilder.DropColumn(
                name: "DutyCycle",
                table: "ApplianceCatalogs");

            migrationBuilder.DropColumn(
                name: "GenericId",
                table: "ApplianceCatalogs");

            migrationBuilder.DropColumn(
                name: "IsInverter",
                table: "ApplianceCatalogs");

            migrationBuilder.DropColumn(
                name: "MonthlyKwhMedium",
                table: "ApplianceCatalogs");

            migrationBuilder.DropColumn(
                name: "ParetoTier",
                table: "ApplianceCatalogs");

            migrationBuilder.DropColumn(
                name: "Variant",
                table: "ApplianceCatalogs");
        }
    }
}
