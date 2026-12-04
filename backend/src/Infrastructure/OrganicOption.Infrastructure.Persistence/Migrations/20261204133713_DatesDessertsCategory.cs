using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DatesDessertsCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                schema: "catalog",
                table: "ProductCategories",
                columns: new[] { "Id", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "DeliveryClass", "IconUrl", "IsActive", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "Name", "NameBn", "Slug", "SortOrder" },
                values: new object[] { new Guid("00000000-0000-0000-0001-000000000011"), "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "standard", null, true, false, null, null, "Dates & Desserts", "খেজুর ও মিষ্টি", "dates-desserts", 11 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000011"));
        }
    }
}
