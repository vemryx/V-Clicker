using System;
using System.Drawing;
using System.IO;
using static VClicker.Tests.Program;

namespace VClicker.Tests
{
    /// <summary>The Christmas 2026 edition: on from 1 Dec 2026 to 6 Jan 2027, off by itself after, off by a switch.</summary>
    internal static class HolidayTests
    {
        private static readonly DateTime Christmas = new DateTime(2026, 12, 25, 12, 0, 0);

        /// <summary>Runs <paramref name="body"/> with the holiday clock at <paramref name="now"/>, then puts it back.</summary>
        internal static void At(DateTime now, Action body)
        {
            Func<DateTime> saved = Holiday.Clock;
            Holiday.Clock = () => now;
            try { body(); }
            finally { Holiday.Clock = saved; }
        }

        public static void Run()
        {
            Test("holiday: the season is 1 Dec 2026 to 6 Jan 2027, both days included", () =>
            {
                var cases = new[]
                {
                    (new DateTime(2026, 11, 30, 23, 59, 59), false), (new DateTime(2026, 12, 1, 0, 0, 0), true),
                    (new DateTime(2026, 12, 25, 12, 0, 0), true), (new DateTime(2027, 1, 6, 23, 59, 59), true),
                    (new DateTime(2027, 1, 7, 0, 0, 0), false), (new DateTime(2027, 12, 1, 0, 0, 0), false)
                };
                foreach (var (when, expected) in cases)
                    At(when, () => Equal(expected, Holiday.InSeason, when.ToString("s")));
            });

            Test("holiday: the option turns it off", () => At(Christmas, () =>
            {
                True(Holiday.Active(new ClickSettings()), "on by default in season");
                True(!Holiday.Active(new ClickSettings { Holiday = false }), "off when unticked");
            }));

            Test("holiday: the option survives a save and load", () =>
            {
                string ini = Path.Combine(Path.GetTempPath(), "vclicker-holiday-" + Guid.NewGuid().ToString("N") + ".ini");
                try
                {
                    new ClickSettings { Holiday = false }.Save(ini);
                    True(File.ReadAllText(ini).Contains("Holiday=False"), "written to the .ini");
                    Equal(false, ClickSettings.Load(ini).Holiday, "read back");
                    Equal(true, new ClickSettings().Holiday, "default");
                }
                finally { File.Delete(ini); }
            });

            Test("holiday: the icons and sounds are embedded", () =>
            {
                foreach (string name in new[] { "icon-natal.ico", "icon-natal-256.png", "bell-start.wav", "bell-stop.wav" })
                    using (Stream stream = typeof(Holiday).Assembly.GetManifestResourceStream(name))
                        True(stream != null && stream.Length > 0, name);
                using (Icon icon = Holiday.LoadIcon(true)) True(icon.Width > 0, "the hat icon loads");
                using (Image logo = Holiday.LoadLogo(true)) Equal(256, logo.Width, "the hat logo");
            });
        }
    }
}
