using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PowerSave.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceQuestionsAndAnswers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "QuestionAdjustedDailyKwh",
                table: "UserAppliances",
                type: "float",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DeviceQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeviceCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DeviceNameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CategoryNameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    VariantsNoteAr = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    QuestionKey = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    QuestionTextAr = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    QuestionTextEn = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    InputType = table.Column<int>(type: "int", nullable: false),
                    UnitAr = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    UnitEn = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    OptionsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DependsOnQuestionKey = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    DependsOnValue = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceQuestions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserApplianceAnswers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserApplianceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeviceCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    QuestionKey = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AnswerValue = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserApplianceAnswers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserApplianceAnswers_UserAppliances_UserApplianceId",
                        column: x => x.UserApplianceId,
                        principalTable: "UserAppliances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceQuestions_DeviceCode_QuestionKey",
                table: "DeviceQuestions",
                columns: new[] { "DeviceCode", "QuestionKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserApplianceAnswers_UserApplianceId_QuestionKey",
                table: "UserApplianceAnswers",
                columns: new[] { "UserApplianceId", "QuestionKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeviceQuestions");

            migrationBuilder.DropTable(
                name: "UserApplianceAnswers");

            migrationBuilder.DropColumn(
                name: "QuestionAdjustedDailyKwh",
                table: "UserAppliances");
        }
    }
}
