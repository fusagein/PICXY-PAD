namespace PICXY.Pad.Engine.Processing;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

/// <summary>
/// Applies button mapping rules to a raw mask, producing:
/// 1. the virtual button mask, and
/// 2. keyboard/mouse entries in the per-tick <see cref="OutputFrame"/>.
/// Conflict detection surfaces duplicate sources/targets for the Mapping Studio.
/// </summary>
public sealed class MappingProcessor
{
    private List<ButtonMappingRule> _rules = [];
    private readonly HashSet<ButtonId> _toggleStates = [];
    private readonly HashSet<ButtonId> _prevPressed = [];

    public void SetRules(IEnumerable<ButtonMappingRule> rules)
    {
        _rules = rules.Where(r => r.Enabled).ToList();
        _toggleStates.Clear();
        _prevPressed.Clear();
    }

    public IReadOnlyList<ButtonMappingRule> Rules => _rules;

    /// <summary>Virtual-mask-only mapping (kept for tests / simple callers).</summary>
    public ulong Map(ulong rawButtons) => Map(rawButtons, frame: null);

    /// <summary>
    /// Full mapping for one tick. Unmapped buttons pass through unchanged
    /// (identity mapping default). Keyboard/Mouse/Macro targets are written
    /// into <paramref name="frame"/> when provided.
    /// </summary>
    public ulong Map(ulong rawButtons, OutputFrame? frame)
    {
        if (_rules.Count == 0)
        {
            if (frame is not null) frame.VirtualButtons = rawButtons;
            return rawButtons;
        }

        ulong output = rawButtons;

        // Remove sources that are remapped (they no longer pass through as themselves).
        foreach (var rule in _rules)
            output &= ~Buttons.Mask(rule.Source);

        foreach (var rule in _rules)
        {
            bool pressed = Buttons.IsPressed(rawButtons, rule.Source);
            bool apply = rule.Behavior switch
            {
                // Toggle: flip on rising edge; latch persists across releases.
                MappingBehavior.Toggle => EvaluateToggle(rule.Source, pressed),
                MappingBehavior.Hold => pressed,
                MappingBehavior.Tap => pressed,      // scheduler refines tap timing later (Phase 4)
                MappingBehavior.LongPress => pressed, // scheduler refines later (Phase 4)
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

                // Macro targets are evaluated by the macro scheduler (Phase 4).
            }
        }

        if (frame is not null) frame.VirtualButtons = output;
        return output;
    }

    /// <summary>
    /// Latched toggle: flips on the rising edge of the source button and keeps
    /// its output state while the button is held or released.
    /// </summary>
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

    /// <summary>
    /// Find conflicts: same source mapped twice, or same virtual target from
    /// different sources.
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

        return conflicts;
    }

    /// <summary>Reset toggle latches (release-all / profile switch).</summary>
    public void Reset()
    {
        _toggleStates.Clear();
        _prevPressed.Clear();
    }
}
