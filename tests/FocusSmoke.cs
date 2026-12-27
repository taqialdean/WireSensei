// WireSensei by Taqieddin — https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace WireSensei
{
    /// <summary>
    /// Standalone input/focus regression checks for the redesigned GH1 popup:
    /// first-key recovery, rapid typing with arrow/Enter, Escape, loading-time
    /// Enter, group dispatch, paging and focus on the bottom search field in
    /// all three designs. Runs without Rhino or Grasshopper.
    /// </summary>
    class FocusSmoke
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr window,int msg,IntPtr key,IntPtr flags);

        /// <summary>
        /// Posts a printable letter/digit as WM_CHAR so tests do not depend on
        /// the active Windows keyboard layout, and posts key down/up pairs for
        /// navigation/Enter/Escape keys.
        /// </summary>
        static void SendToTestBox(TextBox box,Keys key)
        {
            if(key>=Keys.A && key<=Keys.Z){
                char ch=(char)('a'+(key-Keys.A));
                PostMessage(box.Handle,0x102,(IntPtr)ch,(IntPtr)1);
            }else if(key>=Keys.D0 && key<=Keys.D9){
                char ch=(char)('0'+(key-Keys.D0));
                PostMessage(box.Handle,0x102,(IntPtr)ch,(IntPtr)1);
            }else{
                PostMessage(box.Handle,0x100,(IntPtr)key,(IntPtr)1);
                PostMessage(box.Handle,0x101,(IntPtr)key,(IntPtr)1);
            }
            Application.DoEvents();
        }

        /// <summary>Minimal canvas stand-in that can simulate a click-away.</summary>
        sealed class TestCanvas : Control
        {
            public void ClickOutside()
            {
                Focus();
                OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,5,5,0));
                OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,5,5,0));
            }
        }

        static object Field(object o,string name)=>o.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(o);

        [STAThread] static void Main()
        {
            Preferences.Current=new Preferences{Design=UiStyle.DesignMinimal,Accent=UiStyle.AccentFollowGrasshopper,PopupMotionMs=0,ShowRail=true,RailFloating=false};
            var data=new List<Entry>{
                new Entry{Id=Guid.NewGuid(),Name="Curve",Nick="Crv",Category="Params"},
                new Entry{Id=Guid.NewGuid(),Name="Curve Length",Nick="Len",Category="Curve"},
                new Entry{Id=Guid.NewGuid(),Name="Circle",Nick="Cir",Category="Curve"}
            };
            using(var host=new Form{Opacity=0,ShowInTaskbar=false})
            using(var editor=new Form{Opacity=0,ShowInTaskbar=false,ClientSize=new Size(850,600)}){
                var canvas=new TestCanvas{Dock=DockStyle.Fill};
                editor.Controls.Add(canvas);
                int picked=0;Entry chosen=null;
                Action<Entry> pick=e=>{chosen=e;picked++;};
                var p=new Palette(data,"Curve",false,pick);
                canvas.Controls.Add(p);
                host.Show();editor.Show(host);Application.DoEvents();
                var query=p.Controls.OfType<TextBox>().Single();

                // First key recovery: the canvas may steal focus right after Open,
                // so a typed character arriving at the canvas must be routed to
                // the search box without loss. Send WM_CHAR directly so the test
                // is independent of the active Windows keyboard layout.
                p.Open(canvas,new Point(25,25));
                canvas.Focus();
                var first=Message.Create(canvas.Handle,0x102,(IntPtr)'c',(IntPtr)1);
                if(!p.PreFilterMessage(ref first))throw new Exception("Canvas key not recovered");
                Application.DoEvents();
                if(!query.Focused || !query.Text.Equals("c",StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Lost first key during popup: "+query.Text);
                query.Text="";Application.DoEvents();

                // Rapid typed text, Down and Enter must pick the second match exactly once.
                foreach(var key in new[]{Keys.C,Keys.U,Keys.R,Keys.Down,Keys.Enter})SendToTestBox(query,key);
                for(int i=0;i<3;i++)Application.DoEvents();
                if(picked!=1 || chosen==null || chosen.Name!="Curve Length" || p.Visible)
                    throw new Exception("Rapid typing/arrow/Enter failed: picked="+picked+" chosen="+chosen);
                Console.WriteLine("First-key recovery and rapid typing + Down + Enter passed");

                // Escape closes without choosing.
                picked=0;chosen=null;
                p.Open(canvas,new Point(25,25));Application.DoEvents();
                SendToTestBox(query,Keys.Escape);
                if(p.Visible)throw new Exception("Escape did not dismiss");
                Console.WriteLine("Escape dismissal passed");

                // Prediction ordering, paging keys and auto-scrolling across 160 rows.
                var many=Enumerable.Range(0,160).Select(i=>new Entry{Id=Guid.NewGuid(),Name="Row "+i,Nick="Row",Category="Test"}).ToList();
                p.Prepare(many,"Point",false,pick,new[]{many[150],many[119]});
                p.Open(canvas,new Point(25,25));Application.DoEvents();
                var matches=(System.Collections.IList)Field(p,"matches");
                if(matches.Count!=160 || matches[0]!=many[150] || matches[1]!=many[119])throw new Exception("Prediction order");
                foreach(var key in new[]{Keys.Down,Keys.PageDown,Keys.End,Keys.Home})SendToTestBox(query,key);
                if((int)Field(p,"selected")!=0)throw new Exception("Home navigation failed");
                for(int i=0;i<159;i++){
                    PostMessage(query.Handle,0x100,(IntPtr)Keys.Down,(IntPtr)1);
                    PostMessage(query.Handle,0x101,(IntPtr)Keys.Down,(IntPtr)1);
                }
                for(int i=0;i<50;i++){Application.DoEvents();System.Threading.Thread.Sleep(2);}
                int selected=(int)Field(p,"selected"),scroll=(int)Field(p,"scroll");
                // Minimal shows 9 rows from y=43, so the last row starts at scroll 151.
                if(selected!=159 || scroll!=151)throw new Exception("Navigation end failed sel="+selected+" scroll="+scroll);
                p.Dismiss();
                Console.WriteLine("Prediction order, paging and 159-step auto-scroll passed");

                // Typing during catalog loading is retained, and Enter pressed early
                // is honoured once after Prepare supplies the real results.
                p.Prepare(new List<Entry>(),"Integer",true,null);
                p.BeginLoading();p.Open(canvas,new Point(25,25));
                query.Text="//99";SendToTestBox(query,Keys.Enter);
                if(!p.Visible || picked!=0)throw new Exception("Premature pick while loading");
                var recipe=new List<Entry>{QuickCreate.Parse("//99").Row()};
                p.Prepare(recipe,"Integer",true,pick);
                Application.DoEvents();
                if(picked!=1 || query.Text!="//99" || p.Visible)throw new Exception("Loading query/Enter handling failed");
                Console.WriteLine("Typing and Enter during catalog loading passed");

                // Group aliases dispatch a whole group as one entry.
                var group=new Collection{Name="Three components",Alias="demo"};
                for(int i=0;i<3;i++)group.Members.Add(Guid.NewGuid());
                Preferences.Current.Groups.Add(group);
                picked=0;chosen=null;
                p.Prepare(data,null,false,pick);p.Open(canvas,new Point(25,25));
                query.Text="@demo";Application.DoEvents();
                SendToTestBox(query,Keys.Enter);
                if(picked!=1 || chosen==null || chosen.Group!=group)throw new Exception("Group dispatch failed");
                Console.WriteLine("Group alias dispatch passed");

                // All three designs keep the bottom search focused with exact GH2 geometry.
                foreach(int design in new[]{UiStyle.DesignGrasshopper,UiStyle.DesignMinimal,UiStyle.DesignSoft}){
                    Preferences.Current.Design=design;
                    p.Prepare(data,"Curve",false,pick);
                    // Left rail: default Sticking is a docked strip sharing the list card width.
                    int rail=design==0?32:design==2?42:34;
                    int width=(design==0?254:280)+rail,height=design==0?326:372;
                    if(p.Width!=width || p.Height!=height)throw new Exception("Size mismatch design "+design+" "+p.Size);
                    p.Open(canvas,new Point(25,25));Application.DoEvents();
                    if(!query.Focused)throw new Exception("Search field not focused in design "+design);
                    SendToTestBox(query,Keys.Escape);
                    if(p.Visible)throw new Exception("Escape failed in design "+design);
                }
                p.Dispose();
                editor.Close();
            }
            Console.WriteLine("GH1 popup focus, loading, group and design checks passed");
        }
    }
}
