namespace Consolette;

/// <summary>A box in its layer, or the place where a long line goes through a layer.</summary>
internal sealed class FlowNode(FlowBox? box, int layer)
{
    public FlowBox? Box { get; } = box;
    public int Layer { get; set; } = layer;
    public int Order;
    public double Pull; // where the neighbors want it, while the order is searched
    public List<FlowLeg> Above { get; } = [];
    public List<FlowLeg> Below { get; } = [];
}

/// <summary>The part of a line between two layers that follow each other.</summary>
internal sealed class FlowLeg(FlowLink link, FlowNode top, FlowNode end, bool turned)
{
    public FlowLink Link { get; } = link;
    public FlowNode Top { get; } = top;
    public FlowNode End { get; } = end;

    /// <summary>True for a line that goes back to an earlier box: it is drawn from its end to its start.</summary>
    public bool Turned { get; } = turned;

    /// <summary>An arrow at the first or at the second layer.</summary>
    public bool ArrowAtTop => Top.Box is not null && (Turned ? Link.End : Link.Start);

    public bool ArrowAtEnd => End.Box is not null && (Turned ? Link.Start : Link.End);

    /// <summary>The text stands beside the box where the line really starts.</summary>
    public string Label => (Turned ? End.Box : Top.Box) is not null ? Link.Label : string.Empty;
}

/// <summary>
/// Puts the boxes of a chart into layers, so that the arrows go from one layer to the next, and orders every layer so that
/// few lines cross. Lines over several layers get a place in each of them.
/// </summary>
internal sealed class FlowLayers
{
    public List<List<FlowNode>> All { get; } = [];

    public int Nodes { get; private set; }

    /// <summary>The texts of arrows that go back to their own box.</summary>
    public Dictionary<FlowBox, string> Loops { get; } = [];

    public static FlowLayers Of(List<FlowBox> boxes, List<FlowLink> links)
    {
        var layers = new FlowLayers();
        layers.Fill(boxes, links);
        layers.Sort();
        return layers;
    }

    private void Fill(List<FlowBox> boxes, List<FlowLink> links)
    {
        var next = new List<FlowLink>[boxes.Count];
        for (int i = 0; i < next.Length; i++) next[i] = [];
        var comesAfter = new bool[boxes.Count];
        foreach (FlowLink link in links)
        {
            if (link.From == link.To)
            {
                Loops[link.From] = link.Label;
                continue;
            }

            next[link.From.Index].Add(link);
            comesAfter[link.To.Index] = true;
        }

        (List<FlowBox> order, HashSet<FlowLink> turned) = Walk(boxes, next, comesAfter);

        // Every box stands one layer below the lowest box that leads to it.
        var layer = new int[boxes.Count];
        foreach (FlowBox box in order)
        {
            foreach (FlowLink link in next[box.Index])
                if (!turned.Contains(link)) layer[link.To.Index] = Math.Max(layer[link.To.Index], layer[box.Index] + 1);
        }

        // A box where nothing leads to stands close to what comes after it.
        for (int i = order.Count - 1; i >= 0; i--)
        {
            int own = order[i].Index;
            if (comesAfter[own] || next[own].Count == 0) continue;
            layer[own] = Math.Max(layer[own], next[own].Min(link => layer[link.To.Index]) - 1);
        }

        var nodes = new FlowNode[boxes.Count];
        for (int i = 0; i < nodes.Length; i++) nodes[i] = Add(boxes[i], layer[i]);
        foreach (FlowLink link in links)
        {
            if (link.From == link.To) continue;
            FlowNode from = nodes[link.From.Index], to = nodes[link.To.Index];
            bool back = from.Layer > to.Layer;
            (FlowNode top, FlowNode end) = back ? (to, from) : (from, to);
            for (int at = top.Layer + 1; at <= end.Layer; at++)
            {
                FlowNode below = at == end.Layer ? end : Add(null, at);
                var leg = new FlowLeg(link, top, below, back);
                top.Below.Add(leg);
                below.Above.Add(leg);
                top = below;
            }
        }
    }

    private FlowNode Add(FlowBox? box, int layer)
    {
        while (All.Count <= layer) All.Add([]);
        var node = new FlowNode(box, layer) { Order = All[layer].Count };
        All[layer].Add(node);
        Nodes++;
        return node;
    }

