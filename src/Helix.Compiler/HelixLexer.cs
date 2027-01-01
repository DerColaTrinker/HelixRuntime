namespace Helix.Compiler;

/// <summary>
/// Der Lexer (Tokenisierer) zerlegt den HCS-Quelltext in eine Tokenfolge.
/// Er ist ein einfacher Ein-Zeichen-Zustandsautomat:
///   - Schlüsselwörter werden über eine Tabelle erkannt,
///   - Zahlen in Dezimal- und Hexschreibweise (0x...) gelesen,
///   - Strings mit Escape-Sequenzen (\n, \t, \", \\, \r) verarbeitet,
///   - Kommentare (// und /* */) werden übersprungen.
/// Fehler (unerwartetes Zeichen, nicht abgeschlossener String) werden als
/// Diagnose gemeldet und das Zeichen übersprungen – der Lexer läuft weiter.
/// </summary>
public sealed class HelixLexer
{
    private static readonly Dictionary<string, HelixTokenKind> Keywords = new()
    {
        ["namespace"] = HelixTokenKind.NamespaceKw,
        ["using"] = HelixTokenKind.UsingKw,
        ["class"] = HelixTokenKind.ClassKw,
        ["struct"] = HelixTokenKind.StructKw,
        ["delegate"] = HelixTokenKind.DelegateKw,
        ["test"] = HelixTokenKind.TestKw,
        ["extension"] = HelixTokenKind.ExtensionKw,
        ["var"] = HelixTokenKind.VarKw,
        ["out"] = HelixTokenKind.OutKw,
        ["ref"] = HelixTokenKind.RefKw,
        ["yield"] = HelixTokenKind.YieldKw,
        ["enum"] = HelixTokenKind.EnumKw,
        ["interface"] = HelixTokenKind.InterfaceKw,
        ["foreach"] = HelixTokenKind.ForeachKw,
        ["in"] = HelixTokenKind.InKw,
        ["public"] = HelixTokenKind.PublicKw,
        ["private"] = HelixTokenKind.PrivateKw,
        ["internal"] = HelixTokenKind.InternalKw,
        ["protected"] = HelixTokenKind.ProtectedKw,
        ["static"] = HelixTokenKind.StaticKw,
        ["virtual"] = HelixTokenKind.VirtualKw,
        ["override"] = HelixTokenKind.OverrideKw,
        ["abstract"] = HelixTokenKind.AbstractKw,
        ["sealed"] = HelixTokenKind.SealedKw,
        ["readonly"] = HelixTokenKind.ReadOnlyKw,
        ["const"] = HelixTokenKind.ConstKw,
        ["extern"] = HelixTokenKind.ExternKw,
        ["params"] = HelixTokenKind.ParamsKw,
        ["get"] = HelixTokenKind.GetKw,
        ["set"] = HelixTokenKind.SetKw,
        // Hinweis: "value" ist bewusst KEIN Schlüsselwort (kontextsensitiv wie
        // in C#) – der Binder behandelt den impliziten Setter-Parameter "value".
        ["this"] = HelixTokenKind.ThisKw,
        ["base"] = HelixTokenKind.BaseKw,
        ["new"] = HelixTokenKind.NewKw,
        ["if"] = HelixTokenKind.IfKw,
        ["else"] = HelixTokenKind.ElseKw,
        ["while"] = HelixTokenKind.WhileKw,
        ["do"] = HelixTokenKind.DoKw,
        ["switch"] = HelixTokenKind.SwitchKw,
        ["case"] = HelixTokenKind.CaseKw,
        ["default"] = HelixTokenKind.DefaultKw,
        ["for"] = HelixTokenKind.ForKw,
        ["return"] = HelixTokenKind.ReturnKw,
        ["break"] = HelixTokenKind.BreakKw,
        ["continue"] = HelixTokenKind.ContinueKw,
        ["throw"] = HelixTokenKind.ThrowKw,
        ["try"] = HelixTokenKind.TryKw,
        ["catch"] = HelixTokenKind.CatchKw,
        ["finally"] = HelixTokenKind.FinallyKw,
        ["is"] = HelixTokenKind.IsKw,
        ["void"] = HelixTokenKind.VoidKw,
        ["int"] = HelixTokenKind.IntKw,
        ["long"] = HelixTokenKind.LongKw,
        ["float"] = HelixTokenKind.FloatKw,
        ["byte"] = HelixTokenKind.ByteKw,
        ["double"] = HelixTokenKind.DoubleKw,
        ["char"] = HelixTokenKind.CharKw,
        ["bool"] = HelixTokenKind.BoolKw,
        ["string"] = HelixTokenKind.StringKw,
        ["object"] = HelixTokenKind.ObjectKw,
        ["true"] = HelixTokenKind.TrueKw,
        ["false"] = HelixTokenKind.FalseKw,
        ["null"] = HelixTokenKind.NullKw,
    };

