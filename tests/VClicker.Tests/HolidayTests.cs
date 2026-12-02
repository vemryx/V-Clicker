using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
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

        /// <summary>A main window off screen, on a throwaway settings file, at <paramref name="now"/>.</summary>
        internal static void WithForm(DateTime now, Action<MainForm, string> body, ClickSettings settings = null)
        {
            string ini = Path.Combine(Path.GetTempPath(), "vclicker-holiday-" + Guid.NewGuid().ToString("N") + ".ini");
            try
            {
                (settings ?? new ClickSettings { Language = "en", StartDelaySeconds = 0, Sounds = false }).Save(ini);
                At(now, () =>
                {
                    using (var form = new MainForm(ini, new NullSink()) { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) })
                    {
                        form.Show();
                        body(form, ini);
                        form.Engine.Stop();
                    }
                });
            }
            finally { File.Delete(ini); }
        }

        /// <summary>Snow-white pixels in the top <paramref name="band"/> px of a rendered control.</summary>
        private static int SnowPixels(Control control, int band)
        {
            using (var picture = new Bitmap(control.Width, control.Height))
            {
                control.DrawToBitmap(picture, new Rectangle(Point.Empty, control.Size));
                int count = 0;
                for (int y = 0; y < Math.Min(band, picture.Height); y++)
                    for (int x = 0; x < picture.Width; x++)
                    {
                        Color c = picture.GetPixel(x, y);
                        if (c.R > 230 && c.G > 230 && c.B > 230) count++;
                    }
                return count;
            }
        }

        /// <summary>Lets the window's timers run for up to <paramref name="ms"/> or until <paramref name="done"/>.</summary>
        private static void Pump(int ms, Func<bool> done = null)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < ms && !(done?.Invoke() ?? false))
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(5);
            }
        }

        public static void Run()
        {
            Test("holiday: snow falls only while V-Clicker is the active window", () => WithForm(Christmas, (form, ini) =>
            {
                form.Activate();
                Pump(500, () => Form.ActiveForm == form);
                form.UpdateSnow();
                True(!form.SnowFalling || Form.ActiveForm == form, "falling only in front");
                using (var other = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000), ShowInTaskbar = false })
                {
                    other.Show();
                    other.Activate();
                    Pump(500, () => Form.ActiveForm != form);
                    form.UpdateSnow();
                    True(!form.SnowFalling, "behind another window (the game): the snow stands still, the timer is off");
                    True(All(form).OfType<StatusDisplay>().Single().Snow != null, "still drawn, just not falling");
                }
            }));

            Test("holiday: the bells stay pinned in memory while Windows plays them", () =>
            {
                foreach (bool starting in new[] { true, false })
                {
                    System.Runtime.InteropServices.GCHandle handle = Holiday.BellHandle(starting);
                    True(handle.IsAllocated && handle.AddrOfPinnedObject() != IntPtr.Zero, "pinned");
                    True(handle.Equals(Holiday.BellHandle(starting)), "one buffer for the whole run");
                    byte[] bytes = (byte[])handle.Target;
                    Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4), "a WAV");
                }
            });

            Test("holiday: the greeting leaves the whole note visible on the display", () =>
            {
                foreach (string language in new[] { "pt", "en" })
                    WithForm(Christmas, (form, ini) =>
                    {
                        StatusDisplay display = All(form).OfType<StatusDisplay>().Single();
                        using (Graphics g = display.CreateGraphics())
                        {
                            var (greeting, note) = display.MessageLayout(g);
                            Size needed = TextRenderer.MeasureText(g, display.Message, Theme.Ui(9f), new Size(note.Width, int.MaxValue),
                                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                            True(note.Height >= needed.Height, language + ": the note needs " + needed.Height + " px, has " + note.Height);
                            True(greeting.Bottom <= note.Top, language + ": the greeting sits above the note");
                        }
                    }, new ClickSettings { Language = language, Advanced = true });
            });

            Test("holiday: start and stop ring a bell in season, beep out of it, stay silent when sounds are off", () =>
            {
                At(Christmas, () =>
                {
                    Equal(Cue.Bell, Holiday.CueFor(new ClickSettings()), "in season");
                    Equal(Cue.None, Holiday.CueFor(new ClickSettings { Sounds = false }), "sounds off");
                    Equal(Cue.Beep, Holiday.CueFor(new ClickSettings { Holiday = false }), "switch off");
                });
                At(new DateTime(2026, 10, 1), () => Equal(Cue.Beep, Holiday.CueFor(new ClickSettings()), "out of season"));
            });

            Test("holiday: the bells are short PCM WAVs", () =>
            {
                foreach (string name in new[] { "bell-start.wav", "bell-stop.wav" })
                    using (Stream stream = typeof(Holiday).Assembly.GetManifestResourceStream(name))
                    using (var reader = new BinaryReader(stream))
                    {
                        Equal("RIFF", new string(reader.ReadChars(4)), name);
                        reader.ReadInt32();
                        Equal("WAVE", new string(reader.ReadChars(4)), name);
                        Equal("fmt ", new string(reader.ReadChars(4)), name);
                        int fmtSize = reader.ReadInt32();
                        Equal((short)1, reader.ReadInt16(), name + " PCM");
                        Equal((short)1, reader.ReadInt16(), name + " mono");
                        Equal(44100, reader.ReadInt32(), name + " rate");
                        reader.ReadInt32();
                        reader.ReadInt16();
                        Equal((short)16, reader.ReadInt16(), name + " bits");
                        reader.ReadBytes(fmtSize - 16);
                        while (new string(reader.ReadChars(4)) is string chunk && chunk != "data") reader.ReadBytes(reader.ReadInt32());
                        double seconds = reader.ReadInt32() / 88200.0;
                        True(seconds > 0.1 && seconds <= 0.21, name + " lasts " + seconds + " s");
                    }
            });

            Test("holiday: snowflakes fall and wrap inside the glass", () =>
            {
                var field = new SnowField();
                PointF[] before = field.Positions.ToArray();
                field.Step(0.5f);
                True(field.Positions.Zip(before, (a, b) => a.Y > b.Y || a.Y < b.Y - 0.5f).All(x => x), "every flake fell (or wrapped to the top)");
                for (int i = 0; i < 400; i++) field.Step(0.5f);
                True(field.Positions.All(p => p.Y >= 0 && p.Y <= 1 && p.X >= -0.05f && p.X <= 1.05f), "they stay in the glass");
                True(new SnowField().Positions.SequenceEqual(new SnowField().Positions), "the same snow every time (fixed seed)");
            });

            Test("holiday: it snows only while stopped and visible, and not when switched off", () => WithForm(Christmas, (form, ini) =>
            {
                StatusDisplay display = All(form).OfType<StatusDisplay>().Single();
                form.UpdateSnow();
                True(display.Snow != null, "snow on the glass while stopped");
                Equal(Holiday.AnimationsOn && Form.ActiveForm == form, form.SnowFalling, "falling in front, unless Windows animations are off");

                form.Toggle(false);
                form.UpdateSnow();
                True(display.Snow == null && !form.SnowFalling, "no snow while clicking");
                form.Engine.Stop();
                Pump(2000, () => form.Engine.Phase == EnginePhase.Idle);
                form.UpdateSnow();
                True(display.Snow != null, "back when stopped");

                form.WindowState = FormWindowState.Minimized;
                form.UpdateSnow();
                True(!form.SnowFalling, "no timer while minimized");
                form.WindowState = FormWindowState.Normal;
                form.UpdateSnow();
                Equal(Holiday.AnimationsOn && Form.ActiveForm == form, form.SnowFalling, "falling again when restored");

                form.HolidayCheck.Checked = false;
                True(display.Snow == null && !form.SnowFalling, "switched off: gone at once");
            }, new ClickSettings { Language = "en", Advanced = true, StartDelaySeconds = 0, Sounds = false }));

            Test("holiday: snow sits on the Start key at rest, never on Stop", () => WithForm(Christmas, (form, ini) =>
            {
                KeyButton start = form.StartKey;
                True(start.SnowCap, "the Start key wears snow in season");
                int band = Theme.Dp(12);
                True(SnowPixels(start, band) > start.Width, "white snow along the top: " + SnowPixels(start, band));
                form.Toggle(false);
                True(start.Latched, "clicking: the key is latched as Stop");
                Equal(0, SnowPixels(start, band), "no snow on Stop");
                form.Engine.Stop();
            }));

            Test("holiday: no snow on the Start key out of season", () => WithForm(new DateTime(2026, 10, 1), (form, ini) =>
            {
                True(!form.StartKey.SnowCap, "no snow cap");
                Equal(0, SnowPixels(form.StartKey, Theme.Dp(12)), "nothing white on the amber key");
            }));

            Test("holiday: the resting message greets above the usual note", () => WithForm(Christmas, (form, ini) =>
            {
                StatusDisplay display = All(form).OfType<StatusDisplay>().Single();
                Equal(Loc.T("holiday.greeting"), display.Highlight, "greeting");
                Equal(Loc.T("stat.note"), display.Message, "the usual note stays");
                True(display.AccessibilityObject.Value.Contains(Loc.T("holiday.greeting")), "read to screen readers");
                form.HolidayCheck.Checked = false;
                Equal(string.Empty, display.Highlight, "gone when switched off");
                Equal(Loc.T("stat.note"), display.Message, "the note alone");
            }, new ClickSettings { Language = "pt", Advanced = true }));

            Test("holiday: in season the window wears the hat and Options offer the switch", () => WithForm(Christmas, (form, ini) =>
            {
                True(form.HolidayOn, "on in season");
                True(form.HolidayCheck.Visible && form.HolidayCheck.Checked, "the switch is shown, ticked");
                Equal(Loc.T("opt.holiday"), form.HolidayCheck.Text, "label");
            }, new ClickSettings { Language = "en", Advanced = true }));

            Test("holiday: out of season nothing changes and the switch is hidden", () => WithForm(new DateTime(2026, 10, 1), (form, ini) =>
            {
                True(!form.HolidayOn, "off out of season");
                True(!form.HolidayCheck.Visible, "no switch out of season");
            }, new ClickSettings { Language = "en", Advanced = true }));

            Test("holiday: unticking the switch puts the normal icon back at once", () => WithForm(Christmas, (form, ini) =>
            {
                Icon hat = form.Icon;
                form.HolidayCheck.Checked = false;
                True(!form.HolidayOn, "off right away");
                True(!ReferenceEquals(hat, form.Icon), "the window icon was replaced");
                Equal(false, ClickSettings.Load(ini).Holiday, "saved");
                form.HolidayCheck.Checked = true;
                True(form.HolidayOn, "back on");
            }, new ClickSettings { Language = "en", Advanced = true }));

            Test("holiday: the theme ends by itself when 6 January passes, without a restart", () =>
                WithForm(new DateTime(2027, 1, 6, 23, 59, 30), (form, ini) =>
                {
                    True(form.HolidayOn, "on at the last minute");
                    Holiday.Clock = () => new DateTime(2027, 1, 7, 0, 0, 30);
                    form.CheckSeason();
                    True(!form.HolidayOn, "off on 7 January");
                    True(!form.HolidayCheck.Visible, "the switch goes with it");
                }, new ClickSettings { Language = "en", Advanced = true }));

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
