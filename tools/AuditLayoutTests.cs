using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using BIM.Tools.Health;

internal static class AuditLayoutTests
{
    [STAThread]private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve+=delegate(object sender,ResolveEventArgs e){string name=new AssemblyName(e.Name).Name+".dll";string file=Path.Combine(args[0],name);if(!File.Exists(file))file=Path.Combine(args[1],name);return File.Exists(file)?Assembly.LoadFrom(file):null;};
        try{return Run(args[2]);}catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    [MethodImpl(MethodImplOptions.NoInlining)]private static int Run(string output)
    {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Directory.CreateDirectory(output);
        using(FederationAuditForm form=new FederationAuditForm(null,new AuditStore(Path.Combine(output,"unused"))))
        {
            form.Opacity=0;form.ShowInTaskbar=false;form.Show();Application.DoEvents();
            foreach(Size size in new[]{new Size(1100,760),new Size(850,580),new Size(760,540)})
            {
                form.ClientSize=size;for(int i=0;i<3;i++){form.PerformLayout();Application.DoEvents();}
                Console.WriteLine("VIEW "+size+" DPI="+form.DeviceDpi+" font="+form.Font.Height);
                Label title=All(form).OfType<Label>().Single(label=>label.Text=="FEDERATION AUDIT");
                Label model=title.Parent.Controls.OfType<Label>().Single(label=>label!=title);
                if(title.Left!=model.Left||title.TextAlign!=ContentAlignment.MiddleLeft||model.TextAlign!=ContentAlignment.MiddleLeft||title.Height<title.Font.Height||model.Height<model.Font.Height)
                    throw new Exception("Header alignment or clipping at "+size);
                foreach(FlowLayoutPanel panel in All(form).OfType<FlowLayoutPanel>())
                {
                    Console.WriteLine("FLOW "+panel.Bounds+" Client="+panel.ClientSize+" pref="+panel.PreferredSize);
                    foreach(Control control in panel.Controls)Console.WriteLine(control.Text+" "+control.Bounds+" pref="+control.PreferredSize+" margin="+control.Margin+" clip="+(control.Bottom>panel.ClientSize.Height));
                    if(panel.Controls.Cast<Control>().Any(c=>c.Bottom>panel.ClientSize.Height))throw new Exception("Clipped action control at "+size);
                }
                using(Bitmap image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(Point.Empty,form.Size));image.Save(Path.Combine(output,"layout-"+size.Width+".png"));}
            }
            form.Close();
        }
        foreach(float points in new[]{9F,11.25F,13.5F,18F})
        using(FederationAuditForm form=new FederationAuditForm(null,new AuditStore(Path.Combine(output,"unused"))))
        {
            form.Font=new Font("Segoe UI",points);form.Opacity=0;form.ShowInTaskbar=false;form.Show();
            form.ClientSize=new Size(1100,800);
            for(int i=0;i<5;i++){form.PerformLayout();Application.DoEvents();}
            Button mapping=All(form).OfType<Button>().Single(b=>b.Text=="Review mapping…");
            if(mapping.Height< TextRenderer.MeasureText(mapping.Text,mapping.Font).Height+mapping.Padding.Vertical+4)throw new Exception("Mapping caption clipped at font "+points);
            foreach(FlowLayoutPanel panel in All(form).OfType<FlowLayoutPanel>())
                if(panel.Controls.Cast<Control>().Any(c=>c.Bottom>panel.ClientSize.Height))throw new Exception("Toolbar clipped at font "+points);
            using(Bitmap bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));bitmap.Save(Path.Combine(output,"font-"+points+".png"));}
            Console.WriteLine("PASS font scaling "+points+"pt; mapping height="+mapping.Height);
            form.Close();
        }
        AuditStore store=new AuditStore(Path.Combine(output,"registered"));
        AuditBaseline first=new AuditBaseline{Name="Arbitrary registered view A",Snapshot=new AuditSnapshot{DocumentPath="C:/Views/A.nwf"}},second=new AuditBaseline{Name="Another registered view B",Snapshot=new AuditSnapshot{DocumentPath="C:/Views/B.nwf"}};
        first.Snapshot.Files.Add(new AuditFile{Name="STRUCTURE.rvt"});second.Snapshot.Files.Add(new AuditFile{Name="SERVICES.rvt"});
        store.SetAutomatic(first,true);store.Save(second);
        using(AuditWatchedViewsForm manager=new AuditWatchedViewsForm(store))
        {
            manager.Opacity=0;manager.Show();Application.DoEvents();
            foreach(Size size in new[]{new Size(800,450),new Size(640,360)})
            {
                manager.ClientSize=size;manager.PerformLayout();Application.DoEvents();
                DataGridView grid=All(manager).OfType<DataGridView>().Single();
                if(grid.Rows.Count!=2||grid.Height<100)throw new Exception("Registered view table is not usable");
                foreach(Button button in All(manager).OfType<Button>())
                {Point p=manager.PointToClient(button.PointToScreen(Point.Empty));if(p.X<0||p.Y<0||p.X+button.Width>size.Width||p.Y+button.Height>size.Height)throw new Exception("Watched view action is outside viewport");}
                using(Bitmap image=new Bitmap(manager.Width,manager.Height)){manager.DrawToBitmap(image,new Rectangle(Point.Empty,manager.Size));image.Save(Path.Combine(output,"watched-views-"+size.Width+".png"));}
            }
            DataGridView table=All(manager).OfType<DataGridView>().Single();
            foreach(DataGridViewRow row in table.Rows)row.Cells[0].Value=((AuditBaseline)row.Tag).Id==second.Id;
            manager.ApplyChanges();
            if(store.EnabledFor(first.Snapshot.DocumentPath)!=null||store.EnabledFor(second.Snapshot.DocumentPath).Id!=second.Id||store.Load(new System.Collections.Generic.List<string>()).Any(b=>b.Snapshot.Files.Count!=1))throw new Exception("Watched view checkbox changes were not saved correctly");
            Console.WriteLine("PASS Watched views UI toggles arbitrary views independently and retains their model lists");
            manager.Close();
        }
        using(AuditCompareListsForm compare=new AuditCompareListsForm(store,first.Snapshot.DocumentPath))
        {
            compare.Opacity=0;compare.ShowInTaskbar=false;compare.Show();Application.DoEvents();
            foreach(Size size in new[]{new Size(1060,720),new Size(760,540)})
            {
                compare.ClientSize=size;for(int i=0;i<4;i++){compare.PerformLayout();Application.DoEvents();}
                DataGridView grid=All(compare).OfType<DataGridView>().Single();
                if(grid.Rows.Count!=2||grid.Height<80)throw new Exception("Comparison table is not usable at "+size);
                foreach(Button button in All(compare).OfType<Button>()){Point p=compare.PointToClient(button.PointToScreen(Point.Empty));if(p.Y+button.Height>compare.ClientSize.Height)throw new Exception("Comparison action outside viewport");}
                using(Bitmap bitmap=new Bitmap(compare.Width,compare.Height)){compare.DrawToBitmap(bitmap,new Rectangle(Point.Empty,compare.Size));bitmap.Save(Path.Combine(output,"compare-"+size.Width+".png"));}
            }
            foreach(float points in new[]{11.25F,13.5F,18F})
            {
                compare.Font=new Font("Segoe UI",points);compare.ClientSize=new Size(1200,900);for(int i=0;i<5;i++){compare.PerformLayout();Application.DoEvents();}
                DataGridView grid=All(compare).OfType<DataGridView>().Single();if(grid.Height<80)throw new Exception("Large-font comparison grid is unusable");
                foreach(Button button in All(compare).OfType<Button>())if(button.Height<TextRenderer.MeasureText(button.Text,button.Font).Height+4)throw new Exception("Large-font comparison button clipped");
                using(Bitmap bitmap=new Bitmap(compare.Width,compare.Height)){compare.DrawToBitmap(bitmap,new Rectangle(Point.Empty,compare.Size));bitmap.Save(Path.Combine(output,"compare-font-"+points+".png"));}
            }
            BindingFlags fields=BindingFlags.NonPublic|BindingFlags.Instance;
            ComboBox filter=(ComboBox)typeof(AuditCompareListsForm).GetField("_filter",fields).GetValue(compare);
            filter.SelectedIndex=2;if(All(compare).OfType<DataGridView>().Single().Rows.Count!=1)throw new Exception("Only A filter failed");
            filter.SelectedIndex=3;if(All(compare).OfType<DataGridView>().Single().Rows.Count!=1)throw new Exception("Only B filter failed");
            filter.SelectedIndex=0;TextBox search=(TextBox)typeof(AuditCompareListsForm).GetField("_search",fields).GetValue(compare);search.Text="STRUCTURE";
            if(All(compare).OfType<DataGridView>().Single().Rows.Count!=1)throw new Exception("Comparison search failed");search.Clear();
            ComboBox a=(ComboBox)typeof(AuditCompareListsForm).GetField("_a",fields).GetValue(compare),b=(ComboBox)typeof(AuditCompareListsForm).GetField("_b",fields).GetValue(compare);b.SelectedIndex=a.SelectedIndex;
            Button export=(Button)typeof(AuditCompareListsForm).GetField("_export",fields).GetValue(compare);
            if(export.Enabled||All(compare).OfType<DataGridView>().Single().Rows.Count!=0)throw new Exception("Stale comparison results not cleared");
            Console.WriteLine("PASS Compare Lists UI: two lists, small window, filters, search and same-list reset");compare.Close();
        }
        AccRecoveryResult found=new AccRecoveryResult{SavedView="OLD VIEW",Diagnosis="Same file, new published view."};
        found.Candidates.Add(new AccRecoveryCandidate{Name="GEN-STRUCTURE.rvt",View="CURRENT VIEW",SameIdentity=true,Version=8,Reason="Published view changed"});
        found.Candidates.Add(new AccRecoveryCandidate{Name="GEN-STRUCTURE.nwc",View="OTHER VIEW",HasTransform=true});
        int reloads=0;
        using(AccRecoveryForm recovery=new AccRecoveryForm(new AuditFile{Name="GEN-STRUCTURE.rvt"},delegate(AccRecoveryCandidate choice,bool remember){if(choice!=found.Candidates[0]||!remember)throw new Exception("Wrong recovery selection");reloads++;},delegate{return System.Threading.Tasks.Task.FromResult(found);}))
        {
            recovery.Opacity=0;recovery.ShowInTaskbar=false;recovery.Show();Application.DoEvents();
            foreach(Size size in new[]{new Size(850,570),new Size(700,500)})
            {
                recovery.ClientSize=size;for(int i=0;i<4;i++){recovery.PerformLayout();Application.DoEvents();}
                DataGridView table=All(recovery).OfType<DataGridView>().Single();if(table.Rows.Count!=2||table.Height<80)throw new Exception("Recovery candidates not usable");
                foreach(Button button in All(recovery).OfType<Button>()){Point p=recovery.PointToClient(button.PointToScreen(Point.Empty));if(!recovery.ClientRectangle.Contains(new Rectangle(p,button.Size)))throw new Exception("Recovery action outside viewport");}
                using(Bitmap bitmap=new Bitmap(recovery.Width,recovery.Height)){recovery.DrawToBitmap(bitmap,new Rectangle(Point.Empty,recovery.Size));bitmap.Save(Path.Combine(output,"recovery-"+size.Width+".png"));}
            }
            DataGridView grid=All(recovery).OfType<DataGridView>().Single();Button load=All(recovery).OfType<Button>().Single(b=>b.Text=="Reload selected model");grid.CurrentCell=grid.Rows[1].Cells[0];if(load.Enabled)throw new Exception("Unverified placement transform was allowed");grid.CurrentCell=grid.Rows[0].Cells[0];if(!load.Enabled)throw new Exception("Reload did not re-enable for a valid selection");load.PerformClick();if(reloads!=1)throw new Exception("Recovery callback did not run once");
        }
        Console.WriteLine("PASS Recovery UI: modeless candidates, small window, transform guard and confirmed reload intent");
        return 0;
    }
    private static System.Collections.Generic.IEnumerable<Control> All(Control root){foreach(Control child in root.Controls){yield return child;foreach(Control nested in All(child))yield return nested;}}
}
