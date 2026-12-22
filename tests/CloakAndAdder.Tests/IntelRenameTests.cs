using CloakAndAdder.Core;
using Xunit;

public class IntelRenameTests
{
    [Fact]
    public void SettingsSavedUnderTheOldNamesStillLoad()
    {
        var config = System.Text.Json.JsonSerializer.Deserialize<GameConfig>("""{"CoinBase":7,"LevelCoinMultiplier":2}""")!;
        Assert.Equal((7, 2), (config.IntelBase, config.LevelIntelMultiplier));
    }
}
