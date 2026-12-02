/*
 * Christmas Edition 2026 (docs/superpowers/specs/2026-12-02-natal-2026-design.md).
 * Everything seasonal lives here; the rest of the app only calls in. On from 1 Dec 2026 to 6 Jan 2027 and switched off
 * by Options > Holiday theme. A documented exception to DESIGN.md (see "Seasonal Exception"); removed in January.
 */
using System;
using System.Drawing;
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

        /// <summary>The header logo (256 px), detached from its stream.</summary>
        public static Image LoadLogo(bool holiday)
        {
            using (Stream stream = Resource(holiday ? "icon-natal-256.png" : "icon-256.png"))
            using (var decoded = new Bitmap(stream))
                return new Bitmap(decoded); // GDI+ needs the source stream open for the life of a stream-backed Bitmap
        }
    }
}
