using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Mingle.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddCodeKinds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "card_kinds",
                columns: new[] { "id", "audience", "code", "response_type" },
                columnTypes: new[] { "smallint", "character varying(24)", "character varying(16)", "character varying(16)" },
                values: new object[,]
                {
                    { (short)25, "AboutTurnPlayer", "codepick", "Free" },
                    { (short)26, "AboutTurnPlayer", "coderank", "Free" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "card_kinds",
                keyColumn: "id",
                keyColumnType: "smallint",
                keyValue: (short)25);

            migrationBuilder.DeleteData(
                table: "card_kinds",
                keyColumn: "id",
                keyColumnType: "smallint",
                keyValue: (short)26);
        }
    }
}
