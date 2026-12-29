namespace Consolette;

// Other data in the place of the old: a tree that is made new for every picture, an object that has changed. What the user has opened stays open.
internal abstract partial class LevelList
{
    /// <summary>The nodes below a node, or the ones at the top.</summary>
    private readonly struct Group(LevelList list, ILevelNode? above)
    {
        public int Count => above?.Count ?? list.Tops;

        public ILevelNode this[int index] => above?[index] ?? list.Top(index);
    }

    /// <summary>Finds the nodes of one group in another one: at the same place, or else by the name.</summary>
    private sealed class Twins(Group old, Group fresh)
    {
        private Dictionary<(string Name, int Number), ILevelNode>? _fresh;
        private Dictionary<string, int>? _seen; // how often a name was there, several can be the same
        private int _counted;

        public ILevelNode? Of(int index)
        {
            string name = old[index].Name;
            if (_fresh is null)
            {
                if (index < fresh.Count && fresh[index].Name == name) return fresh[index];
                (_fresh, _seen) = ([], new Dictionary<string, int>(StringComparer.Ordinal));
                for (int i = 0; i < fresh.Count; i++) _fresh[(fresh[i].Name, Next(fresh[i].Name))] = fresh[i];
                _seen.Clear();
            }

            while (_counted < index) Next(old[_counted++].Name);
            return _fresh.GetValueOrDefault((name, _seen!.GetValueOrDefault(name)));

            int Next(string next) => (_seen![next] = _seen.GetValueOrDefault(next) + 1) - 1;
        }
    }

    /// <summary>Goes on where another view of the same kind was in the last picture.</summary>
    public void Continue(LevelList old)
    {
        Carry(old);
        HasFocus |= old.HasFocus;
        (_line, _moves, _place, _free, _isFree) = (old._line, old._moves, old._place, old._free, old._isFree);
        (_page, _below, _alsoShow, _follows, _comesFromBelow) = (old._page, old._below, old._alsoShow, old._follows, old._comesFromBelow);
    }

    /// <summary>Opens and closes the nodes here like the ones there, and finds the one that the user is on.</summary>
    protected void Carry(LevelList old)
    {
        if (old._changed)
        {
            Carry(new Group(old, null), new Group(this, null));
            _changed = true;
        }

        _aim = (old._aim.Node is { } aim ? Twin(old, aim) : null, old._aim.Kind);
        _at = old._at == old._aim ? _aim : (old._at.Node is { } at ? Twin(old, at) : null, old._at.Kind);
        _stale = true;
    }

    /// <summary>The same for everything below one node, after more of it was read.</summary>
    protected void Carry(ILevelNode old, ILevelNode fresh) => Carry(new Group(this, old), new Group(this, fresh));

    private void Carry(Group from, Group to)
    {
        var waiting = new Stack<(Group Old, Group Fresh)>([(from, to)]);
        while (waiting.TryPop(out (Group Old, Group Fresh) pair))
        {
            var twins = new Twins(pair.Old, pair.Fresh);
            for (int i = 0; i < pair.Old.Count; i++)
            {
                ILevelNode old = pair.Old[i];
                bool isOther = old.IsClosed != old.WasClosed; // also an empty one that was opened
                if (!(isOther || CanClose(old)) || twins.Of(i) is not { } fresh) continue;
                // When the program wants something else now, that is newer than what the user did.
                if (isOther && old.WasClosed == fresh.WasClosed && fresh.IsClosed != old.IsClosed) SetOnly(fresh, old.IsClosed);
                else if (old.Count > 0 && IsLeftOut(fresh)) Load(fresh); // closed again, but what is open in it stays open
                LoadLike(old, fresh);
                waiting.Push((new Group(this, old), new Group(this, fresh)));
            }
        }
    }

    /// <summary>Reads as much below the new node as the user has read below the old one.</summary>
    protected virtual void LoadLike(ILevelNode old, ILevelNode fresh)
    {
    }

    /// <summary>The node that stands now where this one was. When it is gone, the one in its place.</summary>
    private ILevelNode? Twin(LevelList old, ILevelNode node)
    {
        var way = new List<ILevelNode>();
        for (ILevelNode? up = node; up is not null; up = up.Up) way.Insert(0, up);
        ILevelNode? above = null, found = null;
        foreach (ILevelNode step in way)
        {
            Group from = new(old, above), to = new(this, found);
            int index = 0;
            while (index < from.Count && !ReferenceEquals(from[index], step)) index++;
            if (index == from.Count || to.Count == 0) return found;
            if (new Twins(from, to).Of(index) is not { } twin) return to[Math.Min(index, to.Count - 1)];
            (above, found) = (step, twin);
        }

        return found;
    }
}
