namespace PICXY.Pad.Profiles.Validation;

using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;

/// <summary>
/// Strict profile validation. Imported profiles are treated as data only —
/// never executed. Validation runs before any profile is accepted into storage.
/// </summary>
public static class ProfileValidator
{
    public static IReadOnlyList<string> Validate(ProfileDocument profile)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(profile.Id))
            errors.Add("Profile Id must not be empty.");
        if (string.IsNullOrWhiteSpace(profile.Name))
            errors.Add("Profile Name must not be empty.");
        else if (profile.Name.Length > 100)
            errors.Add("Profile Name must be 100 characters or fewer.");

        if (profile.SchemaVersion < 1)
            errors.Add($"Unsupported schema version {profile.SchemaVersion}.");
        if (profile.SchemaVersion > ProfileDocument.CurrentVersion)
            errors.Add($"Profile schema version {profile.SchemaVersion} is newer than " +
                       $"supported version {ProfileDocument.CurrentVersion}. Update PICXY PAD.");

        ValidateStick(profile.LeftStick, "LeftStick", errors);
        ValidateStick(profile.RightStick, "RightStick", errors);
        ValidateTrigger(profile.LeftTrigger, "LeftTrigger", errors);
        ValidateTrigger(profile.RightTrigger, "RightTrigger", errors);

        if (profile.Motion.Sensitivity is <= 0f or > 4f)
            errors.Add("Motion.Sensitivity must be within (0, 4].");
        if (!Enum.IsDefined(profile.Motion.Mode))
            errors.Add($"Motion.Mode '{profile.Motion.Mode}' is not a known value.");
        if (profile.Touch.Sensitivity is <= 0f or > 4f)
            errors.Add("Touch.Sensitivity must be within (0, 4].");
        if (!Enum.IsDefined(profile.Touch.Mode))
            errors.Add($"Touch.Mode '{profile.Touch.Mode}' is not a known value.");

        // Duplicate source buttons are a real conflict.
        var duplicateSources = profile.ButtonMaps
            .Where(r => r.Enabled)
            .GroupBy(r => r.Source)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key.ToString())
            .ToList();
        if (duplicateSources.Count > 0)
            errors.Add($"Duplicate mapping for source button(s): {string.Join(", ", duplicateSources)}.");

        // Virtual-button targets must be specified.
        foreach (var rule in profile.ButtonMaps.Where(r => r.Enabled))
        {
            if (rule.TargetKind == Core.Interfaces.MappingTargetKind.VirtualButton &&
                rule.TargetButton is null)
                errors.Add($"Mapping from '{rule.Source}' targets a virtual button but none was given.");
            if (rule.TargetKind == Core.Interfaces.MappingTargetKind.Keyboard &&
                string.IsNullOrWhiteSpace(rule.Key))
                errors.Add($"Mapping from '{rule.Source}' targets a keyboard key but none was given.");
            if (rule.TargetKind == Core.Interfaces.MappingTargetKind.Macro &&
                string.IsNullOrWhiteSpace(rule.MacroId))
                errors.Add($"Mapping from '{rule.Source}' targets a macro but no macro id was given.");
        }

        return errors;
    }

    /// <summary>Throws <see cref="ProfileValidationException"/> when invalid.</summary>
    public static void EnsureValid(ProfileDocument profile)
    {
        var errors = Validate(profile);
        if (errors.Count > 0) throw new ProfileValidationException(errors);
    }

    private static void ValidateStick(StickSettings s, string name, List<string> errors)
    {
        if (s.Deadzone is < 0f or > 1f)
            errors.Add($"{name}.Deadzone must be within [0, 1].");
        if (s.AntiDeadzone is < 0f or > 1f)
            errors.Add($"{name}.AntiDeadzone must be within [0, 1].");
        if (s.MaxZone is <= 0f or > 1f)
            errors.Add($"{name}.MaxZone must be within (0, 1].");
        if (s.Sensitivity is <= 0f or > 10f)
            errors.Add($"{name}.Sensitivity must be within (0, 10].");
        ValidateCurve(s.Curve, $"{name}.Curve", errors);
    }

    private static void ValidateTrigger(TriggerSettings s, string name, List<string> errors)
    {
        if (s.Deadzone is < 0f or > 1f)
            errors.Add($"{name}.Deadzone must be within [0, 1].");
        if (s.Threshold is <= 0f or > 1f)
            errors.Add($"{name}.Threshold must be within (0, 1].");
        if (s.Sensitivity is <= 0f or > 10f)
            errors.Add($"{name}.Sensitivity must be within (0, 10].");
        ValidateCurve(s.Curve, $"{name}.Curve", errors);
    }

    private static void ValidateCurve(List<Core.Models.CurvePoint>? curve, string name, List<string> errors)
    {
        if (curve is null || curve.Count == 0) return;
        if (curve.Count < 2)
        {
            errors.Add($"{name} needs at least 2 points.");
            return;
        }
        if (curve[0].X != 0f || curve[^1].X != 1f)
            errors.Add($"{name} must start at X=0 and end at X=1.");
        for (int i = 1; i < curve.Count; i++)
        {
            if (curve[i].X <= curve[i - 1].X)
            {
                errors.Add($"{name} points must be strictly increasing in X.");
                break;
            }
        }
        foreach (var p in curve)
        {
            if (p.X is < 0f or > 1f || p.Y is < 0f or > 1f)
            {
                errors.Add($"{name} points must stay within [0, 1] on both axes.");
                break;
            }
        }
    }
}
