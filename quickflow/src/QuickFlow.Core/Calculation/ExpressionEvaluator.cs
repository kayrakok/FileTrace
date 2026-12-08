using System.Globalization;

namespace QuickFlow.Core.Calculation;

public sealed record CalcOutcome(bool Success, double Value, string? ErrorKey)
{
    public static CalcOutcome Ok(double v) => new(true, v, null);
    public static CalcOutcome Fail(string key) => new(false, double.NaN, key);
}

public sealed class CalcOptions
{
    /// <summary>Trigonometric functions take and return degrees (default, like most desk calculators).</summary>
    public bool AngleInDegrees { get; init; } = true;
}

/// <summary>
/// Safe arithmetic evaluator (recursive descent). It only understands numbers, operators, a fixed set of
/// functions and constants; user input is never compiled or executed as code.
/// Supports + - * / ^ (** too), mod, x! factorial, parentheses, implicit multiplication (2pi, 2(3+1)),
/// percent ("200 + 10%" = 220, "15% of 200" = 30, "20%" = 0.2), hex (0xFF) and binary (0b101) literals,
/// and both "." and "," as decimal separator ("1,5 + 2" = 3.5; inside function calls "," separates arguments).
/// </summary>
public sealed class ExpressionEvaluator
{
    public const int MaxLength = 1000;
    private const int MaxDepth = 64;

