using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddCoinsAndShop : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "coins",
                table: "game_finishes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "coins",
                table: "daily_answers",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "look_background",
                table: "accounts",
                type: "character varying(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "look_color",
                table: "accounts",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "look_frame",
                table: "accounts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "look_icon",
                table: "accounts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "purchases",
                columns: table => new
                {
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    price = table.Column<int>(type: "integer", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_purchases", x => new { x.account_id, x.item_id });
                    table.ForeignKey(
                        name: "fk_purchases_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "shop_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    value = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    price = table.Column<int>(type: "integer", nullable: false),
                    order = table.Column<int>(type: "integer", nullable: false),
                    hidden = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_items", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "week_coins",
                columns: table => new
                {
                    week = table.Column<DateOnly>(type: "date", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    place = table.Column<int>(type: "integer", nullable: false),
                    coins = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_week_coins", x => new { x.week, x.account_id });
                    table.ForeignKey(
                        name: "fk_week_coins_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_week_coins_account_id",
                table: "week_coins",
                column: "account_id");

            // The first things in the shop; the admin changes, hides and adds them later.
            migrationBuilder.Sql("""
                INSERT INTO shop_items (id, kind, value, price, "order", hidden, created_at)
                SELECT gen_random_uuid(), kind, value, price, ord, false, now() FROM (VALUES
                ('icon', 'fox', 180, 0),
                ('icon', 'cat', 180, 1),
                ('icon', 'bear', 180, 2),
                ('icon', 'frog', 180, 3),
                ('icon', 'ghost', 180, 4),
                ('icon', 'alien', 180, 5),
                ('icon', 'robot', 180, 6),
                ('icon', 'cool', 180, 7),
                ('icon', 'star', 180, 8),
                ('icon', 'heart', 180, 9),
                ('icon', 'bolt', 180, 10),
                ('icon', 'flame', 180, 11),
                ('icon', 'moon', 180, 12),
                ('icon', 'dice', 180, 13),
                ('icon', 'pizza', 180, 14),
                ('icon', 'cactus', 180, 15),
                ('icon', 'mic', 180, 16),
                ('icon', 'rocket', 400, 17),
                ('icon', 'diamond', 400, 18),
                ('icon', 'planet', 400, 19),
                ('color', '#FF6B6B', 120, 0),
                ('color', '#FFB347', 120, 1),
                ('color', '#FFD93D', 120, 2),
                ('color', '#6BCB77', 120, 3),
                ('color', '#2EC4B6', 120, 4),
                ('color', '#00BBF9', 120, 5),
                ('color', '#4D96FF', 120, 6),
                ('color', '#9B5DE5', 120, 7),
                ('color', '#F15BB5', 120, 8),
                ('color', '#E0E0E0', 120, 9),
                ('frame', 'leaf', 450, 0),
                ('frame', 'pink', 450, 1),
                ('frame', 'gold', 650, 2),
                ('frame', 'ice', 650, 3),
                ('frame', 'night', 650, 4),
                ('frame', 'fire', 900, 5),
                ('frame', 'neon', 900, 6),
                ('frame', 'rainbow', 1400, 7),
                ('background', '#FF7E5F #FEB47B', 350, 0),
                ('background', '#2193B0 #6DD5ED', 350, 1),
                ('background', '#134E5E #71B280', 350, 2),
                ('background', '#8E2DE2 #4A00E0', 350, 3),
                ('background', '#F857A6 #FF5858', 350, 4),
                ('background', '#0F2027 #2C5364', 350, 5),
                ('background', '#F7971E #FFD200', 350, 6),
                ('background', '#00B09B #96C93D', 350, 7)
                ) AS items (kind, value, price, ord);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "purchases");

            migrationBuilder.DropTable(
                name: "shop_items");

            migrationBuilder.DropTable(
                name: "week_coins");

            migrationBuilder.DropColumn(
                name: "coins",
                table: "game_finishes");

            migrationBuilder.DropColumn(
                name: "coins",
                table: "daily_answers");

            migrationBuilder.DropColumn(
                name: "look_background",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "look_color",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "look_frame",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "look_icon",
                table: "accounts");
        }
    }
}
