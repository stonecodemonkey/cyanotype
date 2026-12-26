using System.Globalization;
using System.Text.RegularExpressions;

namespace Blueprint.Format;

/// <summary>
/// A parameter's formula (docs/blueprint-parameters.md §6.3), to the runtime API's <c>MathExpression</c> grammar:
/// decimal numbers with a fraction and exponent, hexadecimal (<c>0x2a5f</c>), <c>+ - * / ^</c> by the usual
/// precedence (<c>^</c> to the right), a leading minus, brackets, <c>abs</c>, <c>log2</c>, <c>sign</c>, and
/// <c>max</c>, <c>min</c> with 2 to 255 arguments; variables by name. Written from scratch.
/// </summary>
public sealed class MathExpression
{
    private static readonly Regex BuiltIn = new(@"^p([0-9])_(s|t|r|i([1-9][0-9]*))$", RegexOptions.Compiled);
    private static readonly HashSet<string> Functions = new(StringComparer.Ordinal) { "abs", "log2", "sign", "max", "min" };

    private abstract record Node;
    private sealed record Num(double Value) : Node;
    private sealed record Var(string Name) : Node;
    private sealed record Neg(Node Operand) : Node;
    private sealed record Bin(char Op, Node Left, Node Right) : Node;
    private sealed record Call(string Name, IReadOnlyList<Node> Args) : Node;

    private readonly Node _root;

    private MathExpression(string text, Node root, IReadOnlyList<string> variables)
    {
        Text = text;
        _root = root;
        Variables = variables;
    }

    public string Text { get; }

    /// <summary>The variables it uses, each once, in the order they first appear.</summary>
    public IReadOnlyList<string> Variables { get; }

