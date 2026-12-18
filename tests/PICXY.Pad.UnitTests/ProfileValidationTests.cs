namespace PICXY.Pad.UnitTests;

using PICXY.Pad.Core.Exceptions;
using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Core.Models;
using PICXY.Pad.Profiles.Validation;
using Xunit;

public class ProfileValidationTests
{
    private static ProfileDocument ValidProfile() => new()
    {
        Id = "test-profile",
        Name = "Test Profile",
    };

    [Fact]
    public void ValidProfile_Passes()
    {
        var errors = ProfileValidator.Validate(ValidProfile());
        Assert.Empty(errors);
    }

    [Fact]
    public void EmptyName_Fails()
    {
        var p = ValidProfile();
        p.Name = "  ";
        Assert.NotEmpty(ProfileValidator.Validate(p));
    }

    [Fact]
    public void NewerSchemaVersion_Fails()
    {
        var p = ValidProfile();
        p.SchemaVersion = ProfileDocument.CurrentVersion + 1;
        Assert.NotEmpty(ProfileValidator.Validate(p));
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(1.5f)]
    public void InvalidDeadzone_Fails(float deadzone)
    {
        var p = ValidProfile();
        p.LeftStick.Deadzone = deadzone;
        Assert.NotEmpty(ProfileValidator.Validate(p));
    }

    [Fact]
    public void NonMonotonicCurve_Fails()
    {
        var p = ValidProfile();
        p.RightStick.Curve =
        [
            new CurvePoint { X = 0f, Y = 0f },
            new CurvePoint { X = 0.8f, Y = 0.4f },
            new CurvePoint { X = 0.5f, Y = 0.9f }, // X goes backwards
            new CurvePoint { X = 1f, Y = 1f },
        ];
        Assert.NotEmpty(ProfileValidator.Validate(p));
    }

    [Fact]
    public void DuplicateSourceMapping_Fails()
    {
        var p = ValidProfile();
        p.ButtonMaps =
        [
            new ButtonMappingRule { Source = ButtonId.South, TargetKind = MappingTargetKind.VirtualButton, TargetButton = ButtonId.East },
            new ButtonMappingRule { Source = ButtonId.South, TargetKind = MappingTargetKind.VirtualButton, TargetButton = ButtonId.West },
        ];
        Assert.NotEmpty(ProfileValidator.Validate(p));
    }

    [Fact]
    public void EnsureValid_ThrowsProfileValidationException()
    {
        var p = ValidProfile();
        p.Name = "";
        Assert.Throws<ProfileValidationException>(() => ProfileValidator.EnsureValid(p));
    }
}
