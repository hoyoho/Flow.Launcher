using System.Text.Json;
using Flow.Launcher.Infrastructure.UserSettings;
using NUnit.Framework;

namespace Flow.Launcher.Test
{
    [TestFixture]
    public class SettingsMigrationTest
    {
        [Test]
        public void OnDeserialized_MigratesLegacyGameModeHotkey()
        {
            var settings = JsonSerializer.Deserialize<Settings>(
                """{"ToggleGameModeHotkey":"Ctrl+Alt+G"}""");

            Assert.That(settings, Is.Not.Null);
            Assert.That(settings.ToggleSilentModeHotkey, Is.EqualTo("Ctrl+Alt+G"));
            Assert.That(settings.ToggleGameModeHotkey, Is.Null);
        }

        [Test]
        public void OnDeserialized_KeepsDefaultWhenLegacyHotkeyIsAbsent()
        {
            var settings = JsonSerializer.Deserialize<Settings>("{}");

            Assert.That(settings, Is.Not.Null);
            Assert.That(settings.ToggleSilentModeHotkey, Is.EqualTo("Ctrl+F12"));
            Assert.That(settings.ToggleGameModeHotkey, Is.Null);
        }
    }
}
