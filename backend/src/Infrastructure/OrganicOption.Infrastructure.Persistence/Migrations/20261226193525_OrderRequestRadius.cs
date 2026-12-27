using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrderRequestRadius : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "RadiusKm",
                schema: "sales",
                table: "OrderRequests",
                type: "double precision",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RadiusKm",
                schema: "sales",
                table: "OrderRequests");
        }
    }
}
