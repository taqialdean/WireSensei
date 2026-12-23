// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;

namespace WireSensei {
    class FocusSmoke {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr window,int msg,IntPtr key,IntPtr flags);
        static void SendToTestBox(TextBox box,Keys key){
            // Exercise the palette's normal message filter and let Windows supply WM_CHAR.
            PostMessage(box.Handle,0x100,(IntPtr)key,(IntPtr)1);
            PostMessage(box.Handle,0x101,(IntPtr)key,(IntPtr)1);
            Application.DoEvents();
        }
        sealed class TestCanvas : Control {
            public void ClickOutside(){
                Focus();
                OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,5,5,0));
                OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,5,5,0));
            }
        }
        [STAThread] static void Main(){
            Preferences.Current=new Preferences();
            using(var host=new Form{Opacity=0,ShowInTaskbar=false})
            using(var editor=new Form{Opacity=0,ShowInTaskbar=false,ClientSize=new Size(850,600)}){
                var canvas=new TestCanvas{Dock=DockStyle.Fill};
                editor.KeyPreview=true;
                int leaked=0;
                editor.KeyDown+=(s,e)=>{Console.WriteLine("down "+e.KeyCode);leaked++;canvas.Focus();e.SuppressKeyPress=true;};
                editor.KeyPress+=(s,e)=>{Console.WriteLine("press "+(int)e.KeyChar);leaked++;e.Handled=true;};
                editor.KeyUp+=(s,e)=>{if(e.KeyCode!=Keys.Enter){Console.WriteLine("up "+e.KeyCode);leaked++;}};
                editor.Controls.Add(canvas);
                var data=new List<Entry>{new Entry{Name="Curve",Nick="Crv",Category="Params"}};
                data.Add(new Entry{Name="Curve Length",Nick="Len",Category="Curve"});
                int picked=0;
                var p=new Palette(data,"Curve",false,null);
                canvas.Controls.Add(p);
                canvas.MouseDown+=(s,e)=>{if(p.Visible)p.Dismiss();};
                host.Show(); editor.Show(host);
                Application.DoEvents();
                var query=p.Controls.OfType<TextBox>().Single();
                if(p.Controls.OfType<Button>().Any(b=>b.Text=="Pin" || b.Text=="Unpin") ||
                    !p.Controls.OfType<Button>().Any(b=>b.Text=="★" && (string)b.Tag=="@fv"))
                    throw new Exception("Unexpected favorites controls");
                p.Open(canvas,new Point(25,25));
                p.Controls.OfType<Button>().Single(b=>b.Text=="★").PerformClick();
                if(query.Text.Trim()!="@fv")throw new Exception("Favorites filter");
                p.Dismiss();
                int early=0;
                p.Prepare(new List<Entry>(),"Integer",true,null);
                p.BeginLoading();
                p.Open(canvas,new Point(25,25));
                query.Text="//99";
                SendToTestBox(query,Keys.Enter);
                if(!p.Visible || early!=0)throw new Exception("Premature pick");
                p.Prepare(data,"Integer",true,x=>{if(x.Recipe?.Code=="99")early++;});
                Application.DoEvents();
                if(early!=1 || p.Visible)throw new Exception("Lost startup Enter");
                Console.WriteLine("Startup text and Enter retained");
                for(int i=0;i<60;i++){
                    editor.ClientSize=new Size(850,i%2==0?325:600);
                    p.Prepare(data,"Curve",false,x=>picked++);
                    p.Open(canvas,new Point(820,280));
                    Application.DoEvents();
                    if(!p.Visible || !query.Focused || p.FindForm()!=editor ||
                        !canvas.ClientRectangle.Contains(p.Bounds)) throw new Exception("Open or focus failed cycle "+i+" visible="+p.Visible+" focus="+query.Focused+" bounds="+p.Bounds+" canvas="+canvas.ClientRectangle);
                    var list=p.Controls.OfType<ListBox>().Single();
                    SendToTestBox(query,Keys.C);
                    canvas.Focus();
                    Application.DoEvents();
                    if(!query.Focused) throw new Exception("Lost focus after first character");
                    SendToTestBox(query,Keys.U);
                    SendToTestBox(query,Keys.R);
                    if(!query.Text.Equals("cur",StringComparison.OrdinalIgnoreCase))throw new Exception("Typing broken "+query.Text);
                    SendToTestBox(query,Keys.Down);
                    if(list.SelectedIndex!=1)throw new Exception("Down");
                    SendToTestBox(query,Keys.Up);
                    SendToTestBox(query,Keys.Left);
                    if(list.SelectedIndex!=0 || query.SelectionStart!=2 || leaked!=0) throw new Exception("Keyboard leaked "+leaked+" cycle "+i);
                    SendToTestBox(query,Keys.Right);
                    if(query.SelectionStart!=3)throw new Exception("Right");
                    if(i%3==0) canvas.ClickOutside();
                    if(i%3==1) {
                        SendToTestBox(query,Keys.Enter);
                        if(picked!=1)throw new Exception("Enter");
                        picked=0;
                    }
                    if(i%3==2) {
                        var m=Message.Create(query.Handle,0x100,(IntPtr)Keys.Escape,IntPtr.Zero);
                        if(!query.PreProcessMessage(ref m)) throw new Exception("Escape not handled");
                    }
                    Application.DoEvents();
                    if(p.Visible || picked!=0 || host.WindowState!=FormWindowState.Normal ||
                        editor.WindowState!=FormWindowState.Normal || !editor.Visible || !host.Visible ||
                        Application.OpenForms.Count!=2) throw new Exception("Dismissal failed "+i);
                }
                Console.WriteLine("Passed 60 typing, focus recovery, arrow and dismissal cycles");
                var group=new Collection{Name="Three components",Alias="demo"};
                group.Members.AddRange(new[]{Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid()});
                Preferences.Current.Groups.Add(group);
                foreach(string token in new[]{"@gr","@demo","@start"}){
                    int count=0;
                    p.Prepare(data,token=="@start"?null:"Curve",false,x=>{
                        if(x.Group!=group || x.Group.Members.Count!=3)throw new Exception("Incomplete group");
                        count++;
                    });
                    p.Open(canvas,new Point(25,25));
                    query.Text=token=="@start"?"@demo":token;
                    SendToTestBox(query,Keys.Enter);
                    if(count!=1 || p.Visible)throw new Exception("Group did not dispatch exactly once");
                }
                Console.WriteLine("Group list and direct alias each dispatched one whole group");
                var pair=new List<Entry>{
                    new Entry{Id=new Guid("1e6b0dbb-29a6-4ede-938f-d1280d9e46fd"),Name="BB Closest Point CurveOnSurface",Nick="CP",Category="Bowerbird"},
                    new Entry{Id=new Guid("de62f1cd-5e5c-4372-b1bb-2494ed62d349"),Name="BB Construct CurveOnSurface",Nick="Construct",Category="Bowerbird"}
                };
                var saved=new Collection{Name="Both",Alias="both"};
                saved.Members.AddRange(pair.Select(x=>x.Id));
                Preferences.Current.Groups.Add(saved);
                var rows=p.Controls.OfType<ListBox>().Single();
                var click=typeof(Control).GetMethod("OnMouseClick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                foreach(string mode in new[]{"Curve",null})
                foreach(var target in pair)
                foreach(bool mouse in new[]{true,false}){
                    int count=0;
                    Entry chosen=null;
                    p.Prepare(pair,mode,false,x=>{chosen=x;count++;});
                    p.Open(canvas,new Point(25,25));
                    if(mouse){
                        // A stale selection must not override a click on another row.
                        int index=rows.Items.IndexOf(target);
                        rows.SelectedIndex=1-index;
                        var rect=rows.GetItemRectangle(index);
                        click.Invoke(rows,new object[]{new MouseEventArgs(MouseButtons.Left,1,5,rect.Top+3,0)});
                    }else{
                        query.Text=target.Name;
                        SendToTestBox(query,Keys.Enter);
                    }
                    Application.DoEvents();
                    if(count!=1 || chosen!=target || chosen.Group!=null || p.Visible)
                        throw new Exception("Unexpected dispatch for "+target.Name);
                }
                Console.WriteLine("Both Bowerbird rows dispatched singly by click and Enter in both modes with a saved pair");
                foreach(string mode in new[]{"Curve",null}){
                    int count=0;
                    Entry chosen=null;
                    p.Prepare(data,mode,false,x=>{chosen=x;count++;});
                    p.Open(canvas,new Point(25,25));
                    foreach(var key in new[]{Keys.L,Keys.E,Keys.N,Keys.Enter,Keys.Enter}){
                        PostMessage(query.Handle,0x100,(IntPtr)key,(IntPtr)1);
                        PostMessage(query.Handle,0x101,(IntPtr)key,(IntPtr)1);
                    }
                    Application.DoEvents();
                    if(count!=1 || chosen!=data[1] || p.Visible)throw new Exception("Rapid Enter selected "+chosen+" count="+count);
                }
                Console.WriteLine("Typed LEN + immediate repeated Enter selected Curve Length once in both modes");
                foreach(string mode in new[]{"Curve",null}){
                    Entry chosen=null;
                    p.Prepare(data,mode,false,x=>chosen=x);
                    p.Open(canvas,new Point(25,25));
                    foreach(var key in new[]{Keys.C,Keys.U,Keys.R,Keys.Down,Keys.Enter}){
                        PostMessage(query.Handle,0x100,(IntPtr)key,(IntPtr)1);
                        PostMessage(query.Handle,0x101,(IntPtr)key,(IntPtr)1);
                    }
                    Application.DoEvents();
                    if(chosen!=data[1])throw new Exception("Rapid Down + Enter selected "+chosen);
                }
                Console.WriteLine("Typed CUR + immediate Down + Enter selected Curve Length in both modes");
                var many=Enumerable.Range(0,160).Select(i=>new Entry{Id=Guid.NewGuid(),Name="Row "+i,Nick="Row",Category="Test"}).ToList();
                p.Prepare(many,"Point",false,null,new[]{many[150],many[119]});
                p.Open(canvas,new Point(25,25));
                Application.DoEvents();
                if(rows.Items[0]!=many[150] || rows.Items[1]!=many[119])throw new Exception("Prediction order");
                query.Text="Row 42";
                if(rows.Items.Count!=1 || rows.Items[0]!=many[42])throw new Exception("Search lost ordinary row");
                query.Clear();
                for(int i=0;i<159;i++)SendToTestBox(query,Keys.Down);
                if(rows.SelectedIndex!=159 || rows.Items.Cast<Entry>().Distinct().Count()!=160)
                    throw new Exception("Incomplete prediction list "+rows.SelectedIndex+" / "+rows.Items.Count);
                p.Dismiss();
                Console.WriteLine("Typed filtering and scrolling across 160 predicted results passed");
                p.Prepare(data,"Curve",false,x=>picked++);
                p.Open(canvas,new Point(10,10));
                var timer=new Timer{Interval=120};
                timer.Tick+=(s,e)=>{timer.Stop();};
                editor.BeginInvoke((Action)(()=>{
                    query.TextChanged+=(s,e)=>{if(query.Text.Length==3){PostMessage(query.Handle,0x100,(IntPtr)Keys.Down,(IntPtr)1);PostMessage(query.Handle,0x101,(IntPtr)Keys.Down,(IntPtr)1);}};
                    foreach(var k in new[]{Keys.C,Keys.U,Keys.R}){
                        PostMessage(query.Handle,0x100,(IntPtr)k,(IntPtr)1);
                        PostMessage(query.Handle,0x101,(IntPtr)k,(IntPtr)1);
                    }
                    timer.Start();
                }));
                string finalText="";
                int finalIndex=-1;
                timer.Tick+=(s,e)=>{finalText=query.Text;finalIndex=p.Controls.OfType<ListBox>().Single().SelectedIndex;Application.ExitThread();};
                Application.Run();
                timer.Dispose();
                if(!finalText.Equals("cur",StringComparison.OrdinalIgnoreCase) || finalIndex!=1)
                    throw new Exception("Queued input failed: "+finalText+" "+finalIndex);
                Console.WriteLine("Queued keystrokes passed");
            }
        }
    }
}