    /// <summary>
    /// The boxes in an order in which every arrow goes forward, and the arrows that go back. Without them there are no circles.
    /// </summary>
    private static (List<FlowBox> Order, HashSet<FlowLink> Turned) Walk(List<FlowBox> boxes, List<FlowLink>[] next, bool[] comesAfter)
    {
        var state = new byte[boxes.Count]; // 0 new, 1 on the way, 2 done
        var order = new List<FlowBox>(boxes.Count);
        var turned = new HashSet<FlowLink>();
        var way = new Stack<(FlowBox Box, int Link)>();
        for (int pass = 0; pass < 2; pass++)
        {
            foreach (FlowBox start in boxes)
            {
                if (state[start.Index] != 0 || (pass == 0 && comesAfter[start.Index])) continue;
                way.Push((start, 0));
                while (way.Count > 0)
                {
                    (FlowBox box, int at) = way.Pop();
                    state[box.Index] = 1;
                    if (at == next[box.Index].Count)
                    {
                        state[box.Index] = 2;
                        order.Add(box);
                        continue;
                    }

                    way.Push((box, at + 1));
                    FlowLink link = next[box.Index][at];
                    if (state[link.To.Index] == 1) turned.Add(link);
                    else if (state[link.To.Index] == 0) way.Push((link.To, 0));
                }
            }
        }

        order.Reverse();
        return (order, turned);
    }

    // ------------------------------------------------------------------ the order inside of a layer

    /// <summary>
    /// Every box goes to the middle of its neighbors, from the first layer to the last one and back. The best order of all
    /// rounds stays. With the same number of crossings the order of the user wins.
    /// </summary>
    private void Sort()
    {
        int best = Crossings();
        if (best == 0) return;
        List<FlowNode[]> kept = [.. All.Select(layer => layer.ToArray())];
        int rounds = Nodes > 500 ? 4 : 12;
        for (int round = 0; round < rounds && best > 0; round++)
        {
            bool down = round % 2 == 0;
            for (int i = 1; i < All.Count; i++) Pull(All[down ? i : All.Count - 1 - i], down);
            if (Nodes <= 500) Swap();
            int now = Crossings();
            if (now >= best) continue;
            best = now;
            for (int i = 0; i < All.Count; i++) All[i].CopyTo(kept[i]);
        }

        for (int i = 0; i < All.Count; i++) Take(All[i], kept[i]);
    }

    private static void Take(List<FlowNode> layer, FlowNode[] order)
    {
        for (int i = 0; i < order.Length; i++) (layer[i], order[i].Order) = (order[i], i);
    }

    private static void Pull(List<FlowNode> layer, bool down)
    {
        foreach (FlowNode node in layer)
        {
            List<FlowLeg> legs = down ? node.Above : node.Below;
            double sum = 0;
            foreach (FlowLeg leg in legs) sum += (down ? leg.Top : leg.End).Order;
            node.Pull = legs.Count == 0 ? node.Order : sum / legs.Count;
        }

        // Boxes with the same middle keep their order.
        FlowNode[] sorted = [.. layer.OrderBy(node => node.Pull).ThenBy(node => node.Order)];
        Take(layer, sorted);
    }

    /// <summary>Changes two neighbors when that takes a crossing away.</summary>
    private void Swap()
    {
        bool better = true;
        for (int round = 0; better && round < 8; round++)
        {
            better = false;
            foreach (List<FlowNode> layer in All)
            {
                for (int i = 1; i < layer.Count; i++)
                {
                    (FlowNode left, FlowNode right) = (layer[i - 1], layer[i]);
                    if (Crossings(right, left) >= Crossings(left, right)) continue;
                    (layer[i - 1], layer[i], left.Order, right.Order) = (right, left, i, i - 1);
                    better = true;
                }
            }
        }
    }

    /// <summary>The crossings between the lines of two neighbors when they stand in this order.</summary>
    private static int Crossings(FlowNode left, FlowNode right)
    {
        int count = 0;
        foreach (FlowLeg a in left.Above)
            foreach (FlowLeg b in right.Above) count += a.Top.Order > b.Top.Order ? 1 : 0;
        foreach (FlowLeg a in left.Below)
            foreach (FlowLeg b in right.Below) count += a.End.Order > b.End.Order ? 1 : 0;
        return count;
    }

    private int Crossings()
    {
        int count = 0;
        foreach (List<FlowNode> layer in All)
        {
            for (int i = 0; i < layer.Count; i++)
            {
                foreach (FlowLeg a in layer[i].Below)
                {
                    for (int j = i + 1; j < layer.Count; j++)
                        foreach (FlowLeg b in layer[j].Below) count += a.End.Order > b.End.Order ? 1 : 0;
                }
            }
        }

        return count;
    }
}
