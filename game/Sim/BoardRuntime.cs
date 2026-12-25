using System;
using System.Collections.Generic;
using System.Linq;

namespace Tactica2.Sim;

internal sealed class BoardRuntime
{
    private readonly BoardDefinition _board;
    private readonly Dictionary<string, BoardNode> _nodes;
    private readonly Dictionary<string, List<string>> _neighbors;

    public BoardRuntime(BoardDefinition board)
    {
        _board = board;
        _nodes = board.Nodes.ToDictionary(node => node.Id, StringComparer.OrdinalIgnoreCase);
        _neighbors = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var node in board.Nodes)
        {
            _neighbors[node.Id] = new List<string>();
        }

        foreach (var edge in board.Edges)
        {
            AddNeighbor(edge.From, edge.To);
            if (!edge.OneWay)
            {
                AddNeighbor(edge.To, edge.From);
            }
        }
    }

    public bool IsPlantSite(string nodeId)
    {
        return _board.PlantSites.Contains(nodeId, StringComparer.OrdinalIgnoreCase);
    }

    public bool HasNode(string nodeId)
    {
        return _nodes.ContainsKey(nodeId);
    }

    public IReadOnlyList<string> FindPath(string from, string to)
    {
        if (from.Equals(to, StringComparison.OrdinalIgnoreCase))
        {
            return Array.Empty<string>();
        }

        if (!_nodes.ContainsKey(from) || !_nodes.ContainsKey(to))
        {
            return Array.Empty<string>();
        }

        var queue = new Queue<string>();
        var previous = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        queue.Enqueue(from);
        previous[from] = null;

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current.Equals(to, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            foreach (var next in _neighbors[current])
            {
                if (previous.ContainsKey(next))
                {
                    continue;
                }

                previous[next] = current;
                queue.Enqueue(next);
            }
        }

        if (!previous.ContainsKey(to))
        {
            return Array.Empty<string>();
        }

        var path = new List<string>();
        var cursor = to;
        while (!cursor.Equals(from, StringComparison.OrdinalIgnoreCase))
        {
            path.Add(cursor);
            cursor = previous[cursor]!;
        }

        path.Reverse();
        return path;
    }

    public bool HasLineOfSight(string from, string to, ISet<string> activeSmokes)
    {
        if (from.Equals(to, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var line in _board.Los)
        {
            var direct = line.From.Equals(from, StringComparison.OrdinalIgnoreCase)
                && line.To.Equals(to, StringComparison.OrdinalIgnoreCase);
            var reverse = !line.OneWay
                && line.From.Equals(to, StringComparison.OrdinalIgnoreCase)
                && line.To.Equals(from, StringComparison.OrdinalIgnoreCase);

            if (!direct && !reverse)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(line.BlockedBy)
                && activeSmokes.Contains(line.BlockedBy))
            {
                return false;
            }

            return true;
        }

        return false;
    }

    private void AddNeighbor(string from, string to)
    {
        if (!_neighbors.TryGetValue(from, out var neighbors))
        {
            return;
        }

        if (!neighbors.Contains(to, StringComparer.OrdinalIgnoreCase))
        {
            neighbors.Add(to);
        }
    }
}