    private readonly SourceText _source;
    private readonly DiagnosticBag _diagnostics;
    private int _pos;
    private int _line = 1;
    private int _col = 1;

    public HelixLexer(SourceText source, DiagnosticBag diagnostics)
    {
        _source = source;
        _diagnostics = diagnostics;
    }

    /// <summary>Tokenisiert die gesamte Quelle bis zum Dateiende.</summary>
    public List<HelixToken> Tokenize()
    {
        var tokens = new List<HelixToken>();
        while (true)
        {
            var token = Next();
            tokens.Add(token);
            if (token.Kind == HelixTokenKind.EndOfFile) break;
        }
        return tokens;
    }

    private HelixToken Next()
    {
        SkipWhitespaceAndComments();

        int startLine = _line, startCol = _col, start = _pos;
        var span = new SourceSpan(_source.Path, startLine, startCol);

        if (_pos >= _source.Text.Length)
            return new HelixToken(HelixTokenKind.EndOfFile, "", 0, "", span);

        char c = _source.Text[_pos];

        // Dokumentationskommentar "///": Zeilentext (ohne ///) als Token.
        if (c == '/' && _pos + 2 < _source.Text.Length
            && _source.Text[_pos + 1] == '/' && _source.Text[_pos + 2] == '/')
        {
            Advance(); Advance(); Advance();
            var docText = new System.Text.StringBuilder();
            while (_pos < _source.Text.Length && _source.Text[_pos] != '\n')
            {
                docText.Append(_source.Text[_pos]);
                Advance();
            }
            return new HelixToken(HelixTokenKind.DocComment, "///", 0, 0,
                docText.ToString().Trim(), span);
        }

        // Bezeichner oder Schlüsselwort
        if (char.IsLetter(c) || c == '_')
        {
            while (_pos < _source.Text.Length && (char.IsLetterOrDigit(_source.Text[_pos]) || _source.Text[_pos] == '_')) Advance();
            string word = _source.Text[start.._pos];
            var kind = Keywords.TryGetValue(word, out var k) ? k : HelixTokenKind.Identifier;
            return new HelixToken(kind, word, 0, "", span);
        }

        // Zahl (dezimal oder hexadezimal)
        if (char.IsDigit(c))
        {
            if (c == '0' && _pos + 1 < _source.Text.Length && (_source.Text[_pos + 1] == 'x' || _source.Text[_pos + 1] == 'X'))
            {
                Advance(); Advance(); // "0x" überspringen
                while (_pos < _source.Text.Length && IsHexDigit(_source.Text[_pos])) Advance();
                string hex = _source.Text[(start + 2).._pos];
                if (hex.Length == 0) Error("Hexadezimale Zahl erwartet nach '0x'.", span);
                _ = int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int hexValue);
                return new HelixToken(HelixTokenKind.IntLiteral, _source.Text[start.._pos], hexValue, "", span);
            }
            while (_pos < _source.Text.Length && char.IsDigit(_source.Text[_pos])) Advance();

            // Gleitkommazahl: "1.5" (Punkt + Ziffer) oder Exponent "1e10"/"1.5e-3".
            bool isDouble = false;
            if (_pos < _source.Text.Length && _source.Text[_pos] == '.'
                && _pos + 1 < _source.Text.Length && char.IsDigit(_source.Text[_pos + 1]))
            {
                isDouble = true;
                Advance(); // Punkt
                while (_pos < _source.Text.Length && char.IsDigit(_source.Text[_pos])) Advance();
            }
            if (_pos < _source.Text.Length && (_source.Text[_pos] == 'e' || _source.Text[_pos] == 'E'))
            {
                int save = _pos;
                Advance();
                if (_pos < _source.Text.Length && (_source.Text[_pos] == '+' || _source.Text[_pos] == '-')) Advance();
                if (_pos < _source.Text.Length && char.IsDigit(_source.Text[_pos]))
                {
                    isDouble = true;
                    while (_pos < _source.Text.Length && char.IsDigit(_source.Text[_pos])) Advance();
                }
                else
                {
                    _pos = save; // kein Exponent – zurücksetzen
                }
            }

            string num = _source.Text[start.._pos];
            if (isDouble)
            {
                if (!double.TryParse(num, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out double dvalue))
                    Error($"Zahl '{num}' ist keine gültige Gleitkommazahl.", span);
                return new HelixToken(HelixTokenKind.DoubleLiteral, num, 0, dvalue, "", span);
            }
            // Long-Suffix: "123L" -> long-Literal.
            if (_pos < _source.Text.Length && (_source.Text[_pos] == 'L' || _source.Text[_pos] == 'l'))
            {
                Advance();
                if (!long.TryParse(num, System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out long lvalue))
                    Error($"Zahl '{num}L' ist zu groß für long.", span);
                return new HelixToken(HelixTokenKind.LongLiteral, num + "L", 0, (double)lvalue, "", span);
            }
            if (!int.TryParse(num, out int value))
                Error($"Zahl '{num}' ist zu groß für int (Bereich -2147483648 bis 2147483647).", span);
            return new HelixToken(HelixTokenKind.IntLiteral, num, value, "", span);
        }

