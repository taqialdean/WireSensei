// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Eto.Drawing;

namespace WireSensei.GH2
{
    /// <summary>
    /// Loads the embedded WireSensei brand artwork (the real brush-ring
    /// symbol and full logo supplied by Taqieddin) for window icons, the
    /// Options rail and the About dialog. The files are compiled into the RHP
    /// from the branding folder; a missing resource returns null so callers
    /// fall back gracefully instead of failing to open a window.
    /// </summary>
    internal static class Branding
    {
        const string IconResource="WireSensei.Branding.App.ico";
        const string SymbolResource="WireSensei.Branding.Symbol.png";
        const string FullResource="WireSensei.Branding.Full.png";
        static bool iconTried, symbolTried, fullTried;
        static Icon appIcon;
        static Bitmap symbol, full;

        /// <summary>Warm cream background sampled from the full logo artwork (253,247,240) so the bitmap blends without a seam.</summary>
        internal static readonly Color Cream=Color.FromArgb(253,247,240);

        /// <summary>Multi-size window icon: the symbol on the brand's warm cream tile, legible on light or dark title bars.</summary>
        internal static Icon AppIcon
        {
            get
            {
                if(!iconTried){iconTried=true;appIcon=LoadIcon(IconResource);}
                return appIcon;
            }
        }

        /// <summary>Transparent 96 px symbol used inline in the Options rail.</summary>
        internal static Bitmap Symbol
        {
            get
            {
                if(!symbolTried){symbolTried=true;symbol=LoadBitmap(SymbolResource);}
                return symbol;
            }
        }

        /// <summary>720 px wide full logo (symbol + wordmark on cream) for the About dialog.</summary>
        internal static Bitmap FullLogo
        {
            get
            {
                if(!fullTried){fullTried=true;full=LoadBitmap(FullResource);}
                return full;
            }
        }

        /// <summary>Opens one embedded branding resource stream, or null when absent.</summary>
        static Stream Open(string name)
        {
            try{return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
            catch(Exception ex){Debug.WriteLine(ex);return null;}
        }

        /// <summary>Creates an Eto icon from an embedded multi-size ICO stream.</summary>
        static Icon LoadIcon(string name)
        {
            try{
                using(var stream=Open(name))return stream==null?null:new Icon(stream);
            }catch(Exception ex){Debug.WriteLine(ex);return null;}
        }

        /// <summary>Creates an Eto bitmap from an embedded PNG stream.</summary>
        static Bitmap LoadBitmap(string name)
        {
            try{
                using(var stream=Open(name))return stream==null?null:new Bitmap(stream);
            }catch(Exception ex){Debug.WriteLine(ex);return null;}
        }
    }
}
