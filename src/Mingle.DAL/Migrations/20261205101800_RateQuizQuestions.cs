using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Mingle.DAL.Content;

#nullable disable

namespace Mingle.DAL.Migrations
{
    /// <summary>
    /// Difficulty for every quiz question, so «Գրավիր Երևանը» asks harder ones for districts worth more: the rest stay
    /// easy (1); these become medium (2) or hard (3). Easy: most people at the table know it; medium: many do; hard:
    /// few do, or it is an odd fact you can only guess.
    /// </summary>
    [DbContext(typeof(MingleDbContext))]
    [Migration("20261205101800_RateQuizQuestions")]
    public sealed class RateQuizQuestions : ContentMigration
    {
        private static readonly string[] Medium =
        [
            "quiz-002", "quiz-004", "quiz-008", "quiz-009", "quiz-010", "quiz-011",
            "quiz-012", "quiz-017", "quiz-018", "quiz-020", "quiz-021", "quiz-022",
            "quiz-023", "quiz-027", "quiz-028", "quiz-030", "quiz-031", "quiz-035",
            "quiz-037", "quiz-038", "quiz-042", "quiz-045", "quiz-046", "quiz-047",
            "quiz-048", "quiz-050", "quiz-051", "quiz-052", "quiz-053", "quiz-057",
            "quiz-059", "quiz-061", "quiz-063", "quiz-068", "quiz-070", "quiz-071",
            "quiz-072", "quiz-073", "quiz-075", "quiz-076", "quiz-077", "quiz-080",
            "quiz-081", "quiz-082", "quiz-084", "quiz-085", "quiz-086", "quiz-087",
            "quiz-091", "quiz-092", "quiz-093", "quiz-097", "quiz-098", "quiz-099",
            "quiz-100", "quiz-101", "quiz-102", "quiz-103", "quiz-104", "quiz-105",
            "quiz-106", "quiz-107", "quiz-110", "quiz-117", "quiz-118", "quiz-120",
            "quiz-122", "quiz-125", "quiz-128", "quiz-131", "quiz-133", "quiz-135",
            "quiz-136", "quiz-137", "quiz-138", "quiz-141", "quiz-142", "quiz-146",
            "quiz-147", "quiz-148", "quiz-152", "quiz-154", "quiz-155", "quiz-156",
            "quiz-157", "quiz-158", "quiz-159", "quiz-160", "quiz-161", "quiz-162",
            "quiz-163", "quiz-164", "quiz-165", "quiz-166", "quiz-167", "quiz-168",
            "quiz-169", "quiz-170", "quiz-172", "quiz-174", "quiz-175", "quiz-179",
            "quiz-180", "quiz-arm-002", "quiz-arm-006", "quiz-arm-007", "quiz-arm-012", "quiz-arm-013",
            "quiz-arm-014", "quiz-arm-018", "quiz-arm-020", "quiz-arm-021", "quiz-arm-023", "quiz-arm-026",
            "quiz-arm-027", "quiz-arm-029", "quiz-arm-032", "quiz-arm-033", "quiz-arm-034", "quiz-arm-035",
            "quiz-arm-039", "quiz-arm-040", "quiz-arm-041", "quiz-arm-042", "quiz-arm-043", "quiz-arm-045",
            "quiz-arm-046", "quiz-arm-047", "quiz-arm-048", "quiz-arm-052", "quiz-arm-054", "quiz-arm-055",
            "quiz-arm-056", "quiz-arm-057", "quiz-arm-059", "quiz-hrd-005", "quiz-hrd-007", "quiz-hrd-014",
            "quiz-hrd-015", "quiz-hrd-017", "quiz-hrd-022", "quiz-hrd-023", "quiz-hrd-024", "quiz-hrd-025",
            "quiz-hrd-026", "quiz-hrd-028", "quiz-hrd-032", "quiz-hrd-033", "quiz-hrd-034", "quiz-hrd-044",
            "quiz-hrd-045", "quiz-hrd-046", "quiz-hrd-048", "quiz-hrd-053", "quiz-hrd-054", "quiz-hrd-057",
            "quiz-pop-001", "quiz-pop-008", "quiz-pop-010", "quiz-pop-011", "quiz-pop-012", "quiz-pop-013",
            "quiz-pop-015", "quiz-pop-016", "quiz-pop-018", "quiz-pop-019", "quiz-pop-021", "quiz-pop-023",
            "quiz-pop-029", "quiz-pop-032", "quiz-pop-033", "quiz-pop-034", "quiz-pop-039", "quiz-pop-040",
            "quiz-pop-041", "quiz-pop-043", "quiz-pop-044", "quiz-pop-045", "quiz-pop-048", "quiz-pop-050",
            "quiz-pop-051", "quiz-pop-053", "quiz-pop-057", "quiz-spt-001", "quiz-spt-002", "quiz-spt-003",
            "quiz-spt-004", "quiz-spt-005", "quiz-spt-009", "quiz-spt-010", "quiz-spt-011", "quiz-spt-013",
            "quiz-spt-014", "quiz-spt-015", "quiz-spt-017", "quiz-spt-023", "quiz-spt-024", "quiz-spt-025",
            "quiz-spt-028", "quiz-spt-030", "quiz-spt-033", "quiz-spt-034", "quiz-spt-036", "quiz-spt-037",
            "quiz-spt-039", "quiz-spt-040", "quiz-spt-041", "quiz-spt-046", "quiz-spt-051", "quiz-spt-053",
            "quiz-spt-054", "quiz-spt-055", "quiz-spt-057",
        ];

