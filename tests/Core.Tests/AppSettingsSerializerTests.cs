using GoodWeb.Core.Domain;
using GoodWeb.Core.Settings;

namespace GoodWeb.Core.Tests;

public sealed class AppSettingsSerializerTests
{
    [Fact]
    public void SaveThenLoad_RoundTripsCriticalFields()
    {
        var file = Path.Combine(Path.GetTempPath(), $"goodweb-settings-{Guid.NewGuid():N}.json");

        try
        {
            var input = new AppSettings
            {
                SchemaVersion = 3,
                IsolationMode = IsolationMode.IsolatedPerSite,
                DarkTheme = false,
                IncludeUrlQueryInLogs = true,
                IncludeUrlFragmentInLogs = true,
                ResourceSampleIntervalSeconds = 9,
                SharedProfileFolderName = "shared-x",
            };

            AppSettingsSerializer.Save(file, input);
            var loaded = AppSettingsSerializer.LoadOrCreate(file);

            Assert.Equal(input.SchemaVersion, loaded.SchemaVersion);
            Assert.Equal(input.IsolationMode, loaded.IsolationMode);
            Assert.Equal(input.DarkTheme, loaded.DarkTheme);
            Assert.Equal(input.IncludeUrlQueryInLogs, loaded.IncludeUrlQueryInLogs);
            Assert.Equal(input.IncludeUrlFragmentInLogs, loaded.IncludeUrlFragmentInLogs);
            Assert.Equal(input.ResourceSampleIntervalSeconds, loaded.ResourceSampleIntervalSeconds);
            Assert.Equal(input.SharedProfileFolderName, loaded.SharedProfileFolderName);
        }
        finally
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }
}
