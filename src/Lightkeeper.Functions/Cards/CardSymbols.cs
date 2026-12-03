namespace Lightkeeper.Functions.Cards;

/// <summary>
/// The symbols in front of card labels and values: text symbols, or emoji in their text form, so each takes the color of the text it leads in every Teams theme.
/// A font with no text form of an emoji may still draw it in color.
/// </summary>
public static class CardSymbols
{
    /// <summary>Follows a symbol that is also an emoji, so it renders as text rather than as a fixed-color emoji.</summary>
    public const string TextPresentation = "\uFE0E";

    public const string Person = "\U0001F464" + TextPresentation;
    public const string People = "\U0001F465" + TextPresentation;
    public const string Calendar = "\U0001F4C5" + TextPresentation;
    public const string Folder = "\U0001F5C0";
    public const string Number = "\u2116";
    public const string Reason = "\u21AF";
    public const string Duration = "\u25D4";
    public const string Repository = "\u25A3";
    public const string Branch = "\u2387";
    public const string Flag = "\u2691";
    public const string Star = "\u2605";
    public const string Warning = "\u26A0" + TextPresentation;
    public const string Search = "\U0001F50D" + TextPresentation;
    public const string Check = "\u2714" + TextPresentation;
    public const string Cross = "\u2718" + TextPresentation;
    public const string Pending = "\u25F7";
}
