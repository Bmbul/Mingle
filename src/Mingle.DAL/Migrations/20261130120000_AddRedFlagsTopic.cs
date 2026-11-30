using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Mingle.DAL.Content;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>"Red flags" for "Our topics": the AI writes the cards, so the topic needs no deck of its own.</summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261130120000_AddRedFlagsTopic")]
    public sealed class AddRedFlagsTopic : ContentMigration
    {
        public override ContentChange Content() => new()
        {
            Topics =
            [
                Topic("red-flags", "Red flags", "Կարմիր դրոշներ", "Красные флаги",
                    about: "warning signs on a first date, in a partner, a friend or at work, and what you would forgive; best as cards " +
                           "people answer by choosing or talking (rate it, would you rather, cringe or fine)"),
            ],
        };
    }
}
