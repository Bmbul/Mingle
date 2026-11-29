using System.Collections.Immutable;
using System.Globalization;
using ClosedXML.Excel;
using Mingle.Contracts;
using Mingle.Engine;

namespace Mingle.API.Admin;

/// <summary>
/// Decks as Excel workbooks: one sheet per deck. A sheet starts with the deck's id and names, then a header row
/// and one row per card:
/// <code>
/// Deck      | (id of an exported deck; empty for a new deck)
/// Name hy   | Հարցեր ընկերների համար
/// Name ru   | Вопросы для друзей
/// Name en   | Questions for friends
///
/// id | kind | depth | topics | text_hy | text_ru | text_en | options_hy | options_ru | options_en | status | note
/// </code>
/// status is the admin's tag (good, improve, language, remove, or empty) and note what to do about it.
/// Options go in one cell, separated by " | " (or by line breaks). Topics are separated by commas. Columns are found
/// by their header, so their order does not matter, and sheets without "kind" and text columns (like the guide) are skipped.
/// </summary>
public static class DeckExcel
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string GuideSheet = "How to";
    private static readonly string[] Header = ["id", "kind", "depth", "topics", "text_hy", "text_ru", "text_en", "options_hy", "options_ru", "options_en", "status", "note"];

    /// <summary>Reads every deck sheet. Throws nothing for content problems: those are for the checks.</summary>
    public static AdminImport Read(Stream file)
    {
        var result = new AdminImport();
        XLWorkbook book;
        try
        {
            book = new XLWorkbook(file);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            result.Errors.Add("This is not an Excel (.xlsx) file, or it is damaged.");
            return result;
        }

        using (book)
        {
            foreach (var sheet in book.Worksheets)
                if (ReadSheet(sheet) is { } deck) result.Decks.Add(deck);
        }
        if (result.Decks.Count == 0)
            result.Errors.Add("No deck sheets found. A deck sheet needs a header row with \"kind\" and \"text_hy\" / \"text_ru\" / \"text_en\" columns; download the template to see one.");
        return result;
    }

    private static AdminDeck? ReadSheet(IXLWorksheet sheet)
    {
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        if (lastRow == 0) return null;

        // The header row is the first row with a "kind" cell; the rows above it hold the deck's id and names.
        int headerRow = 0;
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var row = 1; row <= lastRow && headerRow == 0; row++)
        {
            for (var col = 1; col <= lastColumn; col++)
            {
                var name = Text(sheet.Cell(row, col)).ToLowerInvariant().Replace(' ', '_');
                if (name == "kind") headerRow = row;
            }
            if (headerRow == 0) continue;
            for (var col = 1; col <= lastColumn; col++)
            {
                var name = Text(sheet.Cell(row, col)).ToLowerInvariant().Replace(' ', '_');
                name = name is "hy" or "ru" or "en" ? "text_" + name : name;
                if (name.Length > 0) columns.TryAdd(name, col);
            }
        }
        // A deck sheet has a text column; the guide's table of kinds has a "kind" column but no texts.
        if (headerRow == 0 || !columns.Keys.Any(k => k.StartsWith("text_", StringComparison.Ordinal))) return null;

        var deck = new AdminDeck { Sheet = sheet.Name };
        for (var row = 1; row < headerRow; row++)
        {
            var label = Text(sheet.Cell(row, 1)).ToLowerInvariant();
            var value = Text(sheet.Cell(row, 2));
            if (label is "deck" or "deck id" or "id") deck.Id = value.Length > 0 ? value : null;
            else if (label.StartsWith("name", StringComparison.Ordinal) && Langs.TryParse(label[4..].Trim(' ', '_', ':'), out var lang) && value.Length > 0)
                deck.Names[lang.Code()] = value;
        }

        for (var row = headerRow + 1; row <= lastRow; row++)
        {
            string Cell(string name) => columns.TryGetValue(name, out var col) ? Text(sheet.Cell(row, col)) : "";
            if (columns.Values.All(col => Text(sheet.Cell(row, col)).Length == 0)) continue;

            var card = new AdminCard
            {
                Row = row,
                Id = Cell("id") is { Length: > 0 } id ? id : null,
                Kind = Cell("kind").ToLowerInvariant(),
                Depth = Cell("depth") is { Length: > 0 } depth
                    ? (int.TryParse(depth, NumberStyles.Integer, CultureInfo.InvariantCulture, out var d) ? d : 0)
                    : 1,
                Tag = Cell("status") is { Length: > 0 } status ? status : Cell("tag") is { Length: > 0 } t2 ? t2 : null,
                Note = Cell("note") is { Length: > 0 } note ? note : null,
                Topics = [.. Cell("topics").Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(t => t.ToLowerInvariant())],
            };
            foreach (var lang in Langs.All)
            {
                var code = lang.Code();
                if (Cell("text_" + code) is { Length: > 0 } text) card.Text[code] = text;
                if (Cell("options_" + code) is { Length: > 0 } options) card.Options[code] = SplitOptions(options);
            }
            deck.Cards.Add(card);
        }
        return deck;
    }

    /// <summary>Options are separated by line breaks when the cell has any, else by "|".</summary>
    public static List<string> SplitOptions(string cell) =>
        [.. cell.Split(cell.Contains('\n') ? '\n' : '|', StringSplitOptions.TrimEntries).Where(o => o.Length > 0)];

    /// <summary>A workbook with these decks, one sheet each, that <see cref="Read"/> reads back unchanged.</summary>
    /// <param name="tags">The admin's tag and note per card id, for the status and note columns.</param>
    public static byte[] Write(IEnumerable<Deck> decks, IReadOnlyCollection<string> topics,
        IReadOnlyDictionary<string, (string? Tag, string? Note)>? tags = null)
    {
        using var book = new XLWorkbook();
        AddGuide(book, topics);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { GuideSheet };
        foreach (var deck in decks) AddDeck(book, SheetName(deck.NameFor(Lang.En), used), deck, tags);
        return Save(book);
    }

    /// <summary>The guide and one example deck, as a starting point for new decks.</summary>
    public static byte[] Template(IReadOnlyCollection<string> topics)
    {
        var example = new Deck("", new Dictionary<Lang, string>
        {
            [Lang.Hy] = "Օրինակ հավաքածու",
            [Lang.Ru] = "Пример колоды",
            [Lang.En] = "Example deck",
        }.ToImmutableDictionary(),
        [
            new Card("", "open", 1, ["travel"], new Dictionary<Lang, CardText>
            {
                [Lang.Hy] = new("Ո՞ր քաղաքում կուզենայիր ապրել մեկ տարի։"),
                [Lang.Ru] = new("В каком городе ты хотел бы прожить год?"),
                [Lang.En] = new("Which city would you like to live in for a year?"),
            }.ToImmutableDictionary()),
            new Card("", "wyr", 1, [], new Dictionary<Lang, CardText>
            {
                [Lang.Hy] = new("Ո՞րն ես նախընտրում", ["Ապրել ծովի մոտ", "Ապրել լեռներում"]),
                [Lang.Ru] = new("Что ты выберешь?", ["Жить у моря", "Жить в горах"]),
                [Lang.En] = new("Would you rather…", ["Live by the sea", "Live in the mountains"]),
            }.ToImmutableDictionary()),
            new Card("", "open", 2, [], new Dictionary<Lang, CardText>
            {
                [Lang.Hy] = new("Ո՞րն է քո ամենամեծ երազանքը։"),
            }.ToImmutableDictionary()),
        ]);
        using var book = new XLWorkbook();
        AddGuide(book, topics);
        AddDeck(book, "Example deck", example, null);
        return Save(book);
    }

    private static void AddDeck(XLWorkbook book, string sheetName, Deck deck, IReadOnlyDictionary<string, (string? Tag, string? Note)>? tags)
    {
        var sheet = book.AddWorksheet(sheetName);
        sheet.Cell(1, 1).Value = "Deck";
        sheet.Cell(1, 2).Value = deck.Id;
        var row = 2;
        foreach (var lang in Langs.All)
        {
            sheet.Cell(row, 1).Value = $"Name {lang.Code()}";
            sheet.Cell(row, 2).Value = deck.Names.GetValueOrDefault(lang, "");
            row++;
        }
        sheet.Range(1, 1, row - 1, 1).Style.Font.Bold = true;

        var headerRow = row + 1;
        for (var col = 0; col < Header.Length; col++) sheet.Cell(headerRow, col + 1).Value = Header[col];
        var header = sheet.Range(headerRow, 1, headerRow, Header.Length);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#F3E3D3");

        row = headerRow + 1;
        foreach (var card in deck.Cards)
        {
            sheet.Cell(row, 1).Value = card.Id;
            sheet.Cell(row, 2).Value = card.KindId;
            sheet.Cell(row, 3).Value = card.Depth;
            sheet.Cell(row, 4).Value = string.Join(", ", card.Topics);
            var col = 5;
            foreach (var lang in Langs.All) sheet.Cell(row, col++).Value = card.Texts.TryGetValue(lang, out var t) ? t.Text : "";
            foreach (var lang in Langs.All)
                sheet.Cell(row, col++).Value = card.Texts.TryGetValue(lang, out var t) ? string.Join(" | ", t.Options) : "";
            if (tags is not null && tags.TryGetValue(card.Id, out var tag))
            {
                sheet.Cell(row, col).Value = tag.Tag ?? "";
                sheet.Cell(row, col + 1).Value = tag.Note ?? "";
            }
            row++;
        }

        sheet.SheetView.FreezeRows(headerRow);
        sheet.Column(1).Width = 14;
        sheet.Column(2).Width = 10;
        sheet.Column(3).Width = 7;
        sheet.Column(4).Width = 16;
        for (var col = 5; col <= 10; col++)
        {
            sheet.Column(col).Width = col <= 7 ? 48 : 30;
            sheet.Column(col).Style.Alignment.WrapText = true;
        }
        sheet.Column(11).Width = 11;
        sheet.Column(12).Width = 36;
        sheet.Column(12).Style.Alignment.WrapText = true;
        var statusCells = sheet.Range(headerRow + 1, 11, headerRow + Math.Max(deck.Cards.Length, 1) + 200, 11);
        statusCells.CreateDataValidation().List("\"good,improve,language,remove\"", true);
        sheet.Cell(1, 2).Style.Font.FontColor = XLColor.Gray;
        sheet.Column(1).Style.Font.FontColor = XLColor.Gray;
        sheet.Range(1, 1, headerRow - 2, 1).Style.Font.FontColor = XLColor.Black;
        sheet.Cell(headerRow, 1).Style.Font.FontColor = XLColor.Black;
    }

    private static void AddGuide(XLWorkbook book, IReadOnlyCollection<string> topics)
    {
        var sheet = book.AddWorksheet(GuideSheet);
        string[] lines =
        [
            "How to fill in a deck",
            "",
            "Every sheet (besides this one) is one deck. Copy the example sheet for each new deck.",
            "Deck: leave empty for a new deck. An exported deck keeps its id here, so importing it again updates that deck.",
            "Name hy / ru / en: the deck's name in each language.",
            "id: leave empty for a new card. Exported cards keep their id, so a changed text updates that card everywhere.",
            "kind: what game the card is for (list below). One deck holds cards of one game only.",
            "depth: 1 light, 2 personal, 3 deep.",
            "topics: optional, separated by commas (list below).",
            "text_hy / text_ru / text_en: the card in each language. A missing language can be translated by the AI review.",
            "options_hy / ru / en: only for kinds that need them, separated by \" | \".",
            "Would you rather (wyr): the English options finish \"Would you rather…\", so each starts with a verb (Watch the sunrise by Lake Sevan | Watch the sunset in Garni).",
            "Armenian questions: «՞» on the question word (Ո՞ր քաղաքում…։) or \"?\" at the end are both fine.",
            "status: your verdict on the card: good, improve (needs better wording), language (a translation is off) or remove (takes it out of every game at once). Leave empty if you have not looked at it yet.",
            "note: what to improve or which language is wrong, for whoever fixes it.",
            "",
            "Kinds",
        ];
        var row = 1;
        foreach (var line in lines) sheet.Cell(row++, 1).Value = line;
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 14;
        sheet.Cell(row - 1, 1).Style.Font.Bold = true;

        string[] kindHeader = ["kind", "game", "what it is", "options", "example"];
        for (var col = 0; col < kindHeader.Length; col++) sheet.Cell(row, col + 1).Value = kindHeader[col];
        sheet.Range(row, 1, row, kindHeader.Length).Style.Font.Bold = true;
        row++;
        foreach (var entry in KindGuide.All)
        {
            sheet.Cell(row, 1).Value = entry.Kind;
            sheet.Cell(row, 2).Value = entry.Game;
            sheet.Cell(row, 3).Value = entry.What;
            sheet.Cell(row, 4).Value = entry.Options;
            sheet.Cell(row, 5).Value = entry.Example;
            row++;
        }

        row++;
        sheet.Cell(row++, 1).Value = "Topics";
        sheet.Cell(row - 1, 1).Style.Font.Bold = true;
        sheet.Cell(row, 1).Value = string.Join(", ", topics.Order(StringComparer.Ordinal));
        sheet.Cell(row, 1).Style.Alignment.WrapText = true;
        sheet.Range(row, 1, row, 5).Merge();
        sheet.Row(row).Height = 60;

        sheet.Column(1).Width = 14;
        sheet.Column(2).Width = 24;
        sheet.Column(3).Width = 70;
        sheet.Column(4).Width = 28;
        sheet.Column(5).Width = 50;
        sheet.Column(3).Style.Alignment.WrapText = true;
    }

    /// <summary>Excel sheet names: at most 31 characters, none of []:*?/\, unique.</summary>
    private static string SheetName(string wanted, HashSet<string> used)
    {
        var clean = new string([.. wanted.Where(c => "[]:*?/\\".IndexOf(c) < 0)]).Trim().Trim('\'');
        if (clean.Length == 0) clean = "Deck";
        if (clean.Length > 31) clean = clean[..31].TrimEnd();
        var name = clean;
        for (var i = 2; !used.Add(name); i++)
        {
            var suffix = $" ({i})";
            name = (clean.Length + suffix.Length > 31 ? clean[..(31 - suffix.Length)] : clean) + suffix;
        }
        return name;
    }

    private static string Text(IXLCell cell) => cell.GetFormattedString().Replace("\r\n", "\n").Trim();

    private static byte[] Save(XLWorkbook book)
    {
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }
}
