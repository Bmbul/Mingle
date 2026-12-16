namespace Mingle.DAL.Entities;

/// <summary>A look to buy with coins: an icon, a circle colour, a frame or a profile background. Table <c>shop_items</c>.</summary>
public sealed class ShopItem
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    /// <summary>icon, color, frame or background.</summary>
    public string Kind { get; set; } = "";
    /// <summary>What is drawn: the emoji, the colour, the frame's name or the two colours.</summary>
    public string Value { get; set; } = "";
    public int Price { get; set; }
    /// <summary>0 common to 5 mythic (see ShopRules.Rarities): the colour of its tile.</summary>
    public int Rarity { get; set; }
    /// <summary>Lower first within its kind.</summary>
    public int Order { get; set; }
    /// <summary>Not for sale; those who bought it keep it.</summary>
    public bool Hidden { get; set; }
    /// <summary>A hidden item that shows in the shop as «coming soon», without what it is.</summary>
    public bool Soon { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Something an account bought: a shop item or a weekly prize deck, by its id. Table <c>purchases</c>.</summary>
public sealed class Purchase
{
    public Guid AccountId { get; set; }
    public Guid ItemId { get; set; }
    /// <summary>The coins it cost then.</summary>
    public int Price { get; set; }
    public DateTimeOffset At { get; set; }
}

/// <summary>Coins an account got for its place on a week's board of games. Table <c>week_coins</c>.</summary>
public sealed class WeekCoins
{
    /// <summary>That week's Monday (Armenian time).</summary>
    public DateOnly Week { get; set; }
    public Guid AccountId { get; set; }
    public int Place { get; set; }
    public int Coins { get; set; }
}

/// <summary>Coins an account got for reaching a level of a badge; one row per badge level, so each is paid once.</summary>
public sealed class BadgeCoins
{
    public Guid AccountId { get; set; }
    public string Badge { get; set; } = "";
    /// <summary>1 for the badge's first step.</summary>
    public int Level { get; set; }
    public int Coins { get; set; }
    public DateTimeOffset At { get; set; }
}