        // String-Literal
        if (c == '"')
        {
            Advance();
            var sb = new System.Text.StringBuilder();
            while (true)
            {
                if (_pos >= _source.Text.Length)
                {
                    Error("Nicht abgeschlossenes String-Literal (fehlendes \").", span);
                    break;
                }
                char ch = _source.Text[_pos];
                if (ch == '"') { Advance(); break; }
                if (ch == '\n') { Error("Zeilenumbruch im String-Literal – \\n verwenden.", span); break; }
                if (ch == '\\')
                {
                    Advance();
                    if (_pos >= _source.Text.Length) { Error("Unvollständige Escape-Sequenz.", span); break; }
                    char esc = _source.Text[_pos];
                    sb.Append(esc switch
                    {
                        'n' => '\n',
                        't' => '\t',
                        'r' => '\r',
                        '"' => '"',
                        '\\' => '\\',
                        '0' => '\0',
                        _ => esc, // unbekannte Escape-Sequenz: Zeichen unverändert
                    });
                    Advance();
                    continue;
                }
                sb.Append(ch);
                Advance();
            }
            return new HelixToken(HelixTokenKind.StringLiteral, _source.Text[start.._pos], 0, sb.ToString(), span);
        }

        // Interpolierter String: $"Text {expression} mehr"
        if (c == '$' && _pos + 1 < _source.Text.Length && _source.Text[_pos + 1] == '"')
        {
            Advance(); // $
            Advance(); // "
            var parts = new List<(bool IsExpression, string Text)>();
            var literal = new System.Text.StringBuilder();

            while (true)
            {
                if (_pos >= _source.Text.Length)
                {
                    Error("Nicht abgeschlossener interpolierter String.", span);
                    break;
                }
                char ch = _source.Text[_pos];

                if (ch == '"')
                {
                    Advance();
                    break; // Ende
                }

                if (ch == '{' && _pos + 1 < _source.Text.Length && _source.Text[_pos + 1] == '{')
                {
                    literal.Append('{');
                    Advance(); Advance();
                    continue;
                }
                if (ch == '}' && _pos + 1 < _source.Text.Length && _source.Text[_pos + 1] == '}')
                {
                    literal.Append('}');
                    Advance(); Advance();
                    continue;
                }

                if (ch == '{')
                {
                    // Expression-Loch: Text sammeln, dann Expression lesen.
                    if (literal.Length > 0)
                    {
                        parts.Add((false, literal.ToString()));
                        literal.Clear();
                    }
                    Advance(); // {
                    int depth = 1;
                    var expr = new System.Text.StringBuilder();
                    while (depth > 0 && _pos < _source.Text.Length)
                    {
                        char ec = _source.Text[_pos];
                        if (ec == '{') depth++;
                        else if (ec == '}') depth--;
                        if (depth > 0) expr.Append(ec);
                        Advance();
                    }
                    parts.Add((true, expr.ToString()));
                    continue;
                }

                if (ch == '\\' && _pos + 1 < _source.Text.Length)
                {
                    Advance();
                    char esc = _source.Text[_pos];
                    literal.Append(esc switch { 'n' => '\n', 't' => '\t', 'r' => '\r', '"' => '"', '\\' => '\\', _ => esc });
                    Advance();
                    continue;
                }

                literal.Append(ch);
                Advance();
            }

            if (literal.Length > 0)
            {
                parts.Add((false, literal.ToString()));
            }

            return new HelixToken(HelixTokenKind.InterpolatedString, _source.Text[start.._pos], 0, 0, "",
                parts, span);
        }

