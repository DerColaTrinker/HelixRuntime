using Helix.Common;

namespace Helix.Runtime;

/// <summary>
/// Der Debug-Controller verbindet die VM mit dem REPL-Debugger.
///
/// Die VM ruft nach jeder Instruktion <see cref="CheckStop"/> auf. Der
/// Controller entscheidet anhand des aktuellen Modus (Schritt, Über,
/// bis Rückkehr, Fortsetzen) und der Breakpoints, ob anzuhalten ist.
/// Beim Anhalten wird der <see cref="StoppedCallback"/> aufgerufen – dort
/// läuft die REPL, die Befehle entgegennimmt und den Modus neu setzt.
/// </summary>
public sealed class DebugController
{
    public enum StopMode
    {
        /// <summary>Nur auf Breakpoints achten.</summary>
        Continue,
        /// <summary>Beim nächsten Zeilenwechsel anhalten (auch in aufgerufene Methoden hinein).</summary>
        StepInto,
        /// <summary>Beim nächsten Zeilenwechsel auf derselben Ebene anhalten.</summary>
        StepOver,
        /// <summary>Laufen, bis der aktuelle Frame zurückkehrt.</summary>
        StepOut,
    }

    /// <summary>Liste aller Breakpoints.</summary>
    public List<Breakpoint> Breakpoints { get; } = new();

    /// <summary>Wird aufgerufen, wenn die VM anhält: (vm, aktueller Frame).</summary>
    public Action<VirtualMachine, Frame>? StoppedCallback { get; set; }

    private StopMode _mode = StopMode.Continue;
    private int _lastLine = -1;
    private int _lastFrameCount = -1;
    private string? _lastStopFile;
    private int _lastStopLine = -1;

    /// <summary>
    /// Setzt den Modus für die weitere Ausführung. Der aktuelle Frame dient
    /// als Referenzpunkt: Schritt-Modi stoppen erst bei einem Zeilenwechsel
    /// bzw. einer Änderung der Aufruftiefe. (Vor dem Programmstart ist der
    /// Frame noch null – der Modus "Continue" braucht keinen Referenzpunkt.)
    /// </summary>
    public void SetMode(StopMode mode, VirtualMachine vm, Frame? currentFrame)
    {
        _mode = mode;
        if (currentFrame != null)
        {
            var (_, line) = vm.GetSourceLocation(currentFrame.Method, currentFrame.LastInstrStart);
            _lastLine = line;
        }
        else
        {
            _lastLine = -1;
        }
        _lastFrameCount = vm.FrameCount;
        _lastStopFile = null;
        _lastStopLine = -1;
    }

    /// <summary>
    /// Wird nach jeder Instruktion aufgerufen. Liefert true, wenn die VM
    /// anhalten soll (dann läuft der StoppedCallback synchron).
    /// </summary>
    public bool CheckStop(VirtualMachine vm, Frame frame, HelixOpCode op)
    {
        int instrOffset = frame.LastInstrStart;
        var (file, line) = vm.GetSourceLocation(frame.Method, instrOffset);

        bool shouldStop = false;

        switch (_mode)
        {
            case StopMode.Continue:
                shouldStop = MatchesBreakpoint(vm, frame, file, line, instrOffset);
                break;

            case StopMode.StepInto:
                shouldStop = line != _lastLine || vm.FrameCount != _lastFrameCount;
                break;
            case StopMode.StepOver:
                shouldStop = (line != _lastLine && vm.FrameCount <= _lastFrameCount)
                             || vm.FrameCount < _lastFrameCount;
                break;

            case StopMode.StepOut:
                shouldStop = vm.FrameCount < _lastFrameCount;
                break;
        }

        if (!shouldStop) return false;

        // Nicht sofort an derselben Stelle erneut anhalten (z. B. bei Continue
        // auf einer Zeile mit Breakpoint).
        if (_lastStopFile == file && _lastStopLine == line && _mode == StopMode.Continue)
        {
            return false;
        }

        _mode = StopMode.Continue;
        _lastStopFile = file;
        _lastStopLine = line;

        StoppedCallback?.Invoke(vm, frame);
        return true;
    }

    private bool MatchesBreakpoint(VirtualMachine vm, Frame frame, string? file, int line, int instrOffset)
    {
        foreach (var breakpoint in Breakpoints)
        {
            if (!breakpoint.Enabled) continue;

            if (breakpoint.MethodFullName != null)
            {
                // Methoden-Breakpoint: vor der ersten Instruktion der Methode.
                string methodRef = frame.Method.DeclaringType.FullName + "::" + frame.Method.Name;
                if (methodRef.Equals(breakpoint.MethodFullName, StringComparison.OrdinalIgnoreCase)
                    && instrOffset == 0)
                {
                    return true;
                }
                continue;
            }

            if (breakpoint.Line > 0 && breakpoint.MatchesFile(file) && line == breakpoint.Line)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Fügt einen Breakpoint hinzu und liefert seine Id.</summary>
    public int AddBreakpoint(Breakpoint breakpoint)
    {
        Breakpoints.Add(breakpoint);
        return breakpoint.Id;
    }
}
