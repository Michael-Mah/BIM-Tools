using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using BIM.Tools.Health;
using BIM.Tools.Models;
[Plugin("BIM.AccRecoveryLoadProbe","BIMT")]
[AddInPlugin(AddInLocation.None)]
public sealed class AccRecoveryLoadProbe:AddInPlugin
{
    public override int Execute(params string[] args)
    {
        try
        {
            Document doc=Autodesk.Navisworks.Api.Application.ActiveDocument;
            if(!AuditNames.SameDocument(doc.FileName,args[2]))throw new Exception("The owned instance did not open the expected test federation");
            string candidate=File.ReadAllText(args[0]),original=File.ReadAllText(Path.Combine(Path.GetDirectoryName(args[0]),"source.txt"));
            AuditFile expected=new AuditFile{Name=AuditNames.FileName(original),Source=original};
            if(!AccRecovery.IsSource(candidate))throw new Exception("Invalid fixture source");
            string staging=Path.Combine(Path.GetDirectoryName(args[1]),"load-fixture-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            int modelCount=doc.Models.Count;
            if(modelCount==0)throw new Exception("The isolated test federation has no models");
            AuditSnapshot initial=new AuditSnapshot();foreach(SharingProgress progress in new AuditDiscovery().Read(doc,initial)){}
            var existing=initial.Files.First(f=>f.Assembly);
            AuditBaseline baseline=new AuditBaseline{Name="Recovery test",Snapshot=initial.Copy()};
            baseline.Snapshot.Files.Add(expected);
            AuditStore store=new AuditStore(Path.Combine(staging,"baselines"));
            store.Save(baseline);
            BindingFlags members=BindingFlags.NonPublic|BindingFlags.Instance;
            using(FederationAuditForm form=new FederationAuditForm(doc,store))
            {
                form.Opacity=0;form.ShowInTaskbar=false;form.Show();
                var grid=(DataGridView)typeof(FederationAuditForm).GetField("_grid",members).GetValue(form);
                var reload=(Button)typeof(FederationAuditForm).GetField("_reload",members).GetValue(form);
                var status=(Label)typeof(FederationAuditForm).GetField("_status",members).GetValue(form);
                WaitFor(()=>grid.Rows.Cast<DataGridViewRow>().Any(r=>r.Tag is AuditRow&&((AuditRow)r.Tag).Status==AuditStatus.Missing),"The fixture did not display the expected missing model");
                var row=grid.Rows.Cast<DataGridViewRow>().Single(r=>r.Tag is AuditRow&&((AuditRow)r.Tag).Status==AuditStatus.Missing);
                grid.CurrentCell=row.Cells[0];
                if(!reload.Enabled)throw new Exception("The selected Missing row did not enable Reload from ACC");
                var selected=new AccRecoveryCandidate{Name=expected.Name,View="Current published view",Source=candidate};
                typeof(FederationAuditForm).GetMethod("ReloadCandidate",members).Invoke(form,new object[]{selected,true,baseline.Id,baseline.SavedUtc,expected.Id,AuditNames.DocumentKey(doc.FileName)});
                WaitFor(()=>status.Text.StartsWith("Reloaded ",StringComparison.Ordinal),"The confirmed reload and subsequent check did not complete");
                if(doc.Models.Count!=modelCount+1)throw new Exception("The selected published view did not add exactly one model");
                var snapshot=(AuditSnapshot)typeof(FederationAuditForm).GetField("_snapshot",members).GetValue(form);
                var loaded=snapshot.Files.Single(f=>f.Assembly&&AccRecovery.SameSource(f.Source,candidate));
                var updated=store.Load(new List<string>()).Single();
                if(updated.Snapshot.Files.Count!=baseline.Snapshot.Files.Count||updated.Snapshot.Files.Single(f=>f.Id==expected.Id).Source!=loaded.Source||updated.Snapshot.Files.Single(f=>f.Id==existing.Id).Source!=existing.Source)
                    throw new Exception("The saved list did not update exactly the confirmed reference");
                if(AuditComparison.Compare(updated.Snapshot,snapshot).Any(r=>r.Status==AuditStatus.Missing))throw new Exception("Reloaded model remained missing after confirmed mapping");
                if(reload.Enabled||grid.Rows.Cast<DataGridViewRow>().Any(r=>r.Tag is AuditRow&&((AuditRow)r.Tag).Status==AuditStatus.Missing))throw new Exception("The UI still allows recovery of the loaded model");
                form.Close();
            }
            File.WriteAllText(args[1],"PASS confirmed recovery appends exactly one model to an isolated federation\r\nPASS automatic rescan recognizes the confirmed ACC source and clears Missing in the UI\r\nPASS the isolated saved list changes only the confirmed reference\r\nNo user federation or saved baseline was written");return 0;
        }
        catch(Exception error){File.WriteAllText(args[1],"FAIL "+error.GetType().FullName+": "+error.Message);return 1;}
    }
    private static void WaitFor(Func<bool> condition,string failure)
    {
        Stopwatch watch=Stopwatch.StartNew();
        while(!condition()&&watch.ElapsedMilliseconds<60000){System.Windows.Forms.Application.DoEvents();Thread.Sleep(20);}
        if(!condition())throw new Exception(failure);
    }
}
