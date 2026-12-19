namespace Consolette;

/// <summary>What a look needs for a box: columns and rows for the frame, spaces beside the text, and words instead of signs.</summary>
internal readonly record struct FlowSpace(int Side, int Rows, int Pad, bool Ascii = false);

/// <summary>
/// The place of every box and of every line. "Along" is the direction of the arrows and "over" the other one, so one plan
/// works from left to right and from the top to the bottom.
/// </summary>
internal sealed class FlowPlan
{
    /// <summary>A box, or a line on its way through a layer.</summary>
    public sealed class Spot(FlowNode node)
    {
        public FlowNode Node { get; } = node;
        public string[] Lines = [];
        public int Over, OverSize = 1, Along, AlongSize;
        public double Wish;       // where the neighbors want it
        public int Before, After; // the room that texts on its lines need outside of the box
        public List<Place> In { get; } = [];
        public List<Net> Out { get; } = [];
    }

    /// <summary>All lines that leave a box together. They share the first part.</summary>
    public sealed class Net(Spot top)
    {
        public Spot Top { get; } = top;
        public int Port, Track = -1;
        public bool Arrow;
        public List<Way> Ways { get; } = [];

        public int From => Top.Over + Port;

        public (int Low, int High) Span()
        {
            int low = From, high = From;
            foreach (Way way in Ways) (low, high) = (Math.Min(low, way.To), Math.Max(high, way.To));
            return (low, high);
        }
    }

    /// <summary>One line of a net, up to the next layer.</summary>
    public sealed class Way(FlowLeg leg, Net from, Spot end)
    {
        public FlowLeg Leg { get; } = leg;
        public Net From { get; } = from;
        public Spot End { get; } = end;
        public Place Place = null!;

        public int Port => Place.Port;

        public int To => End.Over + Port;
    }

    /// <summary>The place at a box where one line, or some lines together, reach it.</summary>
    public sealed class Place
    {
        public int Port;
        public List<Way> Ways { get; } = [];

        /// <summary>The columns of the text on the line, to the left and to the right of it.</summary>
        public int Left => Text / 2;

        public int Right => Math.Max(0, Text - 1 - Text / 2);

        private int Text => CharacterWidth.Width(Ways[0].Leg.Label);
    }

    /// <summary>The room between two layers: arrows that point back, tracks for lines that turn, texts and arrows.</summary>
    public sealed class Gap
    {
        public List<Net> Nets { get; } = [];
        public int Start, Size, FirstTrack, Text;
    }

    private const int Clash = 100;

    private readonly Spot[][] _spots;
    private readonly FlowSpace _space;
    private int _along, _over;

    public bool Across { get; }
    public bool Backwards { get; }
    public Gap[] Gaps { get; }
    public IReadOnlyList<Spot[]> Layers => _spots;
    public Dictionary<FlowBox, string> Loops { get; }

    /// <summary>The distance from one track to the next: letters are higher than wide.</summary>
    public int TrackStep => Across ? 2 : 1;

    public int Width => Across ? _along : _over;
    public int Height => Across ? _over : _along;

    /// <summary>True when two lines would lie on each other.</summary>
    public bool Tangled { get; private set; }

    private FlowPlan(FlowLayers layers, bool across, bool backwards, int text, FlowSpace space)
    {
        (Across, Backwards, Loops, _space) = (across, backwards, layers.Loops, space);
        _spots = new Spot[layers.All.Count][];
        for (int i = 0; i < _spots.Length; i++)
        {
            _spots[i] = new Spot[layers.All[i].Count];
            for (int j = 0; j < _spots[i].Length; j++) _spots[i][j] = Measured(layers.All[i][j], text);
        }

        Gaps = new Gap[Math.Max(0, _spots.Length - 1)];
        for (int i = 0; i < Gaps.Length; i++) Gaps[i] = Ports(i);
    }

