// WireSensei by Taqieddin — https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace WireSensei
{
    /// <summary>
    /// Standalone WinForms smoke checks for the redesigned GH1 popup. Runs
    /// without Rhino or Grasshopper and verifies design geometry, the shared
    /// search data (groups, favorites, contexts), reuse and paint speed.
    /// </summary>
    class Smoke
    {
        static object Field(object o,string name)=>o.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);

        [STAThread] static void Main()
        {
            // 20k synthetic entries keep the startup/reuse checks representative.
            var data=Enumerable.Range(0,20000).Select(i=>new Entry{Name="Test "+i,Nick="T",Category="Test"}).ToList();
            data[0].Id=Guid.NewGuid();
            var g=new Collection{Name="Favorites",Alias="fav"};
            g.Members.Add(data[0].Id);
            Preferences.Current=new Preferences();
            Preferences.Current.NormalizeAppearance();
            // Fresh GH1 defaults: Grasshopper design, Follow GH2 accent, Detached rail.
            if(Preferences.Current.EffectiveDesign!=UiStyle.DesignGrasshopper || Preferences.Current.EffectiveAccent!=UiStyle.AccentFollowGrasshopper || !Preferences.Current.RailFloating)
                throw new Exception("GH1 defaults must be Grasshopper + Follow GH2 + Detached rail");
            var defaultTheme=new PopupTheme(Preferences.Current);
            if(!defaultTheme.Grasshopper || !defaultTheme.FollowGrasshopper || defaultTheme.SearchBorderWidth!=0f ||
               defaultTheme.SearchFill.ToArgb()!=Color.White.ToArgb())
                throw new Exception("Default Grasshopper/Follow GH2 theme mismatch");
            if(defaultTheme.FavoriteStar.A!=255)throw new Exception("Favorite star token must be opaque");
            Preferences.Current.Groups.Add(g);
            Color[] designPapers={Color.FromArgb(222,226,230),Color.White,Color.White};
            foreach(int design in new[]{0,1,2}){
                Preferences.Current.Design=design;Preferences.Current.Accent=0;Preferences.Current.PopupMotionMs=0;
                for(int repeat=0;repeat<2;repeat++){
                    var watch=Stopwatch.StartNew();
                    using(var p=new Palette(data,"Curve",false,x=>{})){
                        var query=p.Controls.OfType<TextBox>().Single();
                        if(p.Controls.OfType<ListBox>().Any())throw new Exception("New popup paints rows itself");
                        // Fresh defaults use the Detached rail: detached compact
                        // card (8 px gap) left of the unchanged list card.
                        int rail=design==0?32:design==2?42:34;
                        int width=(design==0?254:280)+rail+8, height=design==0?326:372;
                        if(p.Size!=new Size(width,height))throw new Exception("Design+rail size mismatch "+design+" "+p.Size);
                        var theme=new PopupTheme(Preferences.Current);
                        if(p.BackColor.ToArgb()!=theme.Paper.ToArgb())throw new Exception("Theme paper mismatch");
                        if(theme.Paper.ToArgb()!=designPapers[design].ToArgb())throw new Exception("Follow GH2 paper mismatch design "+design);
                        // A 20k list keeps all rows available for scrolling; only visible rows paint.
                        var matches=(System.Collections.IList)Field(p,"matches");
                        if(matches.Count!=20000)throw new Exception("Expected all results available, got "+matches.Count);
                        query.Text="Test 19999";
                        matches=(System.Collections.IList)Field(p,"matches");
                        if(matches.Count!=1 || matches[0]!=data.Last())throw new Exception("Search failed count="+matches.Count);
                        query.Text="";
                        matches=(System.Collections.IList)Field(p,"matches");
                        if(matches.Count!=20000 || (int)Field(p,"selected")!=0)throw new Exception("Reset selection failed");
                        // Context tokens reuse the same single-box search (no filter buttons).
                        if(p.Controls.OfType<Button>().Any())throw new Exception("Old filter buttons must be gone");
                        foreach(var pair in new[]{"Mesh @me","Surface @sf","Text @tx","Curve @cr","List @li"}){
                            var parts=pair.Split(' ');
                            p.Prepare(data,parts[0],false,x=>{});
                            if(query.Text!="")throw new Exception("New prepare kept stale query");
                        }
                        query.Text="@gr";
                        matches=(System.Collections.IList)Field(p,"matches");
                        if(matches.Count!=1 || ((Entry)matches[0]).Group!=g)throw new Exception("Group list");
                        query.Text="@fav";
                        matches=(System.Collections.IList)Field(p,"matches");
                        if(matches.Count!=2 || ((Entry)matches[0]).Group!=g || matches[1]!=data[0])throw new Exception("Favorites list");
                        if(repeat==0){
                            using(var frame=new Bitmap(p.Width,p.Height)){
                                var times=new List<double>();
                                for(int n=0;n<31;n++){
                                    watch.Restart();
                                    p.Prepare(data,"Curve",false,x=>{});
                                    p.DrawToBitmap(frame,p.ClientRectangle);
                                    foreach(Control c in p.Controls)c.DrawToBitmap(frame,c.Bounds);
                                    if(n>0)times.Add(watch.Elapsed.TotalMilliseconds);
                                }
                                times.Sort();
                                Console.WriteLine("20k entries design {0}, repeated prepare + offscreen paint: median {1:F2} ms, p95 {2:F2} ms",design,times[14],times[28]);
                            }
                            if(Environment.GetEnvironmentVariable("WS_PREVIEW")!=null){
                                using(var bmp=new Bitmap(p.Width,p.Height)){
                                    p.DrawToBitmap(bmp,p.ClientRectangle);
                                    foreach(Control c in p.Controls)c.DrawToBitmap(bmp,c.Bounds);
                                    bmp.Save(Environment.GetEnvironmentVariable("WS_PREVIEW")+"-d"+design+".png");
                                }
                            }
                        }
                    }
                    if(repeat==0)Console.WriteLine("Hidden palette construction design {0}: {1} ms",design,watch.ElapsedMilliseconds);
                }
            }
            // Left rail placement checks: Sticking is docked (no gap), Floating is
            // detached by 8 px on the left, No rail restores the list-only width.
            foreach(int design in new[]{0,1,2}){
                Preferences.Current.Design=design;Preferences.Current.Accent=0;Preferences.Current.PopupMotionMs=0;
                int rail=design==0?32:design==2?42:34;
                int list=design==0?254:280;
                int height=design==0?326:372;
                Preferences.Current.ShowRail=true;Preferences.Current.RailFloating=false;
                using(var p=new Palette(data,"Curve",false,x=>{})){
                    if(p.Size!=new Size(list+rail,height) || (int)Field(p,"_listX")!=rail)
                        throw new Exception("Docked left rail geometry mismatch design "+design+" "+p.Size);
                    var railCard=(RectangleF)p.GetType().GetMethod("RailCardRect",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(p,null);
                    if(railCard.Y!=0 || railCard.Height!=height)throw new Exception("Docked rail must fill the left strip "+railCard);
                    Preferences.Current.RailFloating=true;p.Prepare(data,"Curve",false,x=>{});
                    if(p.Size!=new Size(list+rail+8,height) || (int)Field(p,"_listX")!=rail+8)
                        throw new Exception("Detached left rail geometry mismatch design "+design+" "+p.Size);
                    railCard=(RectangleF)p.GetType().GetMethod("RailCardRect",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(p,null);
                    if(railCard.Y!=0 || !(railCard.Height<height))throw new Exception("Detached rail must be a top-left separate card "+railCard);
                    Preferences.Current.ShowRail=false;p.Prepare(data,"Curve",false,x=>{});
                    if(p.Size!=new Size(list,height) || (int)Field(p,"_listX")!=0)
                        throw new Exception("No-rail geometry mismatch design "+design+" "+p.Size);
                }
            }
            Preferences.Current.ShowRail=true;Preferences.Current.RailFloating=false;
            // Every built-in accent and a translucent custom Swatch resolve to a valid theme.
            foreach(int accent in Enumerable.Range(0,UiStyle.AccentCount)){
                for(int design=0;design<UiStyle.DesignCount;design++){
                    var t=new PopupTheme(design,accent,null);
                    // Grasshopper's native bottom search strip intentionally has
                    // no border (transparent); Minimal/Soft keep opaque borders.
                    if(t.Paper.A!=255 || t.FavoriteStar.A!=255 || (!t.Grasshopper && t.SearchBorder.A!=255))throw new Exception("Accent theme invalid");
                }
            }
            Preferences.Current.Styles.Add(new Swatch{Name="Translucent",Paper=unchecked((int)0x70ffffff),Ink=Color.Black.ToArgb(),Highlight=Color.Gray.ToArgb()});
            Preferences.Current.Accent=UiStyle.AccentCount;
            var custom=new PopupTheme(Preferences.Current);
            if(custom.Opacity!=112 || custom.ListCardRadius!=(Preferences.Current.Design==2?16f:2f))throw new Exception("Custom palette opacity/radius");
            // Favorite star beside favorited row names: mark synthetic row 0 as
            // a favorite and paint each design; optional WS_PREVIEW captures let
            // the popup star be inspected visually without touching user data.
            Preferences.Current=new Preferences();
            Preferences.Current.NormalizeAppearance();
            Preferences.Current.ToggleFavorite(data[0]);
            if(!Preferences.Current.IsFavorite(data[0].Id))throw new Exception("GH1 favorite toggle failed");
            foreach(int design in new[]{0,1,2}){
                Preferences.Current.Design=design;Preferences.Current.Accent=0;Preferences.Current.ShowRail=false;
                using(var p=new Palette(data,"Curve",false,x=>{})){
                    var query=p.Controls.OfType<TextBox>().Single();
                    query.Text="Test 0";
                    using(var bmp=new Bitmap(p.Width,p.Height)){
                        p.DrawToBitmap(bmp,p.ClientRectangle);
                        foreach(Control c in p.Controls)c.DrawToBitmap(bmp,c.Bounds);
                        var capture=Environment.GetEnvironmentVariable("WS_PREVIEW");
                        if(capture!=null)bmp.Save(capture+"-favorite-d"+design+".png");
                    }
                }
            }
            Console.WriteLine("GH1 popup design, theme, search, reuse and paint checks passed");
        }
    }
}
