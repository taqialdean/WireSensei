// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;
using System.Linq;
namespace WireSensei {
 class Smoke {
  [STAThread] static void Main(){
   var data=Enumerable.Range(0,20000).Select(i=>new Entry{Name="Test "+i,Nick="T",Category="Test"}).ToList();
   Preferences.Current=new Preferences();
   data[0].Id=Guid.NewGuid();
   var g=new Collection{Name="Favorites",Alias="fav"};
   g.Members.Add(data[0].Id);
   Preferences.Current.Groups.Add(g);
   for(int i=0;i<3;i++){
    var watch=Stopwatch.StartNew();
    using(var p=new Palette(data,"Curve",false,x=>{})){
     var lb=p.Controls.OfType<ListBox>().Single();
     var query=p.Controls.OfType<TextBox>().Single();
     var handle=lb.Handle;
     Console.WriteLine("Hidden palette + list handle {0} ms, rows {1}",watch.ElapsedMilliseconds,lb.Items.Count);
     if(lb.Items.Count!=12) throw new Exception();
     lb.SelectedIndex=10;
     if(lb.Items.Count!=24) throw new Exception("Scroll "+lb.Items.Count);
     query.Text="Test 19999";
     if(lb.Items.Count!=1 || lb.SelectedItem!=data.Last()) throw new Exception("Search");
     query.Text="";
     if(lb.Items.Count!=12) throw new Exception("Reset");
     foreach(var pair in new[]{"Mesh @me","Surface @sf","Text @tx","Curve @cr","List @li"}){
        var parts=pair.Split(' ');
        p.Prepare(data,parts[0],false,x=>{});
        if(!p.Controls.OfType<Button>().Any(b=>((string)b.Tag).Contains(parts[1])))throw new Exception("Missing context "+pair);
        if(parts[0]!="Curve" && p.Controls.OfType<Button>().Any(b=>((string)b.Tag).Contains("@cr")))throw new Exception("Pinned Curve");
     }
     query.Text="@gr";
     if(lb.Items.Count!=1 || ((Entry)lb.SelectedItem).Group!=g) throw new Exception("Group list");
     query.Text="@fav";
     if(lb.Items.Count!=2 || ((Entry)lb.SelectedItem).Group!=g || lb.Items[1]!=data[0]) throw new Exception("Members");
     for(int layout=0;layout<3;layout++)
     for(int t=0;t<=7;t++){
        Preferences.Current.Layout=layout;
        Preferences.Current.Theme=t;
        if(p.Controls.OfType<Button>().Count()!=5 || p.Controls.OfType<Button>().Any(b=>b.Text.Contains("@")))throw new Exception("Filters");
        p.Prepare(data,"Curve",false,x=>{});
        if(query.Text!="" || lb.Items.Count!=12 || p.BackColor!=Theme.Active.Paper) throw new Exception("Reuse");
     }
     if(i==0){
        foreach(Control c in p.Controls){var h=c.Handle;}
        lb.SelectedIndex=10;
        lb.SelectedIndex=15;
        p.Prepare(data,"Curve",false,x=>{});
        if(lb.TopIndex!=0 || lb.SelectedIndex!=0) throw new Exception("Stale selection");
        using(var frame=new System.Drawing.Bitmap(p.Width,p.Height)){
            var times=new List<double>();
            for(int n=0;n<51;n++){
                watch.Restart();
                p.Prepare(data,"Curve",false,x=>{});
                p.DrawToBitmap(frame,p.ClientRectangle);
                foreach(Control c in p.Controls)c.DrawToBitmap(frame,c.Bounds);
                if(n>0)times.Add(watch.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            Console.WriteLine("20k entries, repeated prepare + offscreen paint: median {0:F2} ms, p95 {1:F2} ms",times[24],times[47]);
        }
     }
     if(i==0 && Environment.GetEnvironmentVariable("WS_PREVIEW")!=null){
        using(var bmp=new System.Drawing.Bitmap(p.Width,p.Height)){
            p.DrawToBitmap(bmp,p.ClientRectangle);
            foreach(Control c in p.Controls){
                var h=c.Handle;
                c.DrawToBitmap(bmp,c.Bounds);
            }
            bmp.Save(Environment.GetEnvironmentVariable("WS_PREVIEW"));
        }
     }
    }
   }
  }
 }
}