        // Zeichenliteral: 'a', '\n', '\''
        if (c == '\'')
        {
            Advance();
            char character;
            if (_pos >= _source.Text.Length)
            {
                Error("Nicht abgeschlossenes Zeichenliteral (fehlendes ').", span);
                return new HelixToken(HelixTokenKind.CharLiteral, _source.Text[start.._pos], 0, 0, "", span);
            }
            char ch = _source.Text[_pos];
            if (ch == '\'') { Error("Leeres Zeichenliteral.", span); Advance(); }
            else if (ch == '\\')
            {
                Advance();
                if (_pos >= _source.Text.Length) { Error("Unvollständige Escape-Sequenz.", span); }
                else
                {
                    char esc = _source.Text[_pos];
                    character = esc switch { 'n' => '\n', 't' => '\t', 'r' => '\r', '0' => '\0', _ => esc };
                    Advance();
                    if (_pos < _source.Text.Length && _source.Text[_pos] == '\'') Advance();
                    else Error("Nicht abgeschlossenes Zeichenliteral (fehlendes ').", span);
                    return new HelixToken(HelixTokenKind.CharLiteral, _source.Text[start.._pos], character, 0, "", span);
                }
            }
            else
            {
                character = ch;
                Advance();
                if (_pos < _source.Text.Length && _source.Text[_pos] == '\'') Advance();
                else Error("Nicht abgeschlossenes Zeichenliteral (fehlendes ').", span);
                return new HelixToken(HelixTokenKind.CharLiteral, _source.Text[start.._pos], character, 0, "", span);
            }
            return new HelixToken(HelixTokenKind.CharLiteral, _source.Text[start.._pos], 0, 0, "", span);
        }

        // Satzzeichen und Operatoren (längste Übereinstimmung zuerst)
        Advance();
        switch (c)
        {
            case '{': return Make(HelixTokenKind.LBrace, span, c);
            case '}': return Make(HelixTokenKind.RBrace, span, c);
            case '(': return Make(HelixTokenKind.LParen, span, c);
            case ')': return Make(HelixTokenKind.RParen, span, c);
            case '[': return Make(HelixTokenKind.LBracket, span, c);
            case ']': return Make(HelixTokenKind.RBracket, span, c);
            case ';': return Make(HelixTokenKind.Semicolon, span, c);
            case ',': return Make(HelixTokenKind.Comma, span, c);
            case '?': return TwoChar('.', HelixTokenKind.QuestionDot, '?', HelixTokenKind.Question, HelixTokenKind.QuestionQuestion, span, c);
            case ':': return Make(HelixTokenKind.Colon, span, c);
            case '.': return Make(HelixTokenKind.Dot, span, c);
            case '+': return TwoChar('=', HelixTokenKind.PlusAssign, '+', HelixTokenKind.Plus, HelixTokenKind.PlusPlus, span, c);
            case '-': return TwoChar('=', HelixTokenKind.MinusAssign, '-', HelixTokenKind.Minus, HelixTokenKind.MinusMinus, span, c);
            case '*': return TwoChar('=', HelixTokenKind.StarAssign, '\0', HelixTokenKind.Star, default, span, c);
            case '/': return TwoChar('=', HelixTokenKind.SlashAssign, '\0', HelixTokenKind.Slash, default, span, c);
            case '%': return TwoChar('=', HelixTokenKind.PercentAssign, '\0', HelixTokenKind.Percent, default, span, c);
            case '=':
                // "=>" = Lambda-Pfeil (vor "==" prüfen — '>' ist nicht '=').
                if (Peek() == '>')
                {
                    Advance();
                    return new HelixToken(HelixTokenKind.Arrow, "=>", 0, "", span);
                }
                return TwoChar('=', HelixTokenKind.Eq, '\0', HelixTokenKind.Assign, default, span, c);
            case '!': return TwoChar('=', HelixTokenKind.Ne, '\0', HelixTokenKind.Not, default, span, c);
            case '<': return TwoChar('=', HelixTokenKind.Le, '\0', HelixTokenKind.Lt, default, span, c);
            case '>': return TwoChar('=', HelixTokenKind.Ge, '\0', HelixTokenKind.Gt, default, span, c);
            case '&':
                // "&&" = logisches Und (Kurzschluss), "&" = bitweises Und.
                if (Peek() == '&') { Advance(); return new HelixToken(HelixTokenKind.AndAnd, "&&", 0, "", span); }
                return new HelixToken(HelixTokenKind.Amp, "&", 0, "", span);
            case '|':
                // "||" = logisches Oder (Kurzschluss), "|" = bitweises Oder.
                if (Peek() == '|') { Advance(); return new HelixToken(HelixTokenKind.OrOr, "||", 0, "", span); }
                return new HelixToken(HelixTokenKind.Pipe, "|", 0, "", span);
            case '^':
                return new HelixToken(HelixTokenKind.Caret, "^", 0, "", span);
            case '~':
                return new HelixToken(HelixTokenKind.Tilde, "~", 0, "", span);
        }

