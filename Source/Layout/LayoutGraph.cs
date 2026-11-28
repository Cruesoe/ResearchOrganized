using System;
using System.Collections.Generic;

namespace ResearchOrganized.Layout
{
    /// <summary>Edges run parent -> child and record whether the research window draws them. Free of RimWorld and Unity types so the tests run without the game.</summary>
    public sealed class LayoutGraph
    {
        private readonly List<int>[] outEdges;
        private readonly List<int>[] inEdges;
        private readonly HashSet<Edge> undrawn = new HashSet<Edge>();

        public LayoutGraph(int nodeCount)
        {
            if (nodeCount < 0) throw new ArgumentOutOfRangeException(nameof(nodeCount));

            NodeCount = nodeCount;
            outEdges = new List<int>[nodeCount];
            inEdges = new List<int>[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                outEdges[i] = new List<int>();
                inEdges[i] = new List<int>();
            }
        }

        public int NodeCount { get; }

        public int EdgeCount { get; private set; }

        /// <summary>Self loops and duplicates are ignored.</summary>
        public bool AddEdge(int parent, int child)
        {
            return AddEdge(parent, child, true);
        }

        /// <summary>A link added both drawn and hidden counts as drawn.</summary>
        public bool AddEdge(int parent, int child, bool drawn)
        {
            if (parent == child) return false;
            if (outEdges[parent].Contains(child))
            {
                if (drawn) undrawn.Remove(new Edge(parent, child));
                return false;
            }

            outEdges[parent].Add(child);
            inEdges[child].Add(parent);
            if (!drawn) undrawn.Add(new Edge(parent, child));
            EdgeCount++;
            return true;
        }

        public bool HasEdge(int parent, int child)
        {
            return outEdges[parent].Contains(child);
        }

        public bool IsDrawn(int parent, int child)
        {
            return !undrawn.Contains(new Edge(parent, child));
        }

        /// <summary>Only the edges drawn on screen; hidden prerequisites and virtual links stay in the full graph for column placement.</summary>
        public LayoutGraph DrawnOnly()
        {
            var copy = new LayoutGraph(NodeCount);
            foreach (var edge in AllEdges())
                if (IsDrawn(edge.Parent, edge.Child)) copy.AddEdge(edge.Parent, edge.Child);
            return copy;
        }

        public IReadOnlyList<int> ChildrenOf(int node)
        {
            return outEdges[node];
        }

        public IReadOnlyList<int> ParentsOf(int node)
        {
            return inEdges[node];
        }

        /// <summary>In insertion order per parent.</summary>
        public List<Edge> AllEdges()
        {
            var result = new List<Edge>(EdgeCount);
            for (int parent = 0; parent < NodeCount; parent++)
            {
                var children = outEdges[parent];
                for (int i = 0; i < children.Count; i++) result.Add(new Edge(parent, children[i]));
            }
            return result;
        }

        public LayoutGraph WithReversedEdges(ICollection<Edge> reversed)
        {
            var copy = new LayoutGraph(NodeCount);
            foreach (var edge in AllEdges())
            {
                bool drawn = IsDrawn(edge.Parent, edge.Child);
                if (reversed.Contains(edge)) copy.AddEdge(edge.Child, edge.Parent, drawn);
                else copy.AddEdge(edge.Parent, edge.Child, drawn);
            }
            return copy;
        }

        public struct Edge : IEquatable<Edge>
        {
            public readonly int Parent;
            public readonly int Child;

            public Edge(int parent, int child)
            {
                Parent = parent;
                Child = child;
            }

            public bool Equals(Edge other)
            {
                return Parent == other.Parent && Child == other.Child;
            }

            public override bool Equals(object obj)
            {
                return obj is Edge && Equals((Edge)obj);
            }

            public override int GetHashCode()
            {
                unchecked { return (Parent * 397) ^ Child; }
            }

            public override string ToString()
            {
                return Parent + "->" + Child;
            }
        }
    }
}
