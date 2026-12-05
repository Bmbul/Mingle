using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Configurations;

internal sealed class FriendshipConfiguration : IEntityTypeConfiguration<Friendship>
{
    public void Configure(EntityTypeBuilder<Friendship> friendship)
    {
        friendship.ToTable("friendships");
        friendship.HasKey(f => f.Id);
        friendship.HasIndex(f => new { f.RequesterId, f.AddresseeId }).IsUnique();
        friendship.HasIndex(f => f.AddresseeId);
        // Deleting an account takes its friendships with it.
        friendship.HasOne<Account>().WithMany().HasForeignKey(f => f.RequesterId).OnDelete(DeleteBehavior.Cascade);
        friendship.HasOne<Account>().WithMany().HasForeignKey(f => f.AddresseeId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PlayPartnerConfiguration : IEntityTypeConfiguration<PlayPartner>
{
    public void Configure(EntityTypeBuilder<PlayPartner> partner)
    {
        partner.ToTable("play_partners");
        partner.HasKey(p => new { p.AccountId, p.PartnerId });
        partner.HasOne<Account>().WithMany().HasForeignKey(p => p.AccountId).OnDelete(DeleteBehavior.Cascade);
        partner.HasOne<Account>().WithMany().HasForeignKey(p => p.PartnerId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class RoomInviteConfiguration : IEntityTypeConfiguration<RoomInvite>
{
    public void Configure(EntityTypeBuilder<RoomInvite> invite)
    {
        invite.ToTable("room_invites");
        invite.HasKey(i => i.Id);
        invite.Property(i => i.RoomCode).HasMaxLength(8);
        invite.HasIndex(i => new { i.ToId, i.CreatedAt });
        invite.HasOne<Account>().WithMany().HasForeignKey(i => i.FromId).OnDelete(DeleteBehavior.Cascade);
        invite.HasOne<Account>().WithMany().HasForeignKey(i => i.ToId).OnDelete(DeleteBehavior.Cascade);
    }
}
