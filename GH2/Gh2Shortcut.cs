// WireSensei by Taqieddin — GPL-3.0-only — See LICENSE and NOTICE.
using System;
using System.Collections.Generic;
using Eto.Forms;

namespace WireSensei.GH2
{
    /// <summary>
    /// Pure search-shortcut rules shared by GH2 preferences, the Options view
    /// and the canvas keyboard hook. The shortcut only opens component search;
    /// it never wires or places anything by itself. Index order follows GH1 so
    /// the same labels and default (Tab, Tab) feel familiar in both hosts.
    /// </summary>
    internal static class Gh2Shortcut
    {
        /// <summary>Preset: Ctrl + Shift + K opens search.</summary>
        internal const int CtrlShiftK=0;
        /// <summary>Preset: Ctrl + Shift + J opens search.</summary>
        internal const int CtrlShiftJ=1;
        /// <summary>Preset: Ctrl + Shift + L opens search.</summary>
        internal const int CtrlShiftL=2;
        /// <summary>Shortcut disabled.</summary>
        internal const int Off=3;
        /// <summary>Default: two unmodified Tab presses within 450 ms open search.</summary>
        internal const int DoubleTab=4;
        /// <summary>User-recorded Ctrl+letter/digit or function-key shortcut.</summary>
        internal const int Custom=5;
        /// <summary>Number of shortcut choices stored in preferences.</summary>
        internal const int Count=6;
        /// <summary>Maximum gap between the two Tab presses of the default shortcut.</summary>
        internal const int DoubleTabWindowMs=450;

        /// <summary>User-facing labels for fixed shortcut indices.</summary>
        static readonly string[] labels={"Ctrl + Shift + K","Ctrl + Shift + J","Ctrl + Shift + L","Off","Tab, Tab","Record…"};

        /// <summary>Clamps a stored shortcut index to a known choice.</summary>
        internal static int Clamp(int index)=>index<0 || index>=Count?DoubleTab:index;

        /// <summary>Returns the display label for the selected shortcut and custom binding.</summary>
        internal static string Display(int shortcut,string custom)
        {
            shortcut=Clamp(shortcut);
            if(shortcut==Custom && !string.IsNullOrWhiteSpace(custom))return custom;
            return labels[shortcut];
        }

        /// <summary>Advances the shortcut selector through the fixed choices (used by the Options field).</summary>
        internal static int Cycle(int shortcut)
        {
            switch(Clamp(shortcut)){
                case DoubleTab:return CtrlShiftK;
                case CtrlShiftK:return CtrlShiftJ;
                case CtrlShiftJ:return CtrlShiftL;
                case CtrlShiftL:return Off;
                default:return DoubleTab;
            }
        }

        /// <summary>Normalises one key token from Eto or WPF into A-Z, 0-9 or F1-F24.</summary>
        static string Token(string token)
        {
            if(string.IsNullOrWhiteSpace(token))return null;
            token=token.Trim();
            if(token.Length==1){
                char c=char.ToUpperInvariant(token[0]);
                return (c>='A' && c<='Z') || (c>='0' && c<='9')?c.ToString():null;
            }
            if(token.Length==2 && (token[0]=='D' || token[0]=='d') && char.IsDigit(token[1]))return token[1].ToString();
            if(token[0]=='F' || token[0]=='f'){
                if(int.TryParse(token.Substring(1),out int n) && n>=1 && n<=24 && n!=4)return "F"+n;
            }
            return null;
        }

        /// <summary>
        /// Builds the canonical custom-shortcut text ("Ctrl+K", "Ctrl+Shift+K"
        /// or "F5"), or null when the combination is not allowed. Ctrl plus a
        /// letter/digit (optionally with Shift) and F1-F24 except F4 are accepted;
        /// Ctrl-only edit/system shortcuts are rejected like GH1 Options.Allowed.
        /// </summary>
        internal static string NormalizeToken(string token,bool ctrl,bool shift,bool alt)
        {
            if(alt)return null;
            token=Token(token);
            if(token==null)return null;
            if(token[0]=='F'){
                if(ctrl || shift)return null;
                return token;
            }
            if(!ctrl)return null;
            if(!shift && "ACVXZYSNOPF".IndexOf(token[0])>=0)return null;
            var parts=new List<string>{"Ctrl"};
            if(shift)parts.Add("Shift");
            parts.Add(token);
            return string.Join("+",parts);
        }

        /// <summary>Normalises an Eto key event into canonical custom-shortcut text, or null when invalid.</summary>
        internal static string NormalizeCustom(Keys key,bool ctrl,bool shift,bool alt)
        {
            Keys code=key & Keys.KeyMask;
            return NormalizeToken(code.ToString(),ctrl,shift,alt);
        }

        /// <summary>
        /// Validates and canonicalises shortcut text read from the settings
        /// file. Invalid or empty text becomes an empty string so a damaged
        /// value can never steal an unrelated key combination.
        /// </summary>
        internal static string CleanCustom(string text)
        {
            if(string.IsNullOrWhiteSpace(text))return "";
            bool ctrl=false,shift=false,alt=false;
            string token=null;
            foreach(var raw in text.Split('+')){
                string part=raw.Trim();
                if(part.Length==0)return "";
                if(string.Equals(part,"Ctrl",StringComparison.OrdinalIgnoreCase) || string.Equals(part,"Control",StringComparison.OrdinalIgnoreCase))ctrl=true;
                else if(string.Equals(part,"Shift",StringComparison.OrdinalIgnoreCase))shift=true;
                else if(string.Equals(part,"Alt",StringComparison.OrdinalIgnoreCase))alt=true;
                else if(token==null)token=part;
                else return "";
            }
            return NormalizeToken(token,ctrl,shift,alt)??"";
        }

        /// <summary>
        /// True when a key token plus WPF modifier state matches a fixed or
        /// custom shortcut. Double Tab is intentionally handled by the listener
        /// because it needs a time window between two presses.
        /// </summary>
        internal static bool Matches(int shortcut,string custom,string token,bool ctrl,bool shift,bool alt)
        {
            shortcut=Clamp(shortcut);
            string normalized=Token(token);
            if(normalized==null)return false;
            switch(shortcut){
                case CtrlShiftK:return ctrl && shift && !alt && normalized=="K";
                case CtrlShiftJ:return ctrl && shift && !alt && normalized=="J";
                case CtrlShiftL:return ctrl && shift && !alt && normalized=="L";
                case Off:return false;
                case DoubleTab:return false;
                case Custom:
                    if(string.IsNullOrWhiteSpace(custom))return false;
                    return string.Equals(NormalizeToken(normalized,ctrl,shift,alt),custom,StringComparison.Ordinal);
                default:return false;
            }
        }
    }
}
