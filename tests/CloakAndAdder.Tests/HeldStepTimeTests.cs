using CloakAndAdder.Core;
using Xunit;

public class HeldStepTimeTests
{
    [Theory]
    [InlineData(180, 1, 0, 180)]
    [InlineData(180, 1, 3, 165)]
    [InlineData(180, 1, 100, 20)]
    [InlineData(180, 4, 7, 175)]
    [InlineData(20, 1, 9, 20)]
    public void HoldingShortensTheStepDownToTheThreshold(int stepMs, int every, int heldSteps, int expected) =>
        Assert.Equal(expected, new GameConfig { HeldDecreaseMs = 5, HeldMinStepMs = 20, HeldDecreaseEvery = every }.HeldStepMs(stepMs, heldSteps));

    // A threshold above the normal step time never slows the snake down.
    [Fact]
    public void AHighThresholdDoesNotLengthenTheStep() => Assert.Equal(180, new GameConfig { HeldMinStepMs = 500 }.HeldStepMs(180, 5));
}
