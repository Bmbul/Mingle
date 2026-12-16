using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddShopSoon : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "soon",
                table: "shop_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // New looks, shown as coming soon until the admin puts them on sale. Hidden too, so nothing sells them early.
            migrationBuilder.Sql("""
                INSERT INTO shop_items (id, kind, value, rarity, price, "order", hidden, soon, created_at)
                SELECT gen_random_uuid(), kind, value, rarity, price, ord, true, true, now() FROM (VALUES
                ('icon', 'mushroom', 0, 150, 20),
                ('icon', 'donut', 0, 150, 21),
                ('icon', 'gamepad', 1, 220, 122),
                ('icon', 'penguin', 1, 220, 123),
                ('icon', 'pomegranate', 1, 220, 124),
                ('icon', 'panda', 2, 300, 225),
                ('icon', 'owl', 2, 300, 226),
                ('icon', 'octopus', 2, 300, 227),
                ('icon', 'gift', 0, 150, 32),
                ('icon', 'tree', 1, 220, 133),
                ('icon', 'snowman', 1, 220, 134),
                ('icon', 'gingerbread', 2, 300, 235),
                ('icon', 'deer', 3, 450, 336),
                ('icon', 'santa', 4, 650, 437),
                ('icon', 'crown', 4, 650, 429),
                ('icon', 'unicorn', 4, 650, 430),
                ('icon', 'dragon', 5, 900, 531),
                ('frame', 'ocean', 1, 400, 120),
                ('frame', 'mint', 1, 400, 121),
                ('frame', 'candy', 2, 550, 222),
                ('frame', 'tricolor', 3, 700, 323),
                ('frame', 'galaxy', 4, 950, 424),
                ('frame', 'holo', 5, 1400, 525),
                ('background', '#FFAFBD #FFC3A0', 1, 300, 120),
                ('background', '#43CEA2 #185A9D', 1, 300, 121),
                ('background', '#1A2980 #26D0CE', 2, 380, 222),
                ('background', '#D31027 #F9A826', 2, 380, 223),
                ('background', '#3A1C71 #FFAF7B', 3, 500, 324),
                ('background', '#12C2E9 #F64F59', 4, 700, 425)
                ) AS items (kind, value, rarity, price, ord);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM shop_items WHERE soon;");
            migrationBuilder.DropColumn(
                name: "soon",
                table: "shop_items");
        }
    }
}
