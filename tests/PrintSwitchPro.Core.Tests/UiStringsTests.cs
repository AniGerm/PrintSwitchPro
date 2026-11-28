using PrintSwitchPro.Core.Localization;

namespace PrintSwitchPro.Core.Tests;

public class UiStringsTests
{
    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    public void Update_action_labels_are_non_empty_and_reasonable_length(string language)
    {
        var ui = new UiStrings(language);

        Assert.False(string.IsNullOrWhiteSpace(ui.CheckForUpdates));
        Assert.False(string.IsNullOrWhiteSpace(ui.Download));
        Assert.False(string.IsNullOrWhiteSpace(ui.InstallNow));
        Assert.False(string.IsNullOrWhiteSpace(ui.UpdatesSection));

        // Keep labels short enough for AutoSize WinForms buttons at ~520px dialog width.
        Assert.InRange(ui.CheckForUpdates.Length, 1, 28);
        Assert.InRange(ui.Download.Length, 1, 20);
        Assert.InRange(ui.InstallNow.Length, 1, 20);
    }

    [Fact]
    public void German_update_labels_use_expected_wording()
    {
        var ui = new UiStrings("de");
        Assert.Equal("Updates prüfen", ui.CheckForUpdates);
        Assert.Equal("Herunterladen", ui.Download);
        Assert.Equal("Installieren", ui.InstallNow);
    }
}