    public static FlowPlan Of(FlowLayers layers, bool across, bool backwards, int text, FlowSpace space)
    {
        var plan = new FlowPlan(layers, across, backwards, text, space);
        plan.PlaceOver();
        foreach (Gap gap in plan.Gaps) plan.Lay(gap);
        plan.PlaceAlong();
        return plan;
    }

    // ------------------------------------------------------------------ sizes and ports

    private Spot Measured(FlowNode node, int text)
    {
        var spot = new Spot(node);
        if (node.Box is not { } box) return spot;
        string words = box.Shape == FlowShape.Decision && !_space.Ascii ? "◇ " + box.Text : box.Text;
        if (Loops.TryGetValue(box, out string? again)) words = $"{words}\n{(_space.Ascii ? "(again)" : "↺")} {again}".TrimEnd();
        List<Row> rows = TextLayout.Wrap([new TextSegment(words, default)], text);
        spot.Lines = [.. rows.Select(row => string.Concat(row.Select(part => part.Text)))];
        int width = 1;
        foreach (string line in spot.Lines) width = Math.Max(width, CharacterWidth.Width(line));
        width += 2 * (_space.Side + _space.Pad);
        int height = spot.Lines.Length + 2 * _space.Rows;
        (spot.AlongSize, spot.OverSize) = Across ? (width, height) : (height, width);
        return spot;
    }

    /// <summary>Finds the lines between two layers, and where they leave and reach the boxes.</summary>
    private Gap Ports(int at)
    {
        var gap = new Gap();
        var reach = new List<(Net Net, Way Way)>[_spots[at + 1].Length];
        for (int i = 0; i < reach.Length; i++) reach[i] = [];
        foreach (Spot top in _spots[at])
        {
            int first = gap.Nets.Count;
            foreach (FlowLeg leg in top.Node.Below)
            {
                int same = gap.Nets.FindIndex(first, net => net.Arrow == leg.ArrowAtTop);
                if (same < 0)
                {
                    same = gap.Nets.Count;
                    gap.Nets.Add(new Net(top) { Arrow = leg.ArrowAtTop });
                }

                var way = new Way(leg, gap.Nets[same], _spots[at + 1][leg.End.Order]);
                gap.Nets[same].Ways.Add(way);
                reach[leg.End.Order].Add((gap.Nets[same], way));
            }

            if (gap.Nets.Count - first == 2 && Middle(gap.Nets[first]) > Middle(gap.Nets[first + 1])) gap.Nets.Reverse(first, 2);
            top.Out.AddRange(gap.Nets[first..]);
            int step = Across ? 1 : 2, port = Room(top, (top.Out.Count - 1) * step);
            foreach (Net net in top.Out)
            {
                net.Port = port;
                port += step;
            }
        }

        for (int i = 0; i < reach.Length; i++) Reach(_spots[at + 1][i], reach[i]);
        return gap;
    }

    private static double Middle(Net net) => net.Ways.Average(way => way.Leg.End.Order);

    /// <summary>
    /// Every line gets a place of its own at the box, so nobody has to guess where it comes from. Only lines that lead
    /// nowhere else and have no text come together before the box.
    /// </summary>
    private void Reach(Spot end, List<(Net Net, Way Way)> lines)
    {
        lines.Sort((a, b) => a.Net.Top.Node.Order != b.Net.Top.Node.Order ? a.Net.Top.Node.Order.CompareTo(b.Net.Top.Node.Order) : a.Net.Port.CompareTo(b.Net.Port));
        Place? shared = null, sharedBack = null;
        foreach ((Net net, Way way) in lines)
        {
            bool alone = net.Ways.Count == 1 && way.Leg.Label.Length == 0;
            ref Place? group = ref way.Leg.ArrowAtEnd ? ref shared : ref sharedBack;
            Place place = alone && group is not null ? group : new Place();
            if (place.Ways.Count == 0) end.In.Add(place);
            if (alone) group = place;
            place.Ways.Add(way);
            way.Place = place;
        }

        if (end.In.Count == 0) return;
        int length = 0;
        for (int i = 1; i < end.In.Count; i++) length += Distance(end.In[i - 1], end.In[i]);
        int port = Room(end, length);
        for (int i = 0; i < end.In.Count; i++)
        {
            if (i > 0) port += Distance(end.In[i - 1], end.In[i]);
            end.In[i].Port = port;
        }

        if (Across) return;
        end.Before = Math.Max(0, end.In[0].Left + 1 - end.In[0].Port);
        end.After = Math.Max(0, end.In[^1].Port + end.In[^1].Right + 2 - end.OverSize);
    }