    private static readonly Dictionary<string, double> Constants = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pi"] = Math.PI, ["π"] = Math.PI, ["e"] = Math.E, ["tau"] = Math.Tau, ["phi"] = (1 + Math.Sqrt(5)) / 2,
    };

    private static readonly HashSet<string> Functions = new(StringComparer.OrdinalIgnoreCase)
    {
        "sqrt", "kok", "kök", "cbrt", "abs", "mutlak", "round", "yuvarla", "floor", "ceil", "sin", "cos", "tan",
        "asin", "acos", "atan", "log", "ln", "exp", "min", "max", "pow", "avg", "ort", "ortalama", "sum", "toplam",
    };

    private readonly CalcOptions _options;
    private string _s = "";
    private int _pos;
    private int _depth;
    private int _functionArgDepth;
    /// <summary>Counts operators/functions seen, so a plain number is not reported as "a calculation".</summary>
    public int OperationCount { get; private set; }

    public ExpressionEvaluator(CalcOptions? options = null) => _options = options ?? new CalcOptions();

    public static CalcOutcome Evaluate(string expression, CalcOptions? options = null) => new ExpressionEvaluator(options).Run(expression);

    public CalcOutcome Run(string expression)
    {
        OperationCount = 0;
        if (string.IsNullOrWhiteSpace(expression)) return CalcOutcome.Fail("calc.error.empty");
        if (expression.Length > MaxLength) return CalcOutcome.Fail("calc.error.tooLong");
        _s = expression.Replace('×', '*').Replace('÷', '/').Replace('−', '-').Replace("**", "^");
        _pos = 0;
        _depth = 0;
        _functionArgDepth = 0;
        try
        {
            var (v, pct) = ParseAdditive();
            if (pct) v /= 100;
            SkipWs();
            if (_pos < _s.Length) return CalcOutcome.Fail("calc.error.syntax");
            if (double.IsNaN(v)) return CalcOutcome.Fail("calc.error.undefined");
            if (double.IsInfinity(v)) return CalcOutcome.Fail("calc.error.overflow");
            return CalcOutcome.Ok(v);
        }
        catch (CalcException ex)
        {
            return CalcOutcome.Fail(ex.Key);
        }
    }

    private sealed class CalcException(string key) : Exception(key)
    {
        public string Key { get; } = key;
    }

    private void SkipWs()
    {
        while (_pos < _s.Length && char.IsWhiteSpace(_s[_pos])) _pos++;
    }

    private char Peek()
    {
        SkipWs();
        return _pos < _s.Length ? _s[_pos] : '\0';
    }

    private void Enter()
    {
        if (++_depth > MaxDepth) throw new CalcException("calc.error.tooDeep");
    }

    // additive := multiplicative (('+'|'-') multiplicative)*
    private (double Value, bool IsPercent) ParseAdditive()
    {
        Enter();
        var (left, leftPct) = ParseMultiplicative();
        var value = leftPct ? left / 100 : left;
        while (true)
        {
            var c = Peek();
            if (c != '+' && c != '-') break;
            _pos++;
            OperationCount++;
            var (right, rightPct) = ParseMultiplicative();
            // "200 + 10%" means 200 increased by 10 percent.
            var r = rightPct ? value * right / 100 : right;
            value = c == '+' ? value + r : value - r;
            leftPct = false;
        }
        _depth--;
        // A lone percentage ("20%") keeps its flag so callers can treat it specially.
        return (leftPct ? left : value, leftPct);
    }

    // multiplicative := unary (('*'|'/'|'mod'|'of'|implicit) unary)*
    private (double Value, bool IsPercent) ParseMultiplicative()
    {
        Enter();
        var (value, pct) = ParseUnary();
        while (true)
        {
            var c = Peek();
            if (c == '*' || c == '/')
            {
                _pos++;
                OperationCount++;
                var (r, rp) = ParseUnary();
                var lv = pct ? value / 100 : value;
                var rv = rp ? r / 100 : r;
                if (c == '/' && rv == 0) throw new CalcException("calc.error.divZero");
                value = c == '*' ? lv * rv : lv / rv;
                pct = false;
                continue;
            }
            if (TryWord("mod"))
            {
                OperationCount++;
                var (r, rp) = ParseUnary();
                var rv = rp ? r / 100 : r;
                if (rv == 0) throw new CalcException("calc.error.divZero");
                var lv = pct ? value / 100 : value;
                value = lv - rv * Math.Floor(lv / rv);
                pct = false;
                continue;
            }
            if (pct && TryWord("of"))
            {
                // "15% of 200"
                OperationCount++;
                var (r, _) = ParseUnary();
                value = value / 100 * r;
                pct = false;
                continue;
            }
            // Implicit multiplication: "2pi", "2(3+4)", "(1+2)(3+4)", "3 sqrt(4)". Not "2 3".
            if (c == '(' || char.IsLetter(c) || c == 'π')
            {
                var save = _pos;
                if (char.IsLetter(c) && !StartsKnownIdentifier()) break;
                _pos = save;
                OperationCount++;
                var (r, rp) = ParseUnary();
                value = (pct ? value / 100 : value) * (rp ? r / 100 : r);
                pct = false;
                continue;
            }
            break;
        }
        _depth--;
        return (value, pct);
    }

    private bool StartsKnownIdentifier()
    {
        SkipWs();
        var start = _pos;
        var end = start;
        while (end < _s.Length && (char.IsLetter(_s[end]) || _s[end] == 'π')) end++;
        var word = _s[start..end];
        return Constants.ContainsKey(word) || Functions.Contains(word);
    }

    private bool TryWord(string word)
    {
        SkipWs();
        if (_pos + word.Length > _s.Length) return false;
        if (string.Compare(_s, _pos, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) != 0) return false;
        var after = _pos + word.Length;
        if (after < _s.Length && char.IsLetter(_s[after])) return false;
        _pos = after;
        return true;
    }

    // unary := ('-'|'+') unary | power
    private (double, bool) ParseUnary()
    {
        Enter();
        var c = Peek();
        (double, bool) result;
        if (c == '-')
        {
            _pos++;
            var (v, p) = ParseUnary();
            result = (-v, p);
        }
        else if (c == '+')
        {
            _pos++;
            result = ParseUnary();
        }
        else result = ParsePower();
        _depth--;
        return result;
    }

    // power := postfix ('^' unary)?
    private (double, bool) ParsePower()
    {
        var (b, bp) = ParsePostfix();
        if (Peek() == '^')
        {
            _pos++;
            OperationCount++;
            var (e, ep) = ParseUnary();
            var bv = bp ? b / 100 : b;
            var ev = ep ? e / 100 : e;
            return (Math.Pow(bv, ev), false);
        }
        return (b, bp);
    }

    // postfix := primary ('!' | '%')*
    private (double, bool) ParsePostfix()
    {
        var v = ParsePrimary();
        var pct = false;
        while (true)
        {
            var c = Peek();
            if (c == '!' && !(_pos + 1 < _s.Length && _s[_pos + 1] == '='))
            {
                _pos++;
                OperationCount++;
                v = Factorial(pct ? v / 100 : v);
                pct = false;
            }
            else if (c == '%')
            {
                _pos++;
                OperationCount++;
                if (pct) v /= 100;
                pct = true;
            }
            else break;
        }
        return (v, pct);
    }

    private static double Factorial(double n)
    {
        if (n < 0 || n != Math.Floor(n)) throw new CalcException("calc.error.factorial");
        if (n > 170) throw new CalcException("calc.error.overflow");
        double r = 1;
        for (var i = 2; i <= (int)n; i++) r *= i;
        return r;
    }

    private double ParsePrimary()
    {
        Enter();
        var c = Peek();
        double result;
        if (c == '(')
        {
            _pos++;
            var saveArg = _functionArgDepth;
            _functionArgDepth = 0;
            var (v, p) = ParseAdditive();
            _functionArgDepth = saveArg;
            if (Peek() != ')') throw new CalcException("calc.error.paren");
            _pos++;
            result = p ? v / 100 : v;
        }
        else if (char.IsDigit(c) || c == '.' || (c == ',' && _pos + 1 < _s.Length && char.IsDigit(_s[_pos + 1]) && _functionArgDepth == 0))
        {
            result = ParseNumber();
        }
        else if (char.IsLetter(c) || c == 'π')
        {
            var start = _pos;
            while (_pos < _s.Length && (char.IsLetter(_s[_pos]) || _s[_pos] == 'π')) _pos++;
            var name = _s[start.._pos];
            if (Functions.Contains(name)) result = ParseFunction(name.ToLowerInvariant());
            else if (Constants.TryGetValue(name, out var k)) result = k;
            else throw new CalcException("calc.error.unknown");
        }
        else throw new CalcException("calc.error.syntax");
        _depth--;
        return result;
    }

    private double ParseNumber()
    {
        var start = _pos;
        if (_s[_pos] == '0' && _pos + 1 < _s.Length && (_s[_pos + 1] is 'x' or 'X' or 'b' or 'B'))
        {
            var isHex = _s[_pos + 1] is 'x' or 'X';
            _pos += 2;
            var ds = _pos;
            while (_pos < _s.Length && (isHex ? Uri.IsHexDigit(_s[_pos]) : _s[_pos] is '0' or '1')) _pos++;
            if (_pos == ds) throw new CalcException("calc.error.syntax");
            var digits = _s[ds.._pos];
            if (digits.Length > (isHex ? 15 : 60)) throw new CalcException("calc.error.overflow");
            OperationCount++; // base conversion is an answer worth showing
            return isHex ? long.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture) : Convert.ToInt64(digits, 2);
        }
        var sb = new System.Text.StringBuilder();
        var seenSep = false;
        while (_pos < _s.Length)
        {
            var ch = _s[_pos];
            if (char.IsDigit(ch)) { sb.Append(ch); _pos++; }
            else if ((ch == '.' || (ch == ',' && _functionArgDepth == 0)) && !seenSep
                     && _pos + 1 < _s.Length && char.IsDigit(_s[_pos + 1]))
            {
                seenSep = true;
                sb.Append('.');
                _pos++;
            }
            else if (ch == '.' && !seenSep && sb.Length > 0) { seenSep = true; _pos++; } // "5." is 5
            else break;
        }
        // Exponent: 1e3, 2.5E-4 (but "2e" alone is 2 * e, handled by implicit multiplication).
        if (_pos + 1 < _s.Length && (_s[_pos] is 'e' or 'E'))
        {
            var p = _pos + 1;
            if (p < _s.Length && (_s[p] is '+' or '-')) p++;
            if (p < _s.Length && char.IsDigit(_s[p]))
            {
                while (p < _s.Length && char.IsDigit(_s[p])) p++;
                sb.Append('e').Append(_s, _pos + 1, p - _pos - 1);
                _pos = p;
            }
        }
        if (sb.Length == 0) { _pos = start; throw new CalcException("calc.error.syntax"); }
        if (!double.TryParse(sb.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
            throw new CalcException("calc.error.syntax");
        return v;
    }

    private double ParseFunction(string name)
    {
        OperationCount++;
        var args = new List<double>();
        if (Peek() == '(')
        {
            _pos++;
            _functionArgDepth++;
            if (Peek() != ')')
            {
                while (true)
                {
                    var (v, p) = ParseAdditive();
                    args.Add(p ? v / 100 : v);
                    var c = Peek();
                    if (c == ',' || c == ';') { _pos++; continue; }
                    break;
                }
            }
            _functionArgDepth--;
            if (Peek() != ')') throw new CalcException("calc.error.paren");
            _pos++;
        }
        else
        {
            // "sqrt 16", "sin 30"
            var (v, p) = ParsePower();
            args.Add(p ? v / 100 : v);
        }

        double Arg(int i) => i < args.Count ? args[i] : throw new CalcException("calc.error.args");
        void Count(int min, int max)
        {
            if (args.Count < min || args.Count > max) throw new CalcException("calc.error.args");
        }
        double ToRad(double x) => _options.AngleInDegrees ? x * Math.PI / 180 : x;
        double FromRad(double x) => _options.AngleInDegrees ? x * 180 / Math.PI : x;

        switch (name)
        {
            case "sqrt": case "kok": case "kök":
                Count(1, 1);
                if (Arg(0) < 0) throw new CalcException("calc.error.negativeRoot");
                return Math.Sqrt(Arg(0));
            case "cbrt": Count(1, 1); return Math.Cbrt(Arg(0));
            case "abs": case "mutlak": Count(1, 1); return Math.Abs(Arg(0));
            case "round": case "yuvarla":
                Count(1, 2);
                var digits = args.Count > 1 ? (int)Arg(1) : 0;
                if (digits < 0 || digits > 15) throw new CalcException("calc.error.args");
                return Math.Round(Arg(0), digits, MidpointRounding.AwayFromZero);
            case "floor": Count(1, 1); return Math.Floor(Arg(0));
            case "ceil": Count(1, 1); return Math.Ceiling(Arg(0));
            case "sin": Count(1, 1); return CleanTrig(Math.Sin(ToRad(Arg(0))));
            case "cos": Count(1, 1); return CleanTrig(Math.Cos(ToRad(Arg(0))));
            case "tan":
                {
                    Count(1, 1);
                    if (_options.AngleInDegrees && Math.Abs(Math.IEEERemainder(Arg(0) - 90, 180)) < 1e-12)
                        throw new CalcException("calc.error.undefined");
                    return CleanTrig(Math.Tan(ToRad(Arg(0))));
                }
            case "asin": Count(1, 1); return FromRad(Math.Asin(Arg(0)));
            case "acos": Count(1, 1); return FromRad(Math.Acos(Arg(0)));
            case "atan": Count(1, 1); return FromRad(Math.Atan(Arg(0)));
            case "log":
                Count(1, 2);
                if (Arg(0) <= 0) throw new CalcException("calc.error.log");
                return args.Count == 2 ? Math.Log(Arg(0)) / Math.Log(Arg(1)) : Math.Log10(Arg(0));
            case "ln":
                Count(1, 1);
                if (Arg(0) <= 0) throw new CalcException("calc.error.log");
                return Math.Log(Arg(0));
            case "exp": Count(1, 1); return Math.Exp(Arg(0));
            case "pow": Count(2, 2); return Math.Pow(Arg(0), Arg(1));
            case "min": Count(1, 100); return args.Min();
            case "max": Count(1, 100); return args.Max();
            case "avg": case "ort": case "ortalama": Count(1, 100); return args.Average();
            case "sum": case "toplam": Count(1, 100); return args.Sum();
        }
        throw new CalcException("calc.error.unknown");
    }

    private static double CleanTrig(double v) => Math.Abs(v) < 1e-12 ? 0 : Math.Abs(v - Math.Round(v)) < 1e-12 ? Math.Round(v) : v;
}
