using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Configurations;

internal sealed class DeckConfiguration : IEntityTypeConfiguration<Deck>
{
    public void Configure(EntityTypeBuilder<Deck> deck)
    {
        deck.ToTable("decks");
        deck.HasKey(d => d.Id);
        LocalizedColumns.Text(deck, d => d.Name, "name", maxLength: 100);
        deck.Property(d => d.EditKeyHash).HasMaxLength(64).IsFixedLength();
        deck.Ignore(d => d.IsUserDeck);
        // An account's decks; deleting the account deletes them first, so this only guards against strays.
        deck.HasOne<Account>().WithMany().HasForeignKey(d => d.OwnerId).OnDelete(DeleteBehavior.SetNull);
        deck.HasIndex(d => d.OwnerId);
        deck.HasIndex(d => d.SharedAt).HasFilter("shared_at IS NOT NULL");
        deck.HasMany(d => d.Cards).WithOne().HasForeignKey(c => c.DeckId).OnDelete(DeleteBehavior.Cascade);
    }
}
