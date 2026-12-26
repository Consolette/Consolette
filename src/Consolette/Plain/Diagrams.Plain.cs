namespace Consolette;

// What diagrams say without a drawing.

public sealed partial class FlowChart
{
    /// <summary>One row for every arrow: "From Test to Deploy: ok".</summary>
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        if (_boxes.Count == 0) return RowKit.NoData(theme);
        var rows = new List<Row>();
        foreach (FlowBox box in _boxes)
        {
            List<FlowLink> links = _links.FindAll(link => link.From == box);
            if (links.Count == 0 && !_links.Exists(link => link.To == box)) rows.AddRange(TextLayout.Wrap(RowKit.Of(OneLine(box), theme.TextStyle.Bold()), width));
            foreach (FlowLink link in links)
            {
                Row way = RowKit.Of(Said("From") + " ", theme.MutedStyle).Put(OneLine(box), theme.TextStyle.Bold()).Put(" " + Said("to") + " ", theme.MutedStyle).Put(OneLine(link.To), theme.TextStyle.Bold());
                if (link.Label.Length > 0) way = PlainLooks.Pair(way, RowKit.Of(link.Label, FlowPainter.LabelStyle(link, theme)));
                rows.AddRange(TextLayout.Wrap(way, width));
            }
        }

        return rows;
    }
}
