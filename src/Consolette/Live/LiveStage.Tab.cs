using Consolette.Rendering;

namespace Consolette;

// What the tab of the terminal shows while something moves.
internal sealed partial class LiveStage
{
    private readonly StateTeller? _teller;
    private StateTeller? _told; // the one that knows of this stage
    private bool _hasFailed; // something that has moved together with the last part
    private bool _tabRests; // since Ctrl+C, until it is sure that the program goes on

    /// <summary>Tells the terminal what the program does. Null: it does not want to know it, or the program has switched it off.</summary>
    public StateTeller? Teller
    {
        get => IsOurs ? StateTeller.OfConsole : UI.TellsState ? _teller : null;
        init => _teller = value;
    }

    /// <summary>Shows how far the first part is that says it. <paramref name="ends"/>: the program can end at every moment, so it says nothing.</summary>
    private void ShowTab(bool ends)
    {
        StateTeller? teller = Teller;
        if (_tabRests && !ends)
        {
            _tabRests = false;
            teller?.GoOn();
        }

        if (_told != teller) _painter.Put(_told?.Leave(this) ?? string.Empty); // it was switched off in the middle of the work
        _told = teller;
        (LivePart? part, TabState tab) = (null, default);
        if (teller is not null || UI.TabProgress)
        {
            foreach (LivePart one in _parts)
            {
                if ((tab = one.Tab).State == 0) continue;
                part = one;
                break;
            }
        }

        if (teller is not null) _painter.Put(part is null ? teller.Leave(this) : teller.Say(this, tab.Report(part.Doing)));
        if (!UI.TabProgress || ends) tab = default;
        if (tab != _tab) _painter.Put(tab.Codes);
        _tab = tab;
    }

    /// <summary>A part is over. Returns the codes for the tab when it was the last one.</summary>
    private string EndTab(LivePart part, bool ends)
    {
        if (Teller is not { } teller) return string.Empty;
        bool failed = part.HasFailed;
        _hasFailed |= failed;
        if (part.Tab.State != 0) teller.Ended(_hasFailed, failed ? part.Failure : _hasFailed ? null : part.Doing);
        return ends ? teller.Leave(this) : string.Empty;
    }

    /// <summary>The work was stopped, by Ctrl+C or by Ctrl+Z. A question and another program know by themselves what Ctrl+C means there.</summary>
    private string RestTab(bool stops) => Teller is not { } teller ? string.Empty : stops ? teller.Sleep() : IsCovered ? string.Empty : teller.Interrupt();

    /// <summary>Writes a code that nobody sees in the text.</summary>
    private static void Tell(string? codes, UiOutput output)
    {
        if (!string.IsNullOrEmpty(codes)) output.WriteCodes(codes, unseen: true);
    }
}
