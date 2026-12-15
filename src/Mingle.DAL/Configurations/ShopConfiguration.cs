using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Configurations;

internal sealed class ShopItemConfiguration : IEntityTypeConfiguration<ShopItem>
{
    public void Configure(EntityTypeBuilder<ShopItem> item)
    {
        item.ToTable("shop_items");
        item.Property(i => i.Kind).HasMaxLength(16);
        item.Property(i => i.Value).HasMaxLength(16);
    }
}

internal sealed class PurchaseConfiguration : IEntityTypeConfiguration<Purchase>
{
    public void Configure(EntityTypeBuilder<Purchase> purchase)
    {
        purchase.ToTable("purchases");
        // The item is a shop item or a deck, so it has no foreign key.
        purchase.HasKey(p => new { p.AccountId, p.ItemId });
        purchase.HasOne<Account>().WithMany().HasForeignKey(p => p.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class WeekCoinsConfiguration : IEntityTypeConfiguration<WeekCoins>
{
    public void Configure(EntityTypeBuilder<WeekCoins> week)
    {
        week.ToTable("week_coins");
        week.HasKey(w => new { w.Week, w.AccountId });
        week.HasOne<Account>().WithMany().HasForeignKey(w => w.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BadgeCoinsConfiguration : IEntityTypeConfiguration<BadgeCoins>
{
    public void Configure(EntityTypeBuilder<BadgeCoins> badge)
    {
        badge.ToTable("badge_coins");
        badge.HasKey(b => new { b.AccountId, b.Badge, b.Level });
        badge.Property(b => b.Badge).HasMaxLength(32);
        badge.HasOne<Account>().WithMany().HasForeignKey(b => b.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
