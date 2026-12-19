namespace PICXY.Pad.EngineTests;

using PICXY.Pad.Core.Interfaces;
using PICXY.Pad.Engine.Output;
using Xunit;

/// <summary>
/// Transition and movement logic of the SendInput router. Tests run with
/// sendInputEnabled=false so nothing is injected into the machine.
/// </summary>
public class WindowsSendOutputRouterTests
{
    [Fact]
    public void Apply_SendsOnlyTransitions()
    {
        var router = new WindowsSendOutputRouter(sendInputEnabled: false);

        var frame = new OutputFrame();
        frame.KeysDown.Add("W");
        router.Apply(frame);
        router.Apply(frame); // held → no new downs
        Assert.Single(router.ActiveKeys);

        frame.KeysDown.Clear();
        router.Apply(frame); // released → up sent, set empty
        Assert.Empty(router.ActiveKeys);
    }

    [Fact]
    public void Dispose_ReleasesEverything()
    {
        var router = new WindowsSendOutputRouter(sendInputEnabled: false);
        var frame = new OutputFrame();
        frame.KeysDown.Add("A");
        frame.MouseDown.Add("Left");
        router.Apply(frame);

        router.Dispose();
        Assert.Empty(router.ActiveKeys);
        Assert.Empty(router.ActiveMouseButtons);
    }

    // ===== Relative mouse movement (Phase 6) =====

    [Fact]
    public void MouseDeltas_FractionalDeltasAccumulate()
    {
        var router = new WindowsSendOutputRouter(sendInputEnabled: false);

        var frame = new OutputFrame();
        frame.MouseDeltaX = 0.6f;
        router.Apply(frame);            // 0.6 → nothing submitted yet
        Assert.Equal(0, router.MoveCount);

        frame.Reset();
        frame.MouseDeltaX = 0.6f;
        router.Apply(frame);            // 1.2 → one integer move submitted
        Assert.Equal(1, router.MoveCount);

        frame.Reset();                  // zero delta → no extra move
        router.Apply(frame);
        Assert.Equal(1, router.MoveCount);
    }

    [Fact]
    public void MouseDeltas_NegativeDeltasMove()
    {
        var router = new WindowsSendOutputRouter(sendInputEnabled: false);
        var frame = new OutputFrame();
        frame.MouseDeltaX = -5f;
        frame.MouseDeltaY = 3f;

        router.Apply(frame);

        Assert.Equal(1, router.MoveCount);
    }
}
