using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupportFaqText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000031"),
                columns: new[] { "AnswerBn", "AnswerEn", "QuestionBn", "QuestionEn" },
                values: new object[] { "হ্যাঁ। **বিজ্ঞপ্তি** খুলে সেটিংসে গিয়ে কোন ধরনের খবর চান বেছে নিন। তালিকায় সবই থাকবে।", "Yes. Open **Notifications**, then the settings, and choose the groups you want to hear about. The list still keeps everything.", "বিজ্ঞপ্তি বন্ধ করা যায়?", "Can I turn off notifications?" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000031"),
                columns: new[] { "AnswerBn", "AnswerEn", "QuestionBn", "QuestionEn" },
                values: new object[] { "**অ্যাকাউন্ট** খুলে বাংলা বা ইংরেজি বেছে নিন। নোটিফিকেশন ও ই-মেইলও সেই ভাষায় আসবে।", "Open **Account** and choose English or Bangla. Notifications and e-mails follow your choice.", "ভাষা কীভাবে বদলাব?", "How do I change the language?" });
        }
    }
}
