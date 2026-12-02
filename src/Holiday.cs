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
using System.Reflection;

namespace VClicker
{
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
}
