using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FaqBkashAnswer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000005"),
                columns: new[] { "AnswerBn", "AnswerEn" },
                values: new object[] { "ক্যাশ অন ডেলিভারি, কার্ড ও বিকাশ; আপনার অর্ডারে কোনগুলো চলবে তা চেকআউটে দেখা যায়। বিকাশে আমাদের নম্বরে টাকা পাঠিয়ে অ্যাপে ট্রানজেকশন আইডি (TrxID) লিখুন। আমরা যাচাই করে অর্ডার নিশ্চিত করি।", "Cash on delivery, card and bKash; the checkout shows what is possible for your order. With bKash you send the amount to our number and write the transaction ID (TrxID) in the app. We check it and confirm your order." });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000005"),
                columns: new[] { "AnswerBn", "AnswerEn" },
                values: new object[] { "ক্যাশ অন ডেলিভারি ও কার্ড। বিকাশ ও নগদ শিগগিরই আসছে।", "Cash on delivery and card. bKash and Nagad are coming soon." });
        }
    }
}
