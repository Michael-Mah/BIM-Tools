using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BIM.Tools.Health;

internal static class AuditTests
{
    private static int checks;
    private static void Check(bool value,string text){if(!value)throw new Exception(text);Console.WriteLine("PASS "+text);checks++;}
    private static AuditFile FileEntry(string name,string source,string parent=null){return new AuditFile{Name=name,Source=source,ParentId=parent,NativeId=Guid.NewGuid().ToString("D")};}
    private static AuditSnapshot Two()
    {
        AuditFile a=FileEntry("GEN-STRUCTURE-ASM-R01.nwd","C:/Shared/Structure.nwd"),b=FileEntry("GEN-MEP-ASM.nwd","C:/Shared/MEP.nwd");
        return new AuditSnapshot{DocumentPath="C:/Project/LIVE.nwf",Files=new List<AuditFile>{a,FileEntry("COMMON.rvt","C:/Structure/COMMON.rvt",a.Id),b,FileEntry("COMMON.rvt","C:/MEP/COMMON.rvt",b.Id)}};
    }
    private static AuditSnapshot Reidentify(AuditSnapshot old)
    {
        AuditSnapshot copy=old.Copy();Dictionary<string,string> map=copy.Files.ToDictionary(f=>f.Id,f=>Guid.NewGuid().ToString("D"));
        foreach(AuditFile file in copy.Files){file.ParentId=string.IsNullOrEmpty(file.ParentId)?null:map[file.ParentId];file.Id=map[file.Id];file.NativeId=Guid.NewGuid().ToString("D");}return copy;
    }
    private static void Reject(Action action,string message){bool rejected=false;try{action();}catch{rejected=true;}Check(rejected,message);}
    public static int Main(string[] args)
    {
        try
        {
            string folder=args[0];Directory.CreateDirectory(folder);AuditSnapshot old=Two(),current=Reidentify(old);
            Check(AuditComparison.Compare(old,current).All(r=>r.Status==AuditStatus.Loaded),"Native GUID changes do not lose unchanged file identities");
            Check(AuditComparison.Compare(old,current).Count(r=>!r.File.Assembly&&r.Status==AuditStatus.Loaded)==2,"Same child name stays in its own assembly");
            current.Files.RemoveAt(1);
            Check(AuditComparison.Compare(old,current).Single(r=>r.Expected!=null&&r.Expected.Id==old.Files[1].Id).Status==AuditStatus.Missing,"Removed child appears under its original assembly");
            current=Reidentify(old);current.Files.RemoveRange(0,2);
            Check(AuditComparison.Compare(old,current).Count(r=>r.Status==AuditStatus.Missing)==2,"Missing assembly retains its missing child expectations");
            Check(AuditComparison.Compare(old,new AuditSnapshot()).Count(r=>r.Status==AuditStatus.Missing)==4,"Entire empty current federation is reported as missing");
            current=Reidentify(old);current.Files.RemoveRange(0,2);AuditFile extra=FileEntry("LANDSCAPE-TREES.nwd","C:/New/Trees.nwd");current.Files.Add(extra);current.Files.Add(FileEntry("TREES.rvt","C:/New/Trees.rvt",extra.Id));
            List<AuditRow> rows=AuditComparison.Compare(old,current);
            Check(current.Files.Count==old.Files.Count&&rows.Any(r=>r.Expected!=null&&r.Current==null)&&rows.Any(r=>r.Status==AuditStatus.New),"Same total count cannot hide removal plus addition");
            current=Reidentify(old);current.Files[0].Source="C:/Coordination/Structure.nwd";
            Check(AuditComparison.Compare(old,current).Single(r=>r.File.Id==old.Files[0].Id).Status==AuditStatus.SourceChanged,"Source relocation is loaded but explicitly flagged");
            current=Reidentify(old);current.Files[0].Name="GEN-STRUCTURE-ASM-R02.nwd";
            AuditRow renamed=AuditComparison.Compare(old,current).Single(r=>r.Expected!=null&&r.Expected.Id==old.Files[0].Id);
            Check(renamed.Status==AuditStatus.Review&&renamed.Current==null&&renamed.Candidates.Any(c=>c.File.Id==current.Files[0].Id),"Renamed file suggested without automatic acceptance");
            Check(AuditComparison.Compare(old,current).Single(r=>r.Expected!=null&&r.Expected.Id==old.Files[1].Id).Status==AuditStatus.Unverifiable,"Unresolved parent does not falsely mark its child as missing");
            AuditBaseline baseline=new AuditBaseline{Name="Complete live model",Snapshot=old};
            AuditBaseline mapped=AuditComparison.Map(baseline,current,old.Files[0].Id,current.Files[0].Id);
            Check(baseline.Snapshot.Files[0].Name.EndsWith("R01.nwd")&&mapped.Revision==2,"Mapping is a copy and preserves the original baseline");
            Check(AuditComparison.Compare(mapped.Snapshot,current).All(r=>r.Status==AuditStatus.Loaded),"Confirmed parent replacement retains child expectations");
            Reject(delegate{AuditComparison.Map(baseline,Reidentify(old),old.Files[1].Id,Reidentify(old).Files[3].Id);},"Invalid replacement cannot bypass parent ownership");
            current=Reidentify(old);
            Reject(delegate{AuditComparison.Map(baseline,current,old.Files[1].Id,current.Files[3].Id);},"A child cannot be remapped into another assembly");
            Reject(delegate{AuditComparison.Map(baseline,current,old.Files[0].Id,current.Files[2].Id);},"Loaded file already assigned elsewhere cannot be reused");
            current=Reidentify(old);current.Files.RemoveAt(1);current.Files[0].LimitedChildren=true;
            Check(AuditComparison.Compare(old,current).Single(r=>r.Expected!=null&&r.Expected.Id==old.Files[1].Id).Status==AuditStatus.Unverifiable,"Unexposed child list is uncertain rather than falsely missing or healthy");
            current=Reidentify(old);current.Files[0].Readable=false;
            Check(AuditComparison.Compare(old,current).Any(r=>r.Status==AuditStatus.Unverifiable),"Unreadable current file identity is visible");
            AuditFile d1=FileEntry("SAME.nwc","C:/A/SAME.nwc"),d2=FileEntry("SAME.nwc","C:/B/SAME.nwc");
            AuditSnapshot duplicates=new AuditSnapshot{Files=new List<AuditFile>{d1,d2}};
            Check(AuditComparison.Compare(duplicates,Reidentify(duplicates)).All(r=>r.Status==AuditStatus.Loaded),"Duplicate file names disambiguated by source");
            d2.Source=d1.Source;
            Check(AuditComparison.Compare(duplicates,new AuditSnapshot{Files=new List<AuditFile>{d1.Copy()}}).Where(r=>r.Expected!=null).All(r=>r.Current==null),"Several expected files never collapse into one current file");
            Check(AuditNames.Clean("https://acc.example/a/model.rvt?acmsession=secret#part")=="https://acc.example/a/model.rvt","Transient session query and fragment discarded");
            Check(!AuditNames.Clean("https://person:secret@acc.example/model.rvt%3Facmsession=secret").Contains("secret"),"Encoded queries and URL credentials discarded");
            Check(AuditNames.Clean("C:/Building#1/Model.rvt")=="C:/Building#1/Model.rvt","Literal hash in a local source path is retained");
            string hashUrl=AuditNames.Clean("https://acc.example/Building%231/Model.rvt?session=secret");
            Check(hashUrl.Contains("%23")&&AuditNames.Clean(hashUrl)==hashUrl,"Escaped URI path remains stable across repeated normalization");
            string account=Guid.NewGuid().ToString("D"),project=Guid.NewGuid().ToString("D"),viewA=Guid.NewGuid().ToString("D"),viewB=Guid.NewGuid().ToString("D");
            string cloud="nwacc://adsk/v1/region/any/account/"+account+"/project/"+project;
            string pathA=cloud+"/folder/old-folder/aggregate/"+viewA+"/Coordination-A.nwfacc";
            string renamedA=cloud+"/folder/new-folder/aggregate/"+viewA+"/Renamed-A.nwfacc?session=temporary";
            string pathB=cloud+"/folder/old-folder/aggregate/"+viewB+"/Coordination-B.nwfacc";
            Check(AuditNames.SameDocument(pathA,renamedA),"ACC view rename and folder move retain the same registered identity");
            Check(!AuditNames.SameDocument(pathA,pathB),"Different ACC views have separate complete lists");
            Check(!AuditNames.SameDocument(pathA,pathA.Replace(project,Guid.NewGuid().ToString("D"))),"Identical view identifier in another project cannot reuse expectations");
            Check(!AuditNames.SameDocument(pathA,pathA.Replace(account,Guid.NewGuid().ToString("D"))),"Different ACC account cannot reuse expectations");
            Check(AuditNames.SameDocument("C:\\Project\\Live.nwf","c:/Project/Live.nwf")&&!AuditNames.SameDocument("","")&&!AuditNames.SameDocument("C:/A.nwf","C:/B.nwf"),"Local files remain path-specific and unsaved documents never match");
            string unknown="nwacc://adsk/unknown/One.nwfacc";
            Check(AuditNames.DocumentKey(unknown)==AuditNames.Clean(unknown)&&!AuditNames.SameDocument(unknown,"nwacc://adsk/unknown/Two.nwfacc"),"Unrecognized cloud address retains its full path instead of guessing a view");
            AuditStore viewStore=new AuditStore(Path.Combine(folder,"views"));
            AuditBaseline a=new AuditBaseline{Name="User named view A",Snapshot=Two()},b=new AuditBaseline{Name="User named view B",Snapshot=Two()};
            a.Snapshot.DocumentPath=pathA;b.Snapshot.DocumentPath=pathB;viewStore.Save(a);viewStore.Save(b);
            Check(viewStore.EnabledFor(pathA)==null&&viewStore.WatchedViews(new List<string>()).Count==2,"Any saved view can be registered and checks start disabled");
            viewStore.SetAutomatic(a,true);viewStore.SetAutomatic(b,true);
            Check(viewStore.EnabledFor(renamedA).Id==a.Id&&viewStore.EnabledFor(pathB).Id==b.Id,"Several user-chosen views stay enabled independently");
            AuditBaseline a2=a.Copy();a2.Id=Guid.NewGuid().ToString("D");a2.Name="Revised complete list A";a2.Snapshot.DocumentPath=renamedA;viewStore.SetAutomatic(a2,true);
            Check(viewStore.EnabledFor(pathA).Id==a2.Id&&viewStore.Load(new List<string>()).Count(x=>x.AutoCheck)==2,"Only one baseline per view is active without disabling other views");
            Check(viewStore.WatchedViews(new List<string>()).Count==2&&viewStore.WatchedViews(new List<string>()).Any(x=>x.Id==a2.Id),"Watched views groups renamed addresses and shows the active complete list");
            viewStore.SetAutomatic(a2,false);
            Check(viewStore.EnabledFor(pathA)==null&&viewStore.EnabledFor(pathB).Id==b.Id&&viewStore.Load(new List<string>()).All(x=>x.Snapshot.Files.Count==4),"Unchecking one view stops its checks and retains every complete list");
            Check(viewStore.EnabledFor(cloud+"/aggregate/"+Guid.NewGuid().ToString("D")+"/Other.nwfacc")==null,"Opening an unregistered view does not compare against another view");
            AuditBaseline unbound=new AuditBaseline{Name="Unsaved",Snapshot=Two()};unbound.Snapshot.DocumentPath="";
            Reject(delegate{viewStore.SetAutomatic(unbound,true);},"Unsaved document cannot enable automatic checks");
            AuditStore store=new AuditStore(folder);store.Save(baseline);AuditBaseline saved=store.Load(new List<string>()).Single();
            Check(saved.Snapshot.Files.Count==4&&saved.Name==baseline.Name,"Complete hierarchy persists independently of NWF");
            store.Save(mapped);Check(Directory.GetFiles(folder,"*.bak").Length==1,"Updating baseline retains the previous version");
            AuditBaseline invalid=baseline.Copy();invalid.SchemaVersion=2;
            Reject(delegate{store.Save(invalid);},"Unsupported baseline schema rejected");
            Check(store.Load(new List<string>()).Single().Revision==2,"Failed save retains previous valid baseline");
            AuditSnapshot cycle=old.Copy();cycle.Files[0].ParentId=cycle.Files[1].Id;
            Reject(delegate{AuditStore.ValidateSnapshot(cycle);},"Invalid parent ordering and cycles rejected");
            File.WriteAllText(Path.Combine(folder,"corrupt.xml"),"<broken>");List<string>warnings=new List<string>();
            Check(store.Load(warnings).Count==1&&warnings.Count==1&&System.IO.File.Exists(Path.Combine(folder,"corrupt.xml")),"Corrupt list reported and retained");
            string malicious=Path.Combine(folder,"external.xml");File.WriteAllText(malicious,"<!DOCTYPE FederationBaseline [<!ENTITY x SYSTEM 'file:///not-accessed'>]><FederationBaseline><Name>&x;</Name></FederationBaseline>");
            Reject(delegate{AuditStore.Read(malicious);},"External XML entities rejected");
            string csv=Path.Combine(folder,"report.csv");AuditComparison.Export(csv,baseline,old,AuditComparison.Compare(old,Reidentify(old)));
            Check(System.IO.File.ReadAllText(csv).Contains("Parent assembly")&&System.IO.File.ReadAllLines(csv).Length==5,"Report records all file identities and their assembly context");
            AuditSnapshot large=new AuditSnapshot();for(int i=0;i<64;i++){AuditFile top=FileEntry("ASSEMBLY-"+i+".nwd","C:/Models/"+i+".nwd");large.Files.Add(top);for(int j=0;j<8;j++)large.Files.Add(FileEntry("CHILD-"+j+".rvt","C:/Models/"+i+"/"+j+".rvt",top.Id));}
            Check(AuditComparison.Compare(large,Reidentify(large)).Count(r=>r.Status==AuditStatus.Loaded)==576,"64 assemblies and 512 child files reconcile by hierarchy");
            Check(AuditNames.ModelName("C:/Models/My Model.nwf","old name")=="My Model.nwf","Complete list uses the actual local model filename");
            Check(AuditNames.ModelName(renamedA,"old name")=="Renamed-A.nwfacc","Complete list uses the decoded cloud model filename");
            Check(a.ToString().StartsWith("Coordination-A.nwfacc"),"Legacy list labels display their associated filename without rewriting expectations");
            Check(viewStore.ForDocument(pathB,new List<string>()).All(x=>x.Id==b.Id)&&viewStore.ForDocument(pathA,new List<string>()).Count==2,"Model selector excludes other models and retains this model's historical lists");
            Check(viewStore.ForDocument("C:/NoBaseline.nwf",new List<string>()).Count==0,"Unregistered model never inherits a previously selected list");
            AuditBaseline left=new AuditBaseline{Name="List A",Snapshot=Two()},right=new AuditBaseline{Name="List B",Snapshot=Reidentify(left.Snapshot)};
            string before=string.Join("|",left.Snapshot.Files.Select(f=>f.Id+f.Name+f.Source));
            Check(AuditListComparison.Compare(left,right).All(r=>r.Presence=="Both"),"Compare Lists identifies common files within their own parent assemblies");
            right.Snapshot.Files.RemoveRange(2,2);right.Snapshot.Files.Add(FileEntry("LANDSCAPE.nwc","C:/LANDSCAPE.nwc"));
            List<AuditListRow> diff=AuditListComparison.Compare(left,right);
            Check(diff.Count(r=>r.Presence=="Only A")==2&&diff.Count(r=>r.Presence=="Only B")==1,"Compare Lists preserves removed parents and children and identifies B-only files");
            List<AuditListRow> reverse=AuditListComparison.Compare(right,left);
            Check(reverse.Count(r=>r.Presence=="Only A")==1&&reverse.Count(r=>r.Presence=="Only B")==2,"Reversing comparison reverses membership direction");
            right.Snapshot=Reidentify(left.Snapshot);right.Snapshot.Files[0].Source="C:/Moved/Structure.nwd";
            Check(AuditListComparison.Compare(left,right).Any(r=>r.Presence=="Both"&&r.Evidence.Status==AuditStatus.SourceChanged),"Same-name changed source remains in both lists and is flagged");
            right.Snapshot.Files[0].Name="GEN-STRUCTURE-ASM-R02.nwd";
            diff=AuditListComparison.Compare(left,right);
            Check(diff.Any(r=>r.Evidence.Status==AuditStatus.Review&&r.Evidence.Current==null&&r.Evidence.Candidates.Count>0),"Possible rename is suggested without claiming a confirmed common file");
            Check(diff.Any(r=>r.Presence=="Unverified"),"Unresolved parent does not falsely classify its children as A-only");
            Check(before==string.Join("|",left.Snapshot.Files.Select(f=>f.Id+f.Name+f.Source)),"Comparing saved lists does not modify expectations");
            string report=Path.Combine(folder,"compare.csv");AuditListComparison.Export(report,left,right,diff);
            Check(System.IO.File.ReadAllText(report).Contains("Captured UTC A")&&System.IO.File.ReadAllLines(report).Length==diff.Count+1,"Comparison CSV contains every result and both snapshot capture times");
            Check(AuditComparison.Csv("=FORMULA").StartsWith("\"'="),"Comparison CSV protects spreadsheet formula prefixes");
            Check(AuditListComparison.Compare(left,left).All(r=>r.Presence=="Both"),"Comparing identical recorded inventories is stable");
            string modelUrl=cloud+"/modelset/"+Guid.NewGuid().ToString("D")+"/lineage/urn:adsk.wipprod:dm.lineage:old/viewable/OLD_VIEW/Example.rvt%20-%20OLD_VIEW.svf";
            Check(AccRecovery.IsSource(modelUrl)&&!AccRecovery.IsSource("https://cdn.example/Example.svf")&&!AccRecovery.IsSource("nwacc://other/lineage/x/viewable/y"),"Recovery only accepts structured ACC model references");
            string rebuilt=AccRecovery.BuildSource(modelUrl,"urn:adsk.wipprod:dm.lineage:new","NEW / VIEW","Example.rvt - NEW VIEW");
            Check(rebuilt.Contains(account)&&rebuilt.Contains(project)&&Uri.UnescapeDataString(rebuilt).Contains("NEW / VIEW")&&!rebuilt.Contains("OLD_VIEW"),"Recovery updates file/view identity while preserving project scope");
            Reject(delegate{AccRecovery.BuildSource("https://untrusted.example/file","a","b","c");},"Recovery cannot redirect a recorded link to another service");
            Check(AccRecovery.Reason(true,"OLD","NEW").Contains("published 3D view differs")&&AccRecovery.Reason(false,"OLD","NEW").Contains("Different ACC file identity"),"Recovery distinguishes changed published view from replacement file");
            double[] identity=Enumerable.Range(0,16).Select(i=>i%5==0?1D:0D).ToArray();
            Check(!AccRecovery.HasPlacementTransform(null)&&!AccRecovery.HasPlacementTransform(identity),"Recovery permits untransformed models and identity matrices");
            identity[12]=100;Check(AccRecovery.HasPlacementTransform(identity)&&AccRecovery.HasPlacementTransform(new[]{double.NaN}),"Recovery does not silently ignore coordination placement transforms");
            Check(AccRecovery.SameSource(modelUrl,modelUrl.Replace("urn:adsk.wipprod:dm.lineage:old","urn%3Aadsk.wipprod%3Adm.lineage%3Aold").Replace("Example.rvt%20-%20OLD_VIEW.svf","renamed-cache.svf")),"Recovery matches canonical ACC identity across escaped URNs and cosmetic cache filenames");
            Check(!AccRecovery.SameSource(modelUrl,modelUrl.Replace("OLD_VIEW","NEW_VIEW"))&&!AccRecovery.SameSource(modelUrl,modelUrl.Replace(project,Guid.NewGuid().ToString("D"))),"Recovery never collapses a different published view or project");
            Console.WriteLine("PASS "+checks+" federation audit checks");return 0;
        }
        catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
}
