using Mingle.Contracts;

namespace Mingle.API.Tests;

public class ShopRulesTests
{
    [Theory]
    [InlineData("icon", "🦊", true)]
    [InlineData("icon", "👩‍🚀", true)]
    [InlineData("icon", "planet", true)]
    [InlineData("icon", "A", false)]
    [InlineData("icon", "<b>", false)]
    [InlineData("color", "#FF6B6B", true)]
    [InlineData("color", "red", false)]
    [InlineData("color", "#FF6B6B;x", false)]
    [InlineData("frame", "gold", true)]
    [InlineData("frame", "plaid", false)]
    [InlineData("background", "#FF7E5F #FEB47B", true)]
    [InlineData("background", "#FF7E5F", false)]
    [InlineData("background", "#FF7E5F url(x)", false)]
    [InlineData("hat", "🎩", false)]
    public void Only_values_safe_to_draw_pass(string kind, string value, bool valid) => Assert.Equal(valid, ShopRules.Valid(kind, value));
}
