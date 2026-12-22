namespace Consolette;

/// <summary>A piece of text in one style, on one row.</summary>
internal readonly record struct TextSegment(string Text, UiStyle Style);
