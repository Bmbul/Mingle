using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddDailyQuestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "daily_questions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    options_hy = table.Column<string[]>(type: "text[]", nullable: false),
                    options_ru = table.Column<string[]>(type: "text[]", nullable: false),
                    options_en = table.Column<string[]>(type: "text[]", nullable: false),
                    approved = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    text_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    text_hy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    text_ru = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_questions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "daily_days",
                columns: table => new
                {
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    question_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_days", x => x.day);
                    table.ForeignKey(
                        name: "fk_daily_days_daily_questions_question_id",
                        column: x => x.question_id,
                        principalTable: "daily_questions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "daily_answers",
                columns: table => new
                {
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    option = table.Column<int>(type: "integer", nullable: false),
                    xp = table.Column<int>(type: "integer", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_answers", x => new { x.day, x.account_id });
                    table.ForeignKey(
                        name: "fk_daily_answers_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_daily_answers_daily_days_day",
                        column: x => x.day,
                        principalTable: "daily_days",
                        principalColumn: "day",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "daily_reactions",
                columns: table => new
                {
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    to_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_id = table.Column<Guid>(type: "uuid", nullable: false),
                    emoji = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_reactions", x => new { x.day, x.to_id, x.from_id });
                    table.ForeignKey(
                        name: "fk_daily_reactions_accounts_from_id",
                        column: x => x.from_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_daily_reactions_daily_answers_day_to_id",
                        columns: x => new { x.day, x.to_id },
                        principalTable: "daily_answers",
                        principalColumns: new[] { "day", "account_id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_daily_answers_account_id",
                table: "daily_answers",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_daily_days_question_id",
                table: "daily_days",
                column: "question_id");

            migrationBuilder.CreateIndex(
                name: "ix_daily_reactions_from_id",
                table: "daily_reactions",
                column: "from_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "daily_reactions");

            migrationBuilder.DropTable(
                name: "daily_answers");

            migrationBuilder.DropTable(
                name: "daily_days");

            migrationBuilder.DropTable(
                name: "daily_questions");
        }
    }
}