    private int Distance(Place left, Place right) => Across ? 1 : left.Right + right.Left + 2;

    /// <summary>Makes a box big enough for the places of its lines and returns the first one.</summary>
    private int Room(Spot spot, int length)
    {
        if (spot.Node.Box is null) return 0;
        int edge = Across ? _space.Rows : _space.Side;
        spot.OverSize = Math.Max(spot.OverSize, length + 1 + 2 * edge);
        return (spot.OverSize - length - (Across ? 1 : 0)) / 2;
    }

    // ------------------------------------------------------------------ the places over the direction

    /// <summary>Every box goes to the middle of its neighbors, as near as the others in its layer allow. Then lines are straight.</summary>
    private void PlaceOver()
    {
        foreach (Spot[] layer in _spots)
        {
            int over = 0;
            for (int i = 0; i < layer.Length; i++)
            {
                if (i > 0) over += Distance(layer[i - 1], layer[i]);
                layer[i].Wish = over;
            }
        }

        const int rounds = 8;
        for (int round = 0; round < rounds; round++)
        {
            for (int i = 1; i < _spots.Length; i++) Settle(i, up: true, down: round == rounds - 1);
            for (int i = _spots.Length - 2; i >= 0; i--) Settle(i, up: round == rounds - 1, down: true);
        }

        double low = double.MaxValue;
        foreach (Spot[] layer in _spots)
            foreach (Spot spot in layer) low = Math.Min(low, spot.Wish - spot.Before);
        foreach (Spot[] layer in _spots)
            foreach (Spot spot in layer) spot.Over = (int)Math.Floor(spot.Wish - low + 0.5);
        Nudge();
        if (!Across) Straighten();
        foreach (Spot[] layer in _spots)
            foreach (Spot spot in layer) _over = Math.Max(_over, spot.Over + spot.OverSize + spot.After);
    }

    /// <summary>The distance from the start of a box to the start of the next one.</summary>
    private int Distance(Spot left, Spot right)
    {
        bool boxes = left.Node.Box is not null && right.Node.Box is not null;
        int free = Across ? boxes ? _space.Rows == 0 ? 1 : 0 : 1 : boxes ? 3 : 2;
        return left.OverSize + Math.Max(free, left.After + right.Before);
    }

    /// <summary>
    /// The places of one layer with the smallest sum of squares to where the neighbors want them, in the same order and
    /// without touching: neighbors that push each other become one block.
    /// </summary>
    private void Settle(int at, bool up, bool down)
    {
        Spot[] layer = _spots[at];
        var blocks = new Stack<(double Sum, double Weight, int First)>();
        Span<int> starts = layer.Length <= 128 ? stackalloc int[layer.Length] : new int[layer.Length];
        for (int i = 0; i < layer.Length; i++)
        {
            starts[i] = i == 0 ? 0 : starts[i - 1] + Distance(layer[i - 1], layer[i]);
            (double sum, double weight) = (0, 0);
            if (up && at > 0) Ask(Gaps[at - 1], layer[i], ref sum, ref weight, above: true);
            if (down && at < Gaps.Length) Ask(Gaps[at], layer[i], ref sum, ref weight, above: false);
            if (weight == 0) (sum, weight) = (layer[i].Wish * 0.01, 0.01);
            (sum, int first) = (sum - starts[i] * weight, i);
            while (blocks.Count > 0 && blocks.Peek() is var last && last.Sum / last.Weight >= sum / weight)
            {
                blocks.Pop();
                (sum, weight, first) = (sum + last.Sum, weight + last.Weight, last.First);
            }

            blocks.Push((sum, weight, first));
        }

        int end = layer.Length;
        foreach ((double sum, double weight, int first) in blocks)
        {
            for (int i = first; i < end; i++) layer[i].Wish = sum / weight + starts[i];
            end = first;
        }
    }

