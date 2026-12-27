// WireSensei by Taqieddin — GPL-3.0-only — See LICENSE and NOTICE.
using System;
using System.Drawing;
using System.IO;
using System.Reflection;

namespace WireSensei
{
    /// <summary>
    /// Loads the real WireSensei brand assets embedded in the GH1 GHA so the
    /// redesigned Options rail and window title bar match GH2. Missing
    /// resources simply return null and the caller draws a text-only fallback.
    /// </summary>
    internal static class Branding
    {
        /// <summary>Real brush-ring symbol shown beside WIRESENSEI in the Options rail.</summary>
        internal static readonly Bitmap Symbol=LoadBitmap("WireSensei.Branding.Symbol.png");
        /// <summary>Multi-size app icon used by Options and Statistics windows.</summary>
        internal static readonly Icon AppIcon=LoadIcon("WireSensei.Branding.App.ico");
        /// <summary>720 px wide full logo (symbol + wordmark on cream) for the branded About dialog.</summary>
        internal static readonly Bitmap FullLogo=LoadBitmap("WireSensei.Branding.Full.png");

        /// <summary>Reads an embedded bitmap resource without locking the assembly file.</summary>
        static Bitmap LoadBitmap(string name)
        {
            try{
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
                    if(stream==null)return null;
                    using(var source=new Bitmap(stream))return new Bitmap(source);
                }
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);return null;}
        }

        /// <summary>Reads an embedded icon resource and returns an independent icon copy.</summary>
        static Icon LoadIcon(string name)
        {
            try{
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
                    if(stream==null)return null;
                    return new Icon(stream);
                }
            }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.Message);return null;}
        }
    }
}
