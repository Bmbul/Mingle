using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddPrizes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "prize_pairs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                    first_deck_id = table.Column<Guid>(type: "uuid", nullable: false),
                    second_deck_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prize_pairs", x => x.id);
                    table.ForeignKey(
                        name: "fk_prize_pairs_decks_first_deck_id",
                        column: x => x.first_deck_id,
                        principalTable: "decks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prize_pairs_decks_second_deck_id",
                        column: x => x.second_deck_id,
                        principalTable: "decks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "prize_choices",
                columns: table => new
                {
                    pair_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    deck_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prize_choices", x => new { x.pair_id, x.account_id });
                    table.ForeignKey(
                        name: "fk_prize_choices_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_prize_choices_decks_deck_id",
                        column: x => x.deck_id,
                        principalTable: "decks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prize_choices_prize_pairs_pair_id",
                        column: x => x.pair_id,
                        principalTable: "prize_pairs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_prize_choices_account_id",
                table: "prize_choices",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_prize_choices_deck_id",
                table: "prize_choices",
                column: "deck_id");

            migrationBuilder.CreateIndex(
                name: "ix_prize_pairs_first_deck_id",
                table: "prize_pairs",
                column: "first_deck_id");

            migrationBuilder.CreateIndex(
                name: "ix_prize_pairs_second_deck_id",
                table: "prize_pairs",
                column: "second_deck_id");

            migrationBuilder.CreateIndex(
                name: "ix_prize_pairs_starts_on",
                table: "prize_pairs",
                column: "starts_on",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "prize_choices");

            migrationBuilder.DropTable(
                name: "prize_pairs");
        }
    }
}
