/*
 * Christmas Edition 2026 (docs/superpowers/specs/2026-12-02-natal-2026-design.md).
 * Everything seasonal lives here; the rest of the app only calls in. On from 1 Dec 2026 to 6 Jan 2027 and switched off
 * by Options > Holiday theme. A documented exception to DESIGN.md (see "Seasonal Exception"); removed in January.
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;

namespace VClicker
{
    /// <summary>What a Start / Stop sound cue plays.</summary>
    internal enum Cue { None, Beep, Bell }

    internal static class Holiday
    {
        public static readonly DateTime First = new DateTime(2026, 12, 1);
        public static readonly DateTime Last = new DateTime(2027, 1, 6, 23, 59, 59);

        /// <summary>The local time the season is judged by; the tests pin it.</summary>
        public static Func<DateTime> Clock = () => DateTime.Now;

        public static bool InSeason
        {
            get
            {
                DateTime now = Clock();
                return now >= First && now <= Last;
            }
        }

        /// <summary>In season and not switched off.</summary>
        public static bool Active(ClickSettings settings) => InSeason && settings.Holiday;

        private static Stream Resource(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name);

        /// <summary>The app icon: the hat one in season, the usual one otherwise.</summary>
        public static Icon LoadIcon(bool holiday)
        {
            using (Stream stream = Resource(holiday ? "icon-natal.ico" : "icon.ico"))
                return new Icon(stream);
        }

        /// <summary>Start and Stop: sleigh bells in season, the usual beep otherwise, nothing with sound cues off.</summary>
        public static Cue CueFor(ClickSettings settings) => !settings.Sounds ? Cue.None : Active(settings) ? Cue.Bell : Cue.Beep;

        private static GCHandle startBell, stopBell;

        /// <summary>
        /// The Start or Stop bell's WAV, pinned for the life of the process: Windows reads it while the sound plays
        /// asynchronously, so it must never move (a managed array handed to PlaySound would only be pinned for the call).
        /// </summary>
        internal static GCHandle BellHandle(bool starting)
        {
            if (starting ? startBell.IsAllocated : stopBell.IsAllocated) return starting ? startBell : stopBell;
            byte[] wav;
            using (Stream stream = Resource(starting ? "bell-start.wav" : "bell-stop.wav"))
            using (var copy = new MemoryStream())
            {
                stream.CopyTo(copy);
                wav = copy.ToArray();
            }
            GCHandle handle = GCHandle.Alloc(wav, GCHandleType.Pinned);
            if (starting) startBell = handle;
            else stopBell = handle;
            return handle;
        }

        /// <summary>Rings the Start or Stop bell without waiting for it; the usual beep if Windows cannot play it.</summary>
        public static void Ring(bool starting)
        {
            const uint SND_ASYNC = 0x1, SND_NODEFAULT = 0x2, SND_MEMORY = 0x4;
            if (Native.PlaySound(BellHandle(starting).AddrOfPinnedObject(), IntPtr.Zero, SND_ASYNC | SND_NODEFAULT | SND_MEMORY)) return;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate { Native.Beep(starting ? 880u : 520u, starting ? 70u : 90u); });
        }

        /// <summary>Windows' "Show animations in Windows" setting; snow stands still when it is off.</summary>
        public static bool AnimationsOn
        {
            get
            {
                int on = 1;
                return !Native.SystemParametersInfo(Native.SPI_GETCLIENTAREAANIMATION, 0, ref on, 0) || on != 0;
            }
        }

        private static readonly Color Snow = Color.FromArgb(0xF4, 0xF6, 0xF8);

        /// <summary>
        /// A layer of snow along the top of a key face (the Start key at rest): a wavy lower edge with a few drips, a thin
        /// shadow under it, clipped to the face. Fixed shape, so it never moves between paints.
        /// </summary>
        public static void DrawSnowCap(Graphics g, RectangleF face)
        {
            float k = Theme.Scale;
            float left = face.Left + 2 * k, right = face.Right - 2 * k, top = face.Top - k, depth = 5 * k;
            var edge = new List<PointF> { new PointF(right, top) };
            float wave = 14 * k, amplitude = 1.5f * k;
            int steps = Math.Max(8, (int)((right - left) / (2 * k)));
            for (int i = 0; i <= steps; i++)
            {
                float x = right - (right - left) * i / steps;
                float y = top + depth + amplitude * (float)Math.Sin((x - left) / wave * 2 * Math.PI + 0.7);
                // Drips at fixed fractions of the width.
                foreach (float at in new[] { 0.18f, 0.57f, 0.83f })
                {
                    float centre = left + (right - left) * at, d = Math.Abs(x - centre), reach = 3 * k;
                    if (d < reach) y += (2.5f * k) * (float)Math.Cos(d / reach * Math.PI / 2);
                }
                edge.Add(new PointF(x, y));
            }
            edge.Add(new PointF(left, top));

            using (GraphicsPath clip = Theme.RoundRect(face, Math.Max(1, Math.Min(4 * k, face.Height / 3))))
            using (var snow = new GraphicsPath())
            {
                snow.AddPolygon(edge.ToArray());
                GraphicsState state = g.Save();
                g.SetClip(clip);
                using (var shade = (GraphicsPath)snow.Clone())
                using (var brush = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
                {
                    using (var shift = new Matrix()) { shift.Translate(0, k); shade.Transform(shift); }
                    g.FillPath(brush, shade);
                }
                using (var brush = new SolidBrush(Snow)) g.FillPath(brush, snow);
                g.Restore(state);
            }
        }

        /// <summary>The header logo (256 px), detached from its stream.</summary>
        public static Image LoadLogo(bool holiday)
        {
            using (Stream stream = Resource(holiday ? "icon-natal-256.png" : "icon-256.png"))
            using (var decoded = new Bitmap(stream))
                return new Bitmap(decoded); // GDI+ needs the source stream open for the life of a stream-backed Bitmap
        }
    }

    /// <summary>
    /// Snow on the display glass: a fixed set of flakes (same seed, same snow) falling slowly with a little sideways
    /// drift. Positions are fractions of the glass, so the snow fits any size and DPI.
    /// </summary>
    internal sealed class SnowField
    {
        private const float GlassDp = 150f; // the display's glass is about this tall: speeds below are dp/s over it

        private readonly float[] baseX, y, speed, phase, size;
        private readonly int[] alpha;
        private float time;

        public SnowField(int seed = 2026, int count = 30)
        {
            var random = new Random(seed);
            baseX = new float[count];
            y = new float[count];
            speed = new float[count];
            phase = new float[count];
            size = new float[count];
            alpha = new int[count];
            for (int i = 0; i < count; i++)
            {
                baseX[i] = 0.02f + 0.96f * (float)random.NextDouble();
                y[i] = (float)random.NextDouble();
                speed[i] = (8f + 12f * (float)random.NextDouble()) / GlassDp;
                phase[i] = (float)(random.NextDouble() * 2 * Math.PI);
                size[i] = 1.5f + 1.5f * (float)random.NextDouble();
                alpha[i] = 50 + random.Next(66);
            }
        }

        private float X(int i) => baseX[i] + 0.016f * (float)Math.Sin(phase[i] + time * 0.9f);

        /// <summary>Where each flake is, as fractions of the glass (0..1 down, about 0..1 across).</summary>
        public PointF[] Positions => Enumerable.Range(0, y.Length).Select(i => new PointF(X(i), y[i])).ToArray();

        public void Step(float seconds)
        {
            time += seconds;
            for (int i = 0; i < y.Length; i++)
            {
                y[i] += speed[i] * seconds;
                if (y[i] >= 1) y[i] -= (float)Math.Floor(y[i]);
            }
        }

        /// <summary>Draws the flakes inside the glass (call before any text, so the snow stays behind it).</summary>
        public void Draw(Graphics g, RectangleF glass)
        {
            float k = Theme.Scale;
            using (GraphicsPath clip = Theme.RoundRect(glass, 8 * k))
            {
                GraphicsState state = g.Save();
                g.SetClip(clip);
                for (int i = 0; i < y.Length; i++)
                {
                    float d = size[i] * k;
                    float cx = glass.Left + X(i) * glass.Width, cy = glass.Top + y[i] * glass.Height;
                    using (var brush = new SolidBrush(Color.FromArgb(alpha[i], Theme.Text)))
                        g.FillEllipse(brush, cx - d / 2, cy - d / 2, d, d);
                }
                g.Restore(state);
            }
        }
    }
}