        private static readonly string[] Hard =
        [
            "quiz-034", "quiz-074", "quiz-078", "quiz-079", "quiz-094", "quiz-095",
            "quiz-096", "quiz-108", "quiz-109", "quiz-111", "quiz-112", "quiz-113",
            "quiz-114", "quiz-115", "quiz-116", "quiz-119", "quiz-121", "quiz-123",
            "quiz-124", "quiz-126", "quiz-127", "quiz-129", "quiz-130", "quiz-132",
            "quiz-134", "quiz-139", "quiz-140", "quiz-143", "quiz-144", "quiz-145",
            "quiz-149", "quiz-150", "quiz-151", "quiz-153", "quiz-171", "quiz-176",
            "quiz-177", "quiz-178", "quiz-arm-004", "quiz-arm-008", "quiz-arm-009", "quiz-arm-022",
            "quiz-arm-024", "quiz-arm-025", "quiz-arm-031", "quiz-arm-037", "quiz-arm-049", "quiz-arm-050",
            "quiz-arm-051", "quiz-arm-053", "quiz-arm-058", "quiz-hrd-001", "quiz-hrd-002", "quiz-hrd-003",
            "quiz-hrd-004", "quiz-hrd-006", "quiz-hrd-008", "quiz-hrd-009", "quiz-hrd-010", "quiz-hrd-011",
            "quiz-hrd-012", "quiz-hrd-013", "quiz-hrd-016", "quiz-hrd-018", "quiz-hrd-019", "quiz-hrd-020",
            "quiz-hrd-021", "quiz-hrd-027", "quiz-hrd-029", "quiz-hrd-030", "quiz-hrd-031", "quiz-hrd-035",
            "quiz-hrd-036", "quiz-hrd-037", "quiz-hrd-038", "quiz-hrd-039", "quiz-hrd-040", "quiz-hrd-041",
            "quiz-hrd-042", "quiz-hrd-043", "quiz-hrd-047", "quiz-hrd-049", "quiz-hrd-050", "quiz-hrd-051",
            "quiz-hrd-052", "quiz-hrd-055", "quiz-hrd-056", "quiz-hrd-058", "quiz-pop-030", "quiz-pop-031",
            "quiz-pop-052", "quiz-pop-054", "quiz-pop-055", "quiz-pop-056", "quiz-spt-006", "quiz-spt-007",
            "quiz-spt-008", "quiz-spt-012", "quiz-spt-018", "quiz-spt-020", "quiz-spt-021", "quiz-spt-022",
            "quiz-spt-026", "quiz-spt-027", "quiz-spt-029", "quiz-spt-031", "quiz-spt-032", "quiz-spt-038",
            "quiz-spt-042", "quiz-spt-043", "quiz-spt-048", "quiz-spt-049", "quiz-spt-050", "quiz-spt-052",
        ];

        public override ContentChange Content() => new()
        {
            CardDepths = Medium.Select(id => (id, 2)).Concat(Hard.Select(id => (id, 3))).ToImmutableDictionary(p => p.id, p => p.Item2),
        };
    }
}
