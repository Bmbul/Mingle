using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>The card kinds of the couple games «Ես, թե՞ դու» (meyou) and «Մեր ընտրությունը» (idea).</summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261205100000_AddCoupleKinds")]
    public partial class AddCoupleKinds : Migration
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
                    { (short)23, "Everyone", "meyou", "PlayerVote" },
                    { (short)24, "Everyone", "idea", "Free" },
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(table: "card_kinds", keyColumn: "id", keyColumnType: "smallint", keyValue: (short)23);
            migrationBuilder.DeleteData(table: "card_kinds", keyColumn: "id", keyColumnType: "smallint", keyValue: (short)24);
        }
    }
}
