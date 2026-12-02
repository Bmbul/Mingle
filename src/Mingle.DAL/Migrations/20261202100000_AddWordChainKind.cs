using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>The word-chain card kind, played only in Blitz's bomb ways.</summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261202100000_AddWordChainKind")]
    public partial class AddWordChainKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "card_kinds",
                columns: new[] { "id", "audience", "code", "response_type" },
                columnTypes: new[] { "smallint", "character varying(24)", "character varying(16)", "character varying(16)" },
                values: new object[] { (short)21, "FollowTurnStyle", "chain", "Free" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "card_kinds",
                keyColumn: "id",
                keyColumnType: "smallint",
                keyValue: (short)21);
        }
    }
}
