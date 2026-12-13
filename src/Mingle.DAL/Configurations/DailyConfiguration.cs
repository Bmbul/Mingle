using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Configurations;

internal sealed class DailyQuestionConfiguration : IEntityTypeConfiguration<DailyQuestion>
{
    public void Configure(EntityTypeBuilder<DailyQuestion> question)
    {
        question.ToTable("daily_questions");
        LocalizedColumns.Text(question, q => q.Text, "text", maxLength: 200);
    }
}

internal sealed class DailyDayConfiguration : IEntityTypeConfiguration<DailyDay>
{
    public void Configure(EntityTypeBuilder<DailyDay> day)
    {
        day.ToTable("daily_days");
        day.HasKey(d => d.Day);
        // A question people have answered stays.
        day.HasOne<DailyQuestion>().WithMany().HasForeignKey(d => d.QuestionId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DailyAnswerConfiguration : IEntityTypeConfiguration<DailyAnswer>
{
    public void Configure(EntityTypeBuilder<DailyAnswer> answer)
    {
        answer.ToTable("daily_answers");
        answer.HasKey(a => new { a.Day, a.AccountId });
        answer.HasOne<DailyDay>().WithMany().HasForeignKey(a => a.Day).OnDelete(DeleteBehavior.Cascade);
        answer.HasOne<Account>().WithMany().HasForeignKey(a => a.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DailyReactionConfiguration : IEntityTypeConfiguration<DailyReaction>
{
    public void Configure(EntityTypeBuilder<DailyReaction> reaction)
    {
        reaction.ToTable("daily_reactions");
        reaction.HasKey(r => new { r.Day, r.ToId, r.FromId });
        reaction.Property(r => r.Emoji).HasMaxLength(16);
        reaction.HasOne<DailyAnswer>().WithMany().HasForeignKey(r => new { r.Day, r.ToId }).OnDelete(DeleteBehavior.Cascade);
        reaction.HasOne<Account>().WithMany().HasForeignKey(r => r.FromId).OnDelete(DeleteBehavior.Cascade);
    }
}
