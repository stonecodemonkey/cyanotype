using System.Globalization;
using System.Text;

namespace Blueprint.Library;

/// <summary>
/// The library's search (docs/library-search.md): text folded once (decomposed, marks dropped, lower-cased) with a map
/// back to the original for the highlight; a query of words, all needed, in any order, found in a row's name or
/// description; and the filter over a tree of any node type, deciding what shows, what is expanded and what is counted.
/// No WPF here: the window maps the results onto its rows.
/// </summary>
public static class LibrarySearch
{
    /// <summary>
    /// A text folded for searching: <see cref="Text"/> is decomposed, without marks, lower-cased (invariant);
    /// <see cref="Map"/>[i] is the place in the original of folded character i.
    /// </summary>
    public sealed class Folded
    {
        public string Original { get; }
        public string Text { get; }
        public int[] Map { get; }

        private Folded(string original, string text, int[] map) => (Original, Text, Map) = (original, text, map);

        public static Folded Empty { get; } = new("", "", []);

        public static Folded Of(string? original)
        {
            if (string.IsNullOrEmpty(original)) return Empty;
            var text = new StringBuilder(original.Length);
            var map = new List<int>(original.Length);
            for (int i = 0; i < original.Length; i++)
            {
                char c = original[i];
                if (c < 0x80)
                {
                    text.Append(char.ToLowerInvariant(c));
                    map.Add(i);
                    continue;
                }
                if (char.IsSurrogate(c))
                {
                    text.Append(c); // a lone half or a pair's half: kept as is (Normalize refuses a lone surrogate)
                    map.Add(i);
                    continue;
                }
                foreach (char d in c.ToString().Normalize(NormalizationForm.FormD))
                {
                    if (CharUnicodeInfo.GetUnicodeCategory(d) == UnicodeCategory.NonSpacingMark) continue;
                    text.Append(char.ToLowerInvariant(d));
                    map.Add(i);
                }
            }
            return new Folded(original, text.ToString(), [.. map]);
        }

        /// <summary>The span in the original of the folded characters from <paramref name="start"/>, <paramref name="length"/> long.</summary>
        public Span SpanOf(int start, int length)
        {
            int from = Map[start];
            int to = start + length < Map.Length ? Map[start + length] : Original.Length;
            return new Span(from, Math.Max(1, to - from));
        }
    }

    /// <summary>A stretch of the original text to highlight.</summary>
    public readonly record struct Span(int Start, int Length);

    /// <summary>The typed text as folded words: none for blank text, which hides nothing.</summary>
    public sealed class Query
    {
        public IReadOnlyList<string> Words { get; }

        private Query(IReadOnlyList<string> words) => Words = words;

        public bool IsEmpty => Words.Count == 0;

        public static Query Parse(string? text) => new(Folded.Of(text?.Trim()).Text
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).ToList());

        /// <summary>
        /// Whether every word is found in <paramref name="name"/> or <paramref name="description"/>; if so, the first
        /// place of each word found in the name (ordered, for the highlight) and whether any word was found only in the
        /// description.
        /// </summary>
        public bool Match(Folded name, Folded? description, out IReadOnlyList<Span> spans, out bool inDescription)
        {
            spans = [];
            inDescription = false;
            if (!Matches(name, description)) return false;
            // a match: only now are the spans built (most rows don't match, and must cost no allocation)
            var found = new List<Span>(Words.Count);
            foreach (string word in Words)
            {
                int at = name.Text.IndexOf(word, StringComparison.Ordinal);
                if (at >= 0) found.Add(name.SpanOf(at, word.Length));
                else inDescription = true;
            }
            found.Sort((a, b) => a.Start.CompareTo(b.Start));
            spans = found;
            return true;
        }

