using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using BIM.Tools.Health;

[Plugin("BIM.AccRecoveryFlowProbe","BIMT")]
[AddInPlugin(AddInLocation.None)]
public sealed class AccRecoveryFlowProbe:AddInPlugin
{
    public override int Execute(params string[] args)
    {
        string report=args[0],folder=Path.GetDirectoryName(report);Document doc=Autodesk.Navisworks.Api.Application.ActiveDocument;int before=doc.Models.Count;
        try
        {
            if(!doc.FileName.StartsWith("nwacc:",StringComparison.OrdinalIgnoreCase))throw new Exception("The live lookup probe requires a read-only ACC coordination view");
            string source=File.ReadAllText(Path.Combine(folder,"source.txt"));AuditFile expected=new AuditFile{Source=source,Name=AuditNames.FileName(source)};
            AuditStore store=new AuditStore(Path.Combine(folder,"workflow-"+Guid.NewGuid().ToString("N")));
            var baseline=new AuditBaseline{Name="Recovery workflow test",Snapshot=new AuditSnapshot{DocumentPath=doc.FileName}};
            baseline.Snapshot.Files.Add(expected);
            store.Save(baseline);
            int candidateCount;
            using(FederationAuditForm form=new FederationAuditForm(doc,store))
            {
                form.Opacity=0;form.ShowInTaskbar=false;form.Show();
                System.Windows.Forms.Application.DoEvents();
                if(All(form).OfType<Button>().Any(b=>b.Text=="CANCEL CHECK"))form.CheckNow();
                form.Receive(baseline,new AuditSnapshot{DocumentPath=doc.FileName});
                DataGridView files=All(form).OfType<DataGridView>().Single();
                DataGridViewRow missing=files.Rows.Cast<DataGridViewRow>().SingleOrDefault(r=>r.Tag is AuditRow&&((AuditRow)r.Tag).Status==AuditStatus.Missing);
                if(missing==null)throw new Exception("The live UI fixture did not show a Missing row; rows="+files.Rows.Count);
                files.CurrentCell=missing.Cells[0];
                foreach(Size size in new[]{new Size(1100,760),new Size(850,580),new Size(760,540),new Size(1100,760)})
                {
                    form.ClientSize=size;for(int i=0;i<4;i++){form.PerformLayout();System.Windows.Forms.Application.DoEvents();}
                    Label title=All(form).OfType<Label>().Single(c=>c.Text=="FEDERATION AUDIT");
                    Label current=(Label)typeof(FederationAuditForm).GetField("_viewInfo",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);
                    using(Bitmap image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(Point.Empty,form.Size));image.Save(Path.Combine(folder,"native-header-"+size.Width+".png"));}
                    if(title.Left!=current.Left||title.TextAlign!=ContentAlignment.MiddleLeft||current.TextAlign!=ContentAlignment.MiddleLeft||title.Height<title.Font.Height||current.Height<current.Font.Height)throw new Exception("Native header metrics: title="+title.TextAlign+" "+title.Height+"/"+title.Font.Height+";current="+current.TextAlign+" "+current.Height+"/"+current.Font.Height);
                    var filters=All(form).OfType<FlowLayoutPanel>().Single(panel=>panel.Name=="ModelFilters");
                    foreach(Control filter in filters.Controls)
                    {
                        Point origin=form.PointToClient(filter.PointToScreen(Point.Empty));
                        if(!filters.ClientRectangle.Contains(filter.Bounds)||!form.ClientRectangle.Contains(new Rectangle(origin,filter.Size)))
                            throw new Exception("Filter clipped at "+size.Width+"×"+size.Height+" (DPI "+form.DeviceDpi+"): "+filter.GetType().Name+" "+filter.Bounds+" vs "+filters.ClientSize);
                    }
                    var search=filters.Controls.OfType<TextBox>().Single();
                    search.Text="no-matching-fixture";
                    if(files.Rows.Count!=0)throw new Exception("Search stopped working after resize");
                    search.Clear();
                    if(files.Rows.Count!=1)throw new Exception("Clearing search did not restore the result");
                    files.CurrentCell=files.Rows[0].Cells[0];
                }
                Button reload=All(form).OfType<Button>().Single(b=>b.Text=="Reload from ACC…");
                if(!reload.Enabled)throw new Exception("Missing row did not enable the recovery button");
                reload.PerformClick();
                AccRecoveryForm recovery=(AccRecoveryForm)typeof(FederationAuditForm).GetField("_recovery",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);
                if(recovery==null)throw new Exception("The recovery button did not open the dialog");
                recovery.Opacity=0;
                DataGridView table=All(recovery).OfType<DataGridView>().Single();
                WaitFor(()=>table.Rows.Count>0,"The recovery dialog did not return live candidates");
                var chosen=table.Rows.Cast<DataGridViewRow>().Select(r=>r.Tag as AccRecoveryCandidate).FirstOrDefault(c=>c!=null&&c.SameIdentity&&!c.HasTransform);
                if(chosen==null)throw new Exception("The live list did not contain the original ACC file with supported placement");
                File.WriteAllText(Path.Combine(folder,"candidate.txt"),chosen.Source);
                candidateCount=table.Rows.Count;
                recovery.ClientSize=new Size(700,500);for(int i=0;i<4;i++){recovery.PerformLayout();System.Windows.Forms.Application.DoEvents();}
                if(table.Height<60)throw new Exception("Native recovery table is unusable");
                foreach(Button button in All(recovery).OfType<Button>()){Point point=recovery.PointToClient(button.PointToScreen(Point.Empty));if(!recovery.ClientRectangle.Contains(new Rectangle(point,button.Size)))throw new Exception("Native recovery button is outside the viewport");}
                using(Bitmap image=new Bitmap(recovery.Width,recovery.Height)){recovery.DrawToBitmap(image,new Rectangle(Point.Empty,recovery.Size));image.Save(Path.Combine(folder,"native-recovery.png"));}
                All(recovery).OfType<Button>().Single(b=>b.Text=="Close").PerformClick();
                if(!recovery.IsDisposed)throw new Exception("The recovery dialog did not close");
                form.Close();
            }
            Task<AccRecoveryResult> legacy=AccRecovery.FindAsync(new AuditFile{Name=expected.Name,Source="https://cdn.derivative.autodesk.com/legacy.svf"},source);
            WaitFor(()=>legacy.IsCompleted,"Legacy lookup timed out");
            AccRecoveryResult fallback=legacy.GetAwaiter().GetResult();
            if(!fallback.Candidates.Any(c=>AuditNames.Same(c.Name,expected.Name))||fallback.Candidates.Any(c=>c.SameIdentity))throw new Exception("Legacy lookup did not return unverified filename candidates");
            if(doc.Models.Count!=before)throw new Exception("Read-only lookup/UI test changed loaded models");
            File.WriteAllText(report,"PASS Missing row opens the ACC dialog and live lookup returns the original identity\r\nPASS legacy source lookup returns unverified filename matches\r\nPASS native header is left aligned and vertically visible\r\nPASS controls remain visible and search works when shrinking and restoring the window\r\nPASS native recovery layout and close behavior\r\nPASS model count unchanged: "+before+"\r\nCandidates="+candidateCount);return 0;
        }
        catch(Exception error){File.WriteAllText(report,"FAIL "+error.GetType().FullName+": "+error.Message);return 1;}
    }
    private static void WaitFor(Func<bool> condition,string failure)
    {
        Stopwatch watch=Stopwatch.StartNew();
        while(!condition()&&watch.ElapsedMilliseconds<70000){System.Windows.Forms.Application.DoEvents();Thread.Sleep(20);}
        if(!condition())throw new Exception(failure);
    }
    private static System.Collections.Generic.IEnumerable<Control> All(Control parent){foreach(Control control in parent.Controls){yield return control;foreach(Control child in All(control))yield return child;}}
}
