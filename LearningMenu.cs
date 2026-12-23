// WireSensei by Taqieddin · https://github.com/taqialdean/WireSensei
// Copyright © Taqieddin. GNU GPL v3 only. See LICENSE and NOTICE for
// section 7 attribution terms and linking permission for Grasshopper 1 with Rhino 8 or 9.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using Grasshopper;

namespace WireSensei
{
    internal static class LearningMenu
    {
        static Preferences P=>Preferences.Current;
        internal static List<LearnedTip> Scores=P.Learned;
        static Task queue=Task.FromResult(0);
        static bool importing;
        static int files,uses;
        static string error;
        static event Action Updated;
        internal static void Start(){Commit(null);}
        internal static void Commit(LearningProfile delta,bool direct=false,bool reset=false,bool notify=false){
            var editor=Instances.DocumentEditor;
            var old=P.Learned.ToList();
            // Keep updates in order, even while a large import is being saved.
            queue=queue.ContinueWith(_=>{
                try{
                    var profile=LearningStore.Update(delta,direct,reset,old);
                    var next=profile.Scores();
                    editor.BeginInvoke((Action)(()=>{
                        error=null;Scores=next;files=profile.Documents.Count;uses=profile.Uses.Count;
                        Updated?.Invoke();
                        Startup.Active()?.Schedule();
                        if(reset){
                            P.Learned.Clear();
                            try{P.Save(Preferences.FileName);}catch(Exception ex){MessageBox.Show(ex.Message,"Legacy settings");}
                        }
                        if(notify)MessageBox.Show(editor,reset?"Learning history reset.":Summary(),"WireSensei");
                    }));
                }catch(Exception ex){
                    if(!editor.IsDisposed && editor.IsHandleCreated)editor.BeginInvoke((Action)(()=>{
                        error=ex.Message;
                        Updated?.Invoke();
                        if(notify)MessageBox.Show(editor,error,"Profile update failed");
                        else Rhino.RhinoApp.WriteLine("WireSensei learning: "+error);
                    }));
                }
            },TaskScheduler.Default);
        }
        static string Summary()=>$"{files} definitions · {uses} recorded wires · {Scores.Count(t=>t.Files>=2)} eligible directions";
        internal static Func<string> Inspector;
        internal static void Add(ToolStripMenuItem root){
            var menu=new ToolStripMenuItem("Learning");
            Fill(menu.DropDownItems);
            root.DropDownItems.Add(menu);
            root.DropDownItems.Add(new ToolStripMenuItem("Learn from files…",null,(s,e)=>Import(false)){Enabled=!importing});
        }
        internal static void Fill(ToolStripItemCollection items){
            items.Add(new ToolStripMenuItem("Statistical ranking",null,(s,e)=>{
                P.StatisticalRanking=!P.StatisticalRanking;
                try{P.Save(Preferences.FileName);}
                catch(Exception ex){P.StatisticalRanking=!P.StatisticalRanking;MessageBox.Show(ex.Message);}
            }){Checked=P.StatisticalRanking,ToolTipText="Use saved local statistics in suggestions. Turning this off keeps your profile. Recording is separate."});
            items.Add(new ToolStripMenuItem("Continuous learning",null,(s,e)=>{
                P.ContinuousLearning=!P.ContinuousLearning;
                if(!P.ContinuousLearning)Startup.Active()?.ForgetPending();
                try{P.Save(Preferences.FileName);}catch(Exception ex){P.ContinuousLearning=!P.ContinuousLearning;MessageBox.Show(ex.Message);}
            }){Checked=P.ContinuousLearning,ToolTipText="Remember new direct wires that remain connected for two seconds. Stored locally."});
            items.Add("Inspect last ranking…",null,(s,e)=>MessageBox.Show(Instances.DocumentEditor,
                Inspector?.Invoke()??"Open search from a component socket first.","WireSensei · Last unfiltered ranking"));
            items.Add("View statistics…",null,(s,e)=>Statistics());
            items.Add(new ToolStripMenuItem("Learn from files…",null,(s,e)=>Import(false)){Enabled=!importing});
            items.Add("Export profile…",null,(s,e)=>Export());
            items.Add(new ToolStripMenuItem("Import and merge profile…",null,(s,e)=>Import(true)){Enabled=!importing});
            items.Add(new ToolStripMenuItem("Reset learning history…",null,(s,e)=>{
                if(MessageBox.Show("Clear imported and recorded learning on this PC? This cannot be undone. Your groups and stars stay. Export first if you need a copy.",
                    "WireSensei",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                Startup.Active()?.ForgetPending();
                Commit(null,false,true,true);
            }){Enabled=!importing});
        }
        static void Statistics(){
            using(var f=new Form{Text="WireSensei   /   Learning statistics",Width=780,Height=510,
                StartPosition=FormStartPosition.CenterParent,MinimizeBox=false}){
                var listener=Startup.Active();
                string Name(Guid id)=>listener?.ComponentName(id)??id.ToString();
                var table=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true};
                table.Columns.Add("Component",215);table.Columns.Add("Drag from",105);
                table.Columns.Add("Suggested component",300);table.Columns.Add("Count",80);
                f.Controls.Add(table);
                var header=new Label{Dock=DockStyle.Top,Height=50};
                f.Controls.Add(header);
                var filter=new TextBox{Dock=DockStyle.Top,AccessibleName="Filter recorded connections"};
                f.Controls.Add(filter);
                header.SendToBack();
                void Reload(){
                    table.BeginUpdate();
                    try{
                        header.Text=error??(Summary()+"\nFilter by component below. Showing up to 1,000 matches. Recording "+(P.ContinuousLearning?"on":"off")+".");
                        table.Items.Clear();
                        var term=filter.Text.Trim();
                        foreach(var t in Scores.Where(t=>term.Length==0 ||
                            Name(t.Owner).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0 ||
                            Name(t.Target).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).Take(1000))
                            table.Items.Add(new ListViewItem(new[]{Name(t.Owner),
                            (t.Reverse?"Input ":"Output ")+(t.Port+1),Name(t.Target),t.Files.ToString()}));
                    }finally{table.EndUpdate();}
                }
                filter.TextChanged+=(s,e)=>Reload();
                Reload();Updated+=Reload;
                try{f.ShowDialog(Instances.DocumentEditor);}finally{Updated-=Reload;}
            }
        }
        static bool Reserved(string path){
            var p=Path.GetFullPath(path);
            return new[]{Preferences.FileName,Preferences.FileName+".bak",LearningStore.PathName}
                .Any(x=>string.Equals(x,p,StringComparison.OrdinalIgnoreCase));
        }
        static async void Export(){
            using(var picker=new SaveFileDialog{Filter="WireSensei learning profile|*.wslearn",FileName="WireSensei.wslearn",RestoreDirectory=true}){
                if(picker.ShowDialog(Instances.DocumentEditor)!=DialogResult.OK)return;
                try{
                    string path=picker.FileName;
                    if(Reserved(path) || !path.EndsWith(".wslearn",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a separate .wslearn file.");
                    var legacy=P.Learned;
                    await queue;
                    await Task.Run(()=>LearningStore.Update(null,false,false,legacy).Write(path));
                    MessageBox.Show("Profile exported. It contains document and socket identifiers. Keep it private.","WireSensei");
                }catch(Exception ex){MessageBox.Show(ex.Message,"Profile export failed");}
            }
        }
        static async void Import(bool profile){
            if(importing)return;
            var editor=Instances.DocumentEditor;
            using(var picker=new OpenFileDialog{Multiselect=!profile,RestoreDirectory=true,
                Title=profile?"Choose a trusted WireSensei profile":"Choose trusted definitions (32 MiB each maximum)",
                Filter=profile?"WireSensei profile|*.wslearn":"Grasshopper definitions|*.gh;*.ghx"}){
                if(picker.ShowDialog(editor)!=DialogResult.OK)return;
                importing=true;
                try{
                    var paths=picker.FileNames;
                    LearningProfile batch;
                    string summary;
                    if(profile){
                        batch=await Task.Run(()=>LearningProfile.Read(paths[0]));
                        summary=$"{batch.Documents.Count} definitions, {batch.Uses.Count} wires, {batch.Legacy.Count} legacy scores.\nMerge new records and newer document revisions?";
                    }else{
                        var data=await Task.Run(()=>Training.Read(paths));
                        batch=data.Batch;
                        summary=$"{data.Files} definitions, {data.Wires} direct wires.\n{data.Duplicates} duplicates and {data.Skipped} unreadable or oversized files skipped.\n";
                        if(data.Files==0){MessageBox.Show(editor,summary+"Nothing to import.");return;}
                        summary+="Add these definitions and replace votes for matching document IDs? Other definitions will stay.";
                        int empty=batch.Documents.Count(d=>d.Votes.Count==0);
                        if(empty>0)summary+=$"\n{empty} definitions have no recognized wires. They will clear any older file votes for those IDs.";
                    }
                    if(!editor.IsDisposed && MessageBox.Show(editor,summary,"WireSensei",MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question)==DialogResult.Yes)Commit(batch,!profile,false,true);
                }catch(Exception ex){MessageBox.Show(ex.Message,"Learning import failed");}
                finally{importing=false;}
            }
        }
    }
}
