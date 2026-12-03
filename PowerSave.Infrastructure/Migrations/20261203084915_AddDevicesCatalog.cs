using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PowerSave.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDevicesCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DeviceCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceCategories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Devices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Brand = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Model = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ProductName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ProductNameOriginal = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ScreenSizeInch = table.Column<double>(type: "float", nullable: true),
                    Resolution = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DisplayTechnology = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsSmart = table.Column<bool>(type: "bit", nullable: true),
                    HasBuiltinReceiver = table.Column<bool>(type: "bit", nullable: true),
                    PowerSource = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsInverter = table.Column<bool>(type: "bit", nullable: false),
                    EnergyClass = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CapacityValue = table.Column<double>(type: "float", nullable: true),
                    CapacityUnit = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RatedWatts = table.Column<double>(type: "float", nullable: false),
                    DutyCycle = table.Column<double>(type: "float", nullable: false),
                    WattsSource = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EffectiveWatts = table.Column<double>(type: "float", nullable: false),
                    KwhPerHour = table.Column<double>(type: "float", nullable: false),
                    ProductUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Devices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Devices_DeviceCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "DeviceCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceCategories_DisplayOrder",
                table: "DeviceCategories",
                column: "DisplayOrder");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceCategories_NameAr",
                table: "DeviceCategories",
                column: "NameAr",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Devices_Brand",
                table: "Devices",
                column: "Brand");

            migrationBuilder.CreateIndex(
                name: "IX_Devices_Brand_Model",
                table: "Devices",
                columns: new[] { "Brand", "Model" });

            migrationBuilder.CreateIndex(
                name: "IX_Devices_CategoryId",
                table: "Devices",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Devices_Model",
                table: "Devices",
                column: "Model");

            migrationBuilder.CreateIndex(
                name: "IX_Devices_ProductUrl",
                table: "Devices",
                column: "ProductUrl",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Devices");

            migrationBuilder.DropTable(
                name: "DeviceCategories");
        }
    }
}
