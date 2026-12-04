namespace PassVault.App;

/// <summary>
/// One of the 12 words, as the word lists show it. A screen reader announces each item by its
/// ToString: shown as anonymous objects, it read out "{ Number = 1, Word = half }" (checked with
/// UI Automation, which Narrator and NVDA use).
/// </summary>
internal sealed record ListedWord(int Number, string Word)
{
    public static List<ListedWord> From(string phrase) => phrase.Split(' ').Select((word, i) => new ListedWord(i + 1, word)).ToList();

    public override string ToString() => $"Word {Number} of 12: {Word}";
}
