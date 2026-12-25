using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WeeklyPayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[] { "Withdrawal.FarmerEveryDays", "A farmer can ask for a payout once in this many days (0 = as often as wanted)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "7", "integer" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Withdrawal.FarmerEveryDays");
        }
    }
}
