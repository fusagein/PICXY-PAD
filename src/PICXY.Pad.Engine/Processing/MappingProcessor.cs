namespace PICXY.Pad.Engine.Processing;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

/// <summary>
/// Applies button mapping rules to a state, producing the mapped button mask.
/// Conflict detection: two sources targeting the same button with different
/// behaviours are reported so the Mapping Studio can surface them.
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
    }

    public IReadOnlyList<ButtonMappingRule> Rules => _rules;

    /// <summary>
    /// Compute the output button mask from the raw mask.
    /// Unmapped buttons pass through unchanged (identity mapping default).
    /// </summary>
    public ulong Map(ulong rawButtons)
    {
        if (_rules.Count == 0) return rawButtons;

        ulong output = rawButtons;

        // Remove sources that are remapped (they no longer pass through as themselves).
        foreach (var rule in _rules)
            output &= ~Buttons.Mask(rule.Source);

        foreach (var rule in _rules)
        {
            bool pressed = Buttons.IsPressed(rawButtons, rule.Source);
            bool apply = rule.Behavior switch
            {
                // Toggle: flip only on rising edge; output follows the latched
                // state across releases (true toggle semantics).
                MappingBehavior.Toggle => EvaluateToggle(rule.Source, pressed),
                MappingBehavior.Hold => pressed,
                MappingBehavior.Tap => pressed,      // scheduler refines tap timing later
                MappingBehavior.LongPress => pressed, // scheduler refines later
                _ => pressed,
            };

            if (!apply) continue;

            switch (rule.TargetKind)
            {
                case MappingTargetKind.VirtualButton when rule.TargetButton is { } target:
                    output |= Buttons.Mask(target);
                    break;
                // Keyboard/Mouse/Macro targets are handled by the output router;
                // the mask only carries virtual buttons.
            }
        }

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
                // Rising edge: flip the latch.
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
    /// different sources with inconsistent behaviour.
    /// </summary>
    public static IReadOnlyList<string> DetectConflicts(IReadOnlyList<ButtonMappingRule> rules)
    {
        var conflicts = new List<string>();

        var bySource = rules.GroupBy(r => r.Source);
        foreach (var group in bySource.Where(g => g.Count() > 1))
            conflicts.Add($"Source button '{group.Key}' is mapped {group.Count()} times.");

        var targets = rules
            .Where(r => r.TargetKind == MappingTargetKind.VirtualButton && r.TargetButton is not null)
            .GroupBy(r => r.TargetButton!.Value);
        foreach (var group in targets.Where(g => g.Count() > 1))
            conflicts.Add($"Virtual button '{group.Key}' is targeted by {group.Count()} different sources.");

        return conflicts;
    }

    /// <summary>Reset all toggle states (used on release-all / profile switch).</summary>
    public void Reset()
    {
        _toggleStates.Clear();
        _prevPressed.Clear();
    }
}