    /// <summary>
    /// A built-in variable's parts: <c>p3_s</c> is (3, "s", 0), <c>p0_i2</c> (0, "i", 2); null for any other name.
    /// </summary>
    public static (int Parameter, string Kind, int Ingredient)? BuiltInParts(string name)
    {
        var m = BuiltIn.Match(name);
        if (!m.Success) return null;
        int p = m.Groups[1].Value[0] - '0';
        return m.Groups[3].Success ? (p, "i", int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture)) : (p, m.Groups[2].Value, 0);
    }

    /// <summary>Whether a name can be a row's Variable: an identifier, not a function or a built-in (§5.3).</summary>
    public static bool IsVariableName(string name) =>
        Regex.IsMatch(name, @"^[A-Za-z_][A-Za-z0-9_]*$") && !Functions.Contains(name) && BuiltInParts(name) is null;

    /// <summary>Parses a formula; on failure, <paramref name="error"/> says what and where.</summary>
    public static MathExpression? Parse(string text, out string? error)
    {
        var parser = new Parser(text);
        try
        {
            var root = parser.Expression();
            parser.SkipSpace();
            if (!parser.AtEnd) throw parser.Fail("Unexpected \"" + parser.Rest + "\"");
            error = null;
            return new MathExpression(text, root, parser.Names);
        }
        catch (FormatException e)
        {
            error = e.Message;
            return null;
        }
    }

    /// <summary>The value, or null when a variable has no value (<paramref name="lookup"/> returns null for it).</summary>
    public double? Evaluate(Func<string, double?> lookup) => Eval(_root, lookup);

    private static double? Eval(Node node, Func<string, double?> lookup)
    {
        switch (node)
        {
            case Num n: return n.Value;
            case Var v: return lookup(v.Name);
            case Neg g: return -Eval(g.Operand, lookup);
            case Bin b:
                if (Eval(b.Left, lookup) is not double l || Eval(b.Right, lookup) is not double r) return null;
                return b.Op switch { '+' => l + r, '-' => l - r, '*' => l * r, '/' => l / r, _ => Math.Pow(l, r) };
            case Call c:
                var args = new List<double>();
                foreach (var a in c.Args)
                {
                    if (Eval(a, lookup) is not double x) return null;
                    args.Add(x);
                }
                return c.Name switch
                {
                    "abs" => Math.Abs(args[0]),
                    "log2" => Math.Log2(args[0]),
                    "sign" => Math.Sign(args[0]),
                    "max" => args.Max(),
                    _ => args.Min(),
                };
        }
        return null;
    }

    /// <summary>
    /// A result as a number site takes it: rounded down (the game wrote 2.5 as 2, §9 Q3) and kept within int32;
    /// null for no result (a division by zero, a missing value).
    /// </summary>
    public static long? Whole(double? value)
    {
        if (value is not double v || double.IsNaN(v)) return null;
        if (double.IsPositiveInfinity(v)) return int.MaxValue;
        if (double.IsNegativeInfinity(v)) return int.MinValue;
        return (long)Math.Clamp(Math.Floor(v), int.MinValue, int.MaxValue);
    }

    private sealed class Parser(string text)
    {
        private int _at;
        public readonly List<string> Names = [];

        public bool AtEnd => _at >= text.Length;

        public string Rest => text[_at..];

        public FormatException Fail(string message) => new(message + " at " + (_at + 1) + ".");

        public void SkipSpace()
        {
            while (_at < text.Length && char.IsWhiteSpace(text[_at])) _at++;
        }

        private bool Take(char c)
        {
            SkipSpace();
            if (_at < text.Length && text[_at] == c)
            {
                _at++;
                return true;
            }
            return false;
        }

        public Node Expression()
        {
            var left = Term();
            while (true)
            {
                if (Take('+')) left = new Bin('+', left, Term());
                else if (Take('-')) left = new Bin('-', left, Term());
                else return left;
            }
        }

        private Node Term()
        {
            var left = Unary();
            while (true)
            {
                if (Take('*')) left = new Bin('*', left, Unary());
                else if (Take('/')) left = new Bin('/', left, Unary());
                else return left;
            }
        }

        private Node Unary()
        {
            if (Take('-')) return new Neg(Unary());
            if (Take('+')) return Unary();
            return Power();
        }

        private Node Power()
        {
            var b = Atom();
            return Take('^') ? new Bin('^', b, Unary()) : b;
        }

        private Node Atom()
        {
            SkipSpace();
            if (AtEnd) throw Fail("Expected a number, a name or a bracket");
            char c = text[_at];
            if (Take('('))
            {
                var inner = Expression();
                if (!Take(')')) throw Fail("Expected \")\"");
                return inner;
            }
            if (char.IsDigit(c) || c == '.') return Number();
            if (char.IsLetter(c) || c == '_')
            {
                int start = _at;
                while (_at < text.Length && (char.IsLetterOrDigit(text[_at]) || text[_at] == '_')) _at++;
                string name = text[start.._at];
                if (Functions.Contains(name))
                {
                    if (!Take('(')) throw Fail("Expected \"(\" after " + name);
                    var args = new List<Node> { Expression() };
                    while (Take(',')) args.Add(Expression());
                    if (!Take(')')) throw Fail("Expected \")\"");
                    bool two = name is "max" or "min";
                    if (two ? args.Count is < 2 or > 255 : args.Count != 1)
                        throw Fail(name + (two ? " takes 2 to 255 values" : " takes one value"));
                    return new Call(name, args);
                }
                if (!Names.Contains(name)) Names.Add(name);
                return new Var(name);
            }
            throw Fail("Unexpected \"" + c + "\"");
        }

        private Node Number()
        {
            int start = _at;
            if (text[_at] == '0' && _at + 1 < text.Length && (text[_at + 1] is 'x' or 'X'))
            {
                _at += 2;
                int digits = _at;
                while (_at < text.Length && Uri.IsHexDigit(text[_at])) _at++;
                if (_at == digits) throw Fail("Expected hexadecimal digits");
                return new Num(long.Parse(text[digits.._at], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            }
            while (_at < text.Length && char.IsDigit(text[_at])) _at++;
            if (_at < text.Length && text[_at] == '.')
            {
                _at++;
                while (_at < text.Length && char.IsDigit(text[_at])) _at++;
            }
            if (_at < text.Length && (text[_at] is 'e' or 'E'))
            {
                int mark = _at++;
                if (_at < text.Length && (text[_at] is '+' or '-')) _at++;
                int digits = _at;
                while (_at < text.Length && char.IsDigit(text[_at])) _at++;
                if (_at == digits) _at = mark; // "2e" is 2 then a name: leave the e
            }
            string s = text[start.._at];
            if (s == ".") throw Fail("Expected a number");
            return new Num(double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture));
        }
    }
}
