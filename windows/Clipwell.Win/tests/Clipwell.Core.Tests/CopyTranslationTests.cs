using Xunit;
using Clipwell.Core.Settings;
using Clipwell.Core.AI;

public class CopyTranslationTests
{
    [Fact]
    public void OptInAndDirection()
    {
        var settings = new AppSettings();
        Assert.False(CopyTranslation.Enabled(settings));
        Assert.False(settings.PasteTranslation);
        Assert.Equal("Translate from Simplified Chinese into English.", CopyTranslation.Instruction(settings, "明天见。"));
        Assert.Null(CopyTranslation.Instruction(settings, "Hello"));
        settings.TranslateOnCopy = true;
        settings.ReverseAutomatically = true;
        Assert.True(CopyTranslation.Enabled(settings));
        Assert.Equal("Translate from English into Simplified Chinese.", CopyTranslation.Instruction(settings, "Hello"));
        settings.CopyTarget = "Japanese";
        Assert.Contains("Japanese", CopyTranslation.Instruction(settings, "你好"));
        settings.MonitoringPaused = true;
        Assert.False(CopyTranslation.Enabled(settings));
    }

    [Fact]
    public void ProtectShortcutsAndTransport()
    {
        Assert.True(CopyTranslation.IsReserved(new(2, 0x43)));
        Assert.True(CopyTranslation.IsReserved(new(2, 0x56)));
        Assert.False(CopyTranslation.IsReserved(new AppSettings().CopyTranslationHotkey));
        Assert.False(CopyTranslation.ValidEndpoint("http://remote.example"));
        Assert.True(CopyTranslation.ValidEndpoint("http://127.0.0.1:4000/v1"));
        Assert.True(CopyTranslation.ValidEndpoint("https://example.com/v1"));
    }
}
