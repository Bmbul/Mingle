using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>The trait card kind, for "Higher or lower".</summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261204100000_AddTraitKind")]
    public partial class AddTraitKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "card_kinds",
                columns: new[] { "id", "audience", "code", "response_type" },
                columnTypes: new[] { "smallint", "character varying(24)", "character varying(16)", "character varying(16)" },
                values: new object[] { (short)22, "Everyone", "trait", "Scale" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "card_kinds",
                keyColumn: "id",
                keyColumnType: "smallint",
                keyValue: (short)22);
        }
    }
}