        /// <summary>Whether every word is in <paramref name="name"/> or <paramref name="description"/>, allocating nothing.</summary>
        public bool Matches(Folded name, Folded? description)
        {
            if (IsEmpty) return false;
            foreach (string word in Words)
                if (name.Text.IndexOf(word, StringComparison.Ordinal) < 0
                    && (description is null || description.Text.IndexOf(word, StringComparison.Ordinal) < 0)) return false;
            return true;
        }
    }

    /// <summary>What the filter decided for a node.</summary>
    public enum State { Hidden, Shown, Matched }

    /// <summary>
    /// A node's result: <see cref="State"/>; <see cref="Expanded"/> for an ancestor of a row matched in its own right;
    /// for a matched row its <see cref="Spans"/> in the name and whether the description was needed; for a book string,
    /// the shown names (<c>Book ▸ Blueprint</c>) of the items inside it that match.
    /// </summary>
    public sealed record Result(State State, bool Expanded, IReadOnlyList<Span> Spans, bool InDescription, IReadOnlyList<string> Inner)
    {
        public static Result Hidden { get; } = new(State.Hidden, false, [], false, []);
        public static Result Shown { get; } = new(State.Shown, false, [], false, []);
    }

    /// <summary>An item inside a book string, as the filter sees it: its folded label and description, and the name the tooltip shows.</summary>
    public sealed record InnerItem(Folded Label, Folded? Description, string Shown);

    /// <summary>The items inside a book string, from the index's entries: each shown as its trail and label, <c>Book ▸ Blueprint</c>.</summary>
    public static IReadOnlyList<InnerItem> InnerItems(IEnumerable<LibraryIndex.InnerEntry> entries) =>
        entries.Select(e =>
        {
            string label = e.Label ?? "";
            return new InnerItem(Folded.Of(label), e.Description is { } d ? Folded.Of(d) : null,
                string.Join(" \u25B8 ", [.. e.Trail.Where(t => t.Length > 0), label]));
        }).ToList();

    /// <summary>
    /// Filters a tree (§3.3). <paramref name="searchable"/> false (an empty slot, the Mods folder) hides a node and all
    /// under it, whatever it holds. A node matches on its own name and description; a book string also when an item
    /// inside it matches on that item's own label and description (words are never mixed across them). A row is shown
    /// when it matches, when a row under it matches (expanded), or when a folder or book above it matches (collapsed).
    /// <paramref name="count"/> counts rows matched in their own right, a book string once.
    /// </summary>
    public static Dictionary<T, Result> Filter<T>(Query query, IEnumerable<T> roots, Func<T, IEnumerable<T>> children,
        Func<T, bool> searchable, Func<T, Folded> name, Func<T, Folded?> description, Func<T, IReadOnlyList<InnerItem>?> inner,
        out int count) where T : notnull
    {
        var results = new Dictionary<T, Result>();
        int matched = 0;

        // returns whether the node or anything under it matched in its own right
        bool Visit(T node, bool underMatch)
        {
            if (!searchable(node))
            {
                Hide(node);
                return false;
            }
            var folded = name(node);
            var described = description(node);
            IReadOnlyList<Span> spans = [];
            bool inDescription = false;
            bool own = query.Matches(folded, described) && query.Match(folded, described, out spans, out inDescription);
            List<string>? innerMatches = null;
            if (inner(node) is { Count: > 0 } items)
                foreach (var item in items)
                    if (query.Matches(item.Label, item.Description)) (innerMatches ??= []).Add(item.Shown);
            bool matches = own || innerMatches is not null;
            if (matches) matched++;
            bool below = false;
            foreach (var child in children(node))
                below |= Visit(child, underMatch || matches);
            results[node] = matches ? new Result(State.Matched, below, own ? spans : [], own && inDescription, (IReadOnlyList<string>?)innerMatches ?? [])
                : below ? new Result(State.Shown, true, [], false, [])
                : underMatch ? Result.Shown
                : Result.Hidden;
            return matches || below;
        }

        void Hide(T node)
        {
            results[node] = Result.Hidden;
            foreach (var child in children(node)) Hide(child);
        }

        foreach (var root in roots) Visit(root, false);
        count = matched;
        return results;
    }
}