    /// <summary>Where the lines of a box want it. A line over several layers pulls more, so that it stays straight.</summary>
    private static void Ask(Gap gap, Spot spot, ref double sum, ref double weight, bool above)
    {
        foreach (Net net in gap.Nets)
        {
            if (!above && net.Top != spot) continue;
            foreach (Way way in net.Ways)
            {
                if (above && way.End != spot) continue;
                double own = (net.Top.Node.Box is null ? 3 : 1) * (way.End.Node.Box is null ? 3 : 1);
                sum += own * (above ? net.Top.Wish + net.Port - way.Port : way.End.Wish + way.Port - net.Port);
                weight += own;
            }
        }
    }

    /// <summary>Moves boxes a little when that makes a line straight that leads nowhere else.</summary>
    private void Nudge()
    {
        const int most = 3;
        for (int round = 0; round < 2; round++)
        {
            foreach (Spot[] layer in _spots)
            {
                for (int i = 0; i < layer.Length; i++)
                {
                    Spot spot = layer[i];
                    int low = i == 0 ? spot.Before : layer[i - 1].Over + Distance(layer[i - 1], spot);
                    int high = i == layer.Length - 1 ? int.MaxValue : layer[i + 1].Over - Distance(spot, layer[i + 1]);
                    (int own, int best, int cost) = (spot.Over, spot.Over, Turns(spot));
                    if (cost == 0) continue;
                    for (int over = Math.Max(low, own - most); over <= Math.Min(high, own + most); over++)
                    {
                        spot.Over = over;
                        int now = Turns(spot);
                        if (now < cost || (now == cost && Math.Abs(over - own) < Math.Abs(best - own))) (best, cost) = (over, now);
                    }

                    spot.Over = best;
                }
            }
        }
    }

    private static int Turns(Spot spot)
    {
        int cost = 0;
        foreach (Net net in spot.Out)
            if (net.Ways.Count == 1) Add(net.From - net.Ways[0].To);
        foreach (Place place in spot.In)
        {
            foreach (Way way in place.Ways)
                if (way.From.Ways.Count == 1) Add(way.From.From - way.To);
        }

        return cost;

        void Add(int off) => cost += off == 0 ? 0 : 3 + Math.Abs(off);
    }

    /// <summary>A box is wide, so a line that would turn for a few columns can reach it a bit beside its middle.</summary>
    private void Straighten()
    {
        foreach (Gap gap in Gaps)
        {
            foreach (Net net in gap.Nets)
            {
                if (net.Ways.Count != 1) continue;
                Way way = net.Ways[0];
                int off = net.From - way.To;
                if (off == 0) continue;
                List<Place> places = way.End.In;
                int at = places.IndexOf(way.Place), port = way.Port + off;
                if (way.Place.Ways.Count == 1 && Inside(way.End, port, off)
                    && (at == 0 || port - places[at - 1].Port >= Distance(places[at - 1], way.Place))
                    && (at == places.Count - 1 || places[at + 1].Port - port >= Distance(way.Place, places[at + 1])))
                {
                    way.Place.Port = port;
                    continue;
                }

                (at, port) = (net.Top.Out.IndexOf(net), net.Port - off);
                if (Inside(net.Top, port, off) && (at == 0 || port - net.Top.Out[at - 1].Port >= 2) && (at == net.Top.Out.Count - 1 || net.Top.Out[at + 1].Port - port >= 2)) net.Port = port;
            }
        }

        bool Inside(Spot spot, int port, int off) => spot.Node.Box is not null && port > _space.Side && port < spot.OverSize - 1 - _space.Side && Math.Abs(off) <= spot.OverSize / 3;
    }

