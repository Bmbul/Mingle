using System.Xml.Linq;
using Mingle.Engine;

namespace Mingle.API.Tests;

public class EditorTextTests
{
    /// <summary>A missing text shows its raw key ("Editor_Game_Quiz") to players.</summary>
    [Theory]
    [InlineData("Strings.resx")]
    [InlineData("Strings.hy.resx")]
    [InlineData("Strings.ru.resx")]
    public void The_deck_editor_has_a_text_for_every_game_and_card_kind(string file)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(root!.FullName, "src", "Mingle.Client"))) root = root.Parent;
        var keys = XDocument.Load(Path.Combine(root.FullName, "src", "Mingle.Client", "Resources", file))
            .Descendants("data").Select(d => d.Attribute("name")!.Value).ToHashSet();

        var editable = CardKinds.All.Where(k => k.Style != DeckStyle.Pieces).ToList(); // the editor does not offer Pieces
        var needed = Enum.GetValues<DeckStyle>().Select(s => $"Editor_Game_{s}")
            .Concat(CardKinds.All.Select(k => $"Kind_{k.Id}"))
            .Concat(editable.Where(k => !k.CardsHaveOptions).Select(k => $"Editor_Hint_{k.Id}"))
            .Concat(editable.Where(k => k.Extras > 0).Select(k => k == CardKinds.NumberFact ? "Editor_Extra_number_1" : $"Editor_Extra_{k.Id}"));
        Assert.Empty(needed.Except(keys));
    }
}
