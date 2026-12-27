// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;

namespace WireSensei
{
    internal static class PopupMotion
    {
        internal static byte OpeningAlpha(byte target,double progress){
            double remaining=1-Math.Max(0,Math.Min(1,progress));
            return (byte)Math.Max(64,Math.Round(target*(1-0.25*remaining*remaining*remaining)));
        }
    }
}
