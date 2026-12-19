namespace PICXY.Pad.Engine.Processing;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

/// <summary>
/// Applies button mapping rules to a raw mask, producing:
/// 1. the virtual button mask, and
/// 2. keyboard/mouse entries in the per-tick <see cref="OutputFrame"/>.
/// Behaviors: Hold, Toggle (rising-edge latch), Tap (fixed 80 ms pulse),
/// LongPress (fires only after 400 ms held). Macro targets raise
/// <see cref="MacroTrigger"/> on the source's rising edge.
/// Conflict detection surfaces duplicate sources/targets for the Mapping Studio.
/// </summary>
public sealed class MappingProcessor
{
    public const int TapDurationMs = 80;
    public const int LongPressThresholdMs = 400;

    private List<ButtonMappingRule> _rules = [];
    private readonly HashSet<ButtonId> _toggleStates = [];
    private readonly HashSet<ButtonId> _prevPressed = [];
    private readonly Dictionary<ButtonId, long> _tapUntil = [];
    private readonly Dictionary<ButtonId, long> _heldSince = [];
    private readonly Func<long> _clockMs;
    private ulong _prevRaw;

    /// <summary>Injectable clock (ms) for deterministic tests; defaults to wall clock.</summary>
    public MappingProcessor(Func<long>? clockMs = null)
        => _clockMs = clockMs ?? (static () => Environment.TickCount64);

    /// <summary>Raised on the rising edge of a source bound to a macro target.</summary>
    public event Action<string>? MacroTrigger;

    public void SetRules(IEnumerable<ButtonMappingRule> rules)
    {
        _rules = rules.Where(r => r.Enabled).ToList();
        Reset();
    }

    public IReadOnlyList<ButtonMappingRule> Rules => _rules;

    /// <summary>Virtual-mask-only mapping (kept for tests / simple callers).</summary>
    public ulong Map(ulong rawButtons) => Map(rawButtons, frame: null);

    /// <summary>
    /// Full mapping for one tick. Unmapped buttons pass through unchanged
    /// (identity mapping default). Keyboard/Mouse targets are written into
    /// <paramref name="frame"/> when provided; Macro targets raise
    /// <see cref="MacroTrigger"/> on the rising edge of the source button.
    /// </summary>
    public ulong Map(ulong rawButtons, OutputFrame? frame)
    {
        if (_rules.Count == 0)
        {
            _prevRaw = rawButtons;
            if (frame is not null) frame.VirtualButtons = rawButtons;
            return rawButtons;
        }

        long now = _clockMs();
        ulong output = rawButtons;

        // Remove sources that are remapped (they no longer pass through as themselves).
        foreach (var rule in _rules)
            output &= ~Buttons.Mask(rule.Source);

        foreach (var rule in _rules)
        {
            bool pressed = Buttons.IsPressed(rawButtons, rule.Source);
            bool rising = pressed && !Buttons.IsPressed(_prevRaw, rule.Source);

            // Macro targets fire on the rising edge of their source button.
            if (rule.TargetKind == MappingTargetKind.Macro && rising &&
                !string.IsNullOrWhiteSpace(rule.MacroId))
            {
                MacroTrigger?.Invoke(rule.MacroId);
            }

            bool apply = rule.Behavior switch
            {
                // Toggle: flip on rising edge; latch persists across releases.
                MappingBehavior.Toggle => EvaluateToggle(rule.Source, pressed),
                MappingBehavior.Hold => pressed,
                MappingBehavior.Tap => EvaluateTap(rule.Source, rising, now),
                MappingBehavior.LongPress => EvaluateLongPress(rule.Source, pressed, rising, now),
                _ => pressed,
            };

            if (!apply) continue;

            switch (rule.TargetKind)
            {
                case MappingTargetKind.VirtualButton when rule.TargetButton is { } target:
                    output |= Buttons.Mask(target);
                    break;

                case MappingTargetKind.Keyboard when frame is not null &&
                                                     !string.IsNullOrWhiteSpace(rule.Key):
                    frame.KeysDown.Add(rule.Key);
                    break;

                case MappingTargetKind.Mouse when frame is not null &&
                                                  !string.IsNullOrWhiteSpace(rule.MouseButton):
                    frame.MouseDown.Add(rule.MouseButton);
                    break;

                case MappingTargetKind.Macro:
                    // Macro output comes from the scheduler's overlay, not here.
                    break;
            }
        }

        _prevRaw = rawButtons;
        if (frame is not null) frame.VirtualButtons = output;
        return output;
    }

    /// <summary>Latched toggle: flips on the rising edge of the source button and keeps
    /// its output state while the button is held or released.</summary>
    private bool EvaluateToggle(ButtonId source, bool pressed)
    {
        if (pressed)
        {
            if (!_prevPressed.Contains(source))
            {
                if (!_toggleStates.Add(source))
                    _toggleStates.Remove(source);
                _prevPressed.Add(source);
            }
        }
        else
        {
            _prevPressed.Remove(source);
        }
        return _toggleStates.Contains(source);
    }

    /// <summary>Tap: a fixed-length pulse from the rising edge, even if held longer.</summary>
    private bool EvaluateTap(ButtonId source, bool rising, long now)
    {
        if (rising) _tapUntil[source] = now + TapDurationMs;
        return _tapUntil.TryGetValue(source, out var until) && now < until;
    }

    /// <summary>LongPress: output only after the source has been held past the threshold.</summary>
    private bool EvaluateLongPress(ButtonId source, bool pressed, bool rising, long now)
    {
        if (!pressed)
        {
            _heldSince.Remove(source);
            return false;
        }
        if (rising) _heldSince[source] = now;
        return _heldSince.TryGetValue(source, out var since) &&
               now - since >= LongPressThresholdMs;
    }

    /// <summary>
    /// Find conflicts: same source mapped twice, or same virtual target from
    /// different sources. Used by the Mapping Studio conflict panel.
    /// </summary>
    public static IReadOnlyList<string> DetectConflicts(IReadOnlyList<ButtonMappingRule> rules)
    {
        var conflicts = new List<string>();

        foreach (var group in rules.GroupBy(r => r.Source).Where(g => g.Count() > 1))
            conflicts.Add($"Source button '{group.Key}' is mapped {group.Count()} times.");

        var targets = rules
            .Where(r => r.TargetKind == MappingTargetKind.VirtualButton && r.TargetButton is not null)
            .GroupBy(r => r.TargetButton!.Value);
        foreach (var group in targets.Where(g => g.Count() > 1))
            conflicts.Add($"Virtual button '{group.Key}' is targeted by {group.Count()} different sources.");

        var keys = rules
            .Where(r => r.TargetKind == MappingTargetKind.Keyboard &&
                        !string.IsNullOrWhiteSpace(r.Key))
            .GroupBy(r => r.Key!, StringComparer.OrdinalIgnoreCase);
        foreach (var group in keys.Where(g => g.Count() > 1))
            conflicts.Add($"Keyboard key '{group.Key}' is targeted by {group.Count()} different sources.");

        return conflicts;
    }

    /// <summary>Reset behavioral state (release-all / profile switch).</summary>
    public void Reset()
    {
        _toggleStates.Clear();
        _prevPressed.Clear();
        _tapUntil.Clear();
        _heldSince.Clear();
        _prevRaw = 0;
    }
}