    // ------------------------------------------------------------------ the lines between two layers

    /// <summary>Gives every line that turns a track of its own, in the order with the fewest crossings.</summary>
    private void Lay(Gap gap)
    {
        List<Net> turning = gap.Nets.FindAll(net => net.Ways.Count > 1 || net.Ways[0].To != net.From);
        bool better = true;
        for (int round = 0; better && round < turning.Count; round++)
        {
            better = false;
            for (int i = 1; i < turning.Count; i++)
            {
                if (Cost(turning[i], turning[i - 1]) >= Cost(turning[i - 1], turning[i])) continue;
                (turning[i - 1], turning[i]) = (turning[i], turning[i - 1]);
                better = true;
            }
        }

        int tracks = 0;
        for (int i = 0; i < turning.Count; i++)
        {
            (int low, int high) = turning[i].Span();
            int track = 0;
            for (int j = 0; j < i; j++)
            {
                (int from, int to) = turning[j].Span();
                if (from > high + 1 || to < low - 1 || Meet(turning[i], turning[j])) continue;
                track = Math.Max(track, turning[j].Track + 1);
                Tangled |= Cost(turning[j], turning[i]) >= Clash;
            }

            turning[i].Track = track;
            tracks = Math.Max(tracks, track + 1);
        }

        bool arrowBack = false, arrow = false;
        int text = 0;
        foreach (Net net in gap.Nets)
        {
            arrowBack |= net.Arrow;
            foreach (Way way in net.Ways)
            {
                arrow |= way.Leg.ArrowAtEnd;
                if (way.Leg.Label.Length > 0) text = Math.Max(text, Across ? CharacterWidth.Width(way.Leg.Label) + 2 : 1);
            }
        }

        gap.FirstTrack = (arrowBack ? 1 : 0) + (Across ? 1 : 0);
        gap.Text = gap.FirstTrack + (tracks == 0 ? 0 : (tracks - 1) * TrackStep + 1) + (Across && text > 0 ? 1 : 0);
        gap.Size = gap.Text + text + (Across ? 1 : 0) + (arrow || (!Across && !arrowBack && tracks == 0 && text == 0) ? 1 : 0);
        if (Across) gap.Size = Math.Max(gap.Size, 3);
    }

    /// <summary>True for two lines that come together before the same box: they can turn in the same row.</summary>
    private static bool Meet(Net a, Net b) => a.Ways.Count == 1 && b.Ways.Count == 1 && a.Ways[0].Place == b.Ways[0].Place;

    /// <summary>What it costs when one net turns before another one: crossings, and much more when lines would lie on each other.</summary>
    private static int Cost(Net first, Net second)
    {
        int cost = 0;
        (int low, int high) = second.Span();
        foreach (Way way in first.Ways)
        {
            if (way.To == second.From) cost += Clash;
            else if (way.To > low && way.To < high) cost++;
        }

        (low, high) = first.Span();
        return second.From > low && second.From < high ? cost + 1 : cost;
    }

    private void PlaceAlong()
    {
        for (int i = 0; i < _spots.Length; i++)
        {
            int size = 0;
            foreach (Spot spot in _spots[i]) size = Math.Max(size, spot.AlongSize);
            foreach (Spot spot in _spots[i])
            {
                spot.Along = _along;
                if (spot.Node.Box is null) spot.AlongSize = size;
            }

            _along += size;
            if (i == Gaps.Length) break;
            Gaps[i].Start = _along;
            _along += Gaps[i].Size;
        }
    }
}
