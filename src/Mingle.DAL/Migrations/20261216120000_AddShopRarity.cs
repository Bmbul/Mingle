using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddShopRarity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "rarity",
                table: "shop_items",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Rarities for the first items, with prices to match; colours are common unless named here.
            migrationBuilder.Sql("""
                UPDATE shop_items SET rarity = 0, price = 120 WHERE kind = 'color';
                UPDATE shop_items i SET rarity = r.rarity, price = r.price FROM (VALUES
                ('cat', 3, 450),
                ('bear', 3, 450),
                ('frog', 0, 150),
                ('ghost', 0, 150),
                ('dice', 0, 150),
                ('heart', 0, 150),
                ('moon', 0, 150),
                ('star', 0, 150),
                ('pizza', 1, 220),
                ('cactus', 1, 220),
                ('bolt', 1, 220),
                ('mic', 1, 220),
                ('fox', 2, 300),
                ('alien', 2, 300),
                ('robot', 2, 300),
                ('flame', 2, 300),
                ('cool', 3, 450),
                ('rocket', 0, 150),
                ('diamond', 4, 650),
                ('planet', 5, 900),
                ('#9B5DE5', 1, 160),
                ('#F15BB5', 1, 160),
                ('#2EC4B6', 1, 160),
                ('#FF7E5F #FEB47B', 1, 300),
                ('#2193B0 #6DD5ED', 1, 300),
                ('#F7971E #FFD200', 1, 300),
                ('#00B09B #96C93D', 1, 300),
                ('#134E5E #71B280', 2, 380),
                ('#F857A6 #FF5858', 2, 380),
                ('#8E2DE2 #4A00E0', 3, 500),
                ('#0F2027 #2C5364', 3, 500),
                ('leaf', 1, 400),
                ('pink', 1, 400),
                ('ice', 2, 550),
                ('night', 2, 550),
                ('gold', 3, 700),
                ('fire', 4, 950),
                ('neon', 4, 950),
                ('rainbow', 5, 1400)
                ) AS r (value, rarity, price) WHERE i.value = r.value;
                UPDATE shop_items SET "order" = rarity * 100 + "order";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "rarity",
                table: "shop_items");
        }
    }
}