        Error($"Unerwartetes Zeichen '{c}'.", span);
        return Next(); // Zeichen überspringen und weiterlesen
    }

    private HelixToken Make(HelixTokenKind kind, SourceSpan span, char text)
        => new(kind, text.ToString(), 0, "", span);

    private char Peek()
        => _pos < _source.Text.Length ? _source.Text[_pos] : '\0';

    /// <summary>
    /// Erkennt Zwei-Zeichen-Operatoren wie "==" oder "+=" und optional
    /// Dreizeichen-Fälle wie "++" / "--" (nur als eigenständige Anweisung zulässig).
    /// </summary>
    /// <summary>
    /// Erkennt Zwei- und Dreizeichen-Operatoren: "++"/"--" zuerst prüfen,
    /// dann "==", "+=" usw., sonst das Einzelzeichen.
    /// </summary>
    private HelixToken TwoChar(char eqSecond, HelixTokenKind eqKind, char tripleSecond, HelixTokenKind oneKind, HelixTokenKind tripleKind, SourceSpan span, char first)
    {
        if (tripleKind != default && Peek() == tripleSecond)
        {
            Advance();
            return new HelixToken(tripleKind, $"{first}{tripleSecond}", 0, "", span);
        }
        if (Peek() == eqSecond)
        {
            Advance();
            return new HelixToken(eqKind, $"{first}{eqSecond}", 0, "", span);
        }
        return new HelixToken(oneKind, first.ToString(), 0, "", span);
    }

    private void SkipWhitespaceAndComments()
    {
        while (_pos < _source.Text.Length)
        {
            char c = _source.Text[_pos];
            if (c == ' ' || c == '\t' || c == '\r') { Advance(); continue; }
            if (c == '\n') { Advance(); continue; }

            // Zeilenkommentar //
            if (c == '/' && _pos + 1 < _source.Text.Length && _source.Text[_pos + 1] == '/')
            {
                // Dokumentationskommentar "///": NICHT überspringen — Next()
                // erzeugt daraus ein eigenes Token, das der Parser an die
                // nächste Deklaration hängen kann.
                if (_pos + 2 < _source.Text.Length && _source.Text[_pos + 2] == '/') return;
                while (_pos < _source.Text.Length && _source.Text[_pos] != '\n') Advance();
                continue;
            }

            // Blockkommentar /* ... */
            if (c == '/' && _pos + 1 < _source.Text.Length && _source.Text[_pos + 1] == '*')
            {
                var startSpan = new SourceSpan(_source.Path, _line, _col);
                Advance(); Advance();
                bool closed = false;
                while (_pos < _source.Text.Length)
                {
                    if (_source.Text[_pos] == '*' && _pos + 1 < _source.Text.Length && _source.Text[_pos + 1] == '/')
                    {
                        Advance(); Advance();
                        closed = true;
                        break;
                    }
                    Advance();
                }
                if (!closed) Error("Nicht abgeschlossener Blockkommentar (fehlendes */).", startSpan);
                continue;
            }

            break;
        }
    }

    private void Advance()
    {
        if (_source.Text[_pos] == '\n') { _line++; _col = 1; }
        else _col++;
        _pos++;
    }

    private void Error(string message, SourceSpan span)
        => _diagnostics.Add(DiagnosticSeverity.Error, "HX1001", message, span);

    private static bool IsHexDigit(char c)
        => char.IsDigit(c) || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
}
