using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WalletDebtsAndReturnableCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Wallets_Balance",
                schema: "finance",
                table: "Wallets");

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000003"),
                column: "IsReturnable",
                value: true);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000009"),
                column: "IsReturnable",
                value: true);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000010"),
                column: "IsReturnable",
                value: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000003"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000009"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000010"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Wallets_Balance",
                schema: "finance",
                table: "Wallets",
                sql: "\"Balance\" >= 0");
        }
    }
}
