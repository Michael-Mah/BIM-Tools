using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BIM.Tools.Clash;

namespace BIM.Tools.Health
{
    internal sealed class AccRecoveryCandidate
    {
        internal string Name,View,Source,Lineage,Reason;
        internal int Version;
        internal bool SameIdentity,HasTransform;
        internal double Score;
    }
    internal sealed class AccRecoveryResult
    {
        internal string SavedView,Diagnosis;
        internal List<AccRecoveryCandidate> Candidates=new List<AccRecoveryCandidate>();
    }
    internal static class AccRecovery
    {
        private sealed class RecoveryRequestException:InvalidOperationException { internal RecoveryRequestException(string message):base(message){} internal RecoveryRequestException(string message,Exception inner):base(message,inner){} }
        internal static bool IsSource(string source)
        {
            Uri uri;if(!Uri.TryCreate(AuditNames.Clean(source),UriKind.Absolute,out uri)||!AuditNames.Same(uri.Scheme,"nwacc")||!AuditNames.Same(uri.Host,"adsk"))return false;
            string[] parts=uri.AbsolutePath.Split('/');
            return new[]{"account","project","modelset","lineage","viewable"}.All(key=>Find(parts,key)>=0&&Find(parts,key)<parts.Length-1);
        }
        private static int Find(string[] parts,string key){return Array.FindIndex(parts,p=>AuditNames.Same(p,key));}
        internal static string ScopeKey(string source)
        {if(!IsSource(source))return "";string[] parts=new Uri(AuditNames.Clean(source)).AbsolutePath.Split('/');return string.Join("/",new[]{"account","project","modelset"}.Select(key=>Uri.UnescapeDataString(parts[Find(parts,key)+1]).ToLowerInvariant()));}
        internal static bool SameSource(string first,string second)
        {
            if(!IsSource(first)||!IsSource(second))return false;
            string[] a=new Uri(AuditNames.Clean(first)).AbsolutePath.Split('/'),b=new Uri(AuditNames.Clean(second)).AbsolutePath.Split('/');
            foreach(string key in new[]{"account","project","modelset","lineage","viewable"})
            {
                int ia=Find(a,key),ib=Find(b,key);if(ia<0||ib<0||ia+1>=a.Length||ib+1>=b.Length)return false;
                string x=Uri.UnescapeDataString(a[ia+1]),y=Uri.UnescapeDataString(b[ib+1]);
                if(!string.Equals(x,y,key=="lineage"||key=="viewable"?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase))return false;
            }
            return true;
        }
        internal static string BuildSource(string original,string lineage,string view,string displayName)
        {
            if(!IsSource(original)||string.IsNullOrWhiteSpace(lineage)||string.IsNullOrWhiteSpace(view)||string.IsNullOrWhiteSpace(displayName))throw new RecoveryRequestException("A reusable ACC model reference is required.");
            Uri uri=new Uri(AuditNames.Clean(original));string[] parts=uri.AbsolutePath.Split('/');
            parts[Find(parts,"lineage")+1]=Uri.EscapeDataString(lineage).Replace("%3A",":");parts[Find(parts,"viewable")+1]=Uri.EscapeDataString(view);parts[parts.Length-1]=Uri.EscapeDataString(displayName+".svf");
            return new UriBuilder(uri){Path=string.Join("/",parts),Query="",Fragment=""}.Uri.AbsoluteUri;
        }
        internal static string Reason(bool sameIdentity,string savedView,string currentView)
        {return sameIdentity?(AuditNames.Same(savedView,currentView)?"Same ACC file and published view are available. It is not loaded in the current federation.":"Same ACC file; its published 3D view differs from the saved reference."):"Different ACC file identity. Confirm this possible re-upload or renamed replacement.";}
        internal static bool HasPlacementTransform(IEnumerable transform)
        {
            if(transform==null)return false;double[] values=transform.Cast<object>().Select(Convert.ToDouble).ToArray();if(values.Length==0)return false;
            if(values.Length!=16)return true;
            for(int i=0;i<16;i++){double expected=i%5==0?1:0;if(double.IsNaN(values[i])||double.IsInfinity(values[i])||Math.Abs(values[i]-expected)>1e-9)return true;}
            return false;
        }
        internal static async Task<AccRecoveryResult> FindAsync(AuditFile expected,string contextSource=null)
        {
            if(expected==null)throw new RecoveryRequestException("Select a missing model first.");
            bool knownIdentity=IsSource(expected.Source);string lookupSource=knownIdentity?expected.Source:contextSource;
            if(!IsSource(lookupSource))throw new RecoveryRequestException("No ACC model identity or coordination-space context was recorded. Open the original Model Coordination view and check again.");
            try
            {
                // Optional, installed Autodesk Coordination add-in. Never copy its assemblies or persist its session token.
                Assembly plugin=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="Navisworks.Nwi.Plugins");
                if(plugin==null)throw new RecoveryRequestException("Open this project's Model Coordination view and sign in with the Autodesk Coordination Issues add-in before reloading.");
                Assembly common=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="Navisworks.Nwi.Common");
                if(common==null)throw new RecoveryRequestException("The Autodesk Coordination connection is not initialized. Open the project's Coordination view first.");
                Type urlType=common.GetType("Navisworks.Nwi.Common.ModelUrl",true);object[] parsed={AuditNames.Clean(lookupSource),null};
                if(!(bool)urlType.GetMethod("TryFromUrl",new[]{typeof(string),urlType.MakeByRefType()}).Invoke(null,parsed))throw new RecoveryRequestException("The saved ACC reference could not be read.");
                object url=parsed[1];string savedView=knownIdentity?Text(url,"ViewableName"):"Not recorded in saved reference",oldLineage=knownIdentity?Text(url,"LineageUrn"):"";
                string token=(string)plugin.GetType("Navisworks.Nwi.Plugins.TokenSource",true).GetMethod("GetToken").Invoke(null,null);
                if(string.IsNullOrEmpty(token))throw new RecoveryRequestException("Sign in to Autodesk in Navisworks, then try Reload from ACC again.");
                object worker=plugin.GetType("Navisworks.Nwi.Plugins.Worker",true).GetProperty("Instance").GetValue(null,null);
                if(worker==null)throw new RecoveryRequestException("The Autodesk Coordination connection is not ready.");
                Type api=common.GetType("Navisworks.Nwi.Common.IWorker",true);
                object latest=await Await(api.GetMethod("GetLatestModelSetVersion").Invoke(worker,new[]{(object)token,Get(url,"Host"),Get(url,"Project"),Get(url,"ModelSet"),true}));
                AccRecoveryResult result=new AccRecoveryResult{SavedView=savedView};
                IEnumerable models=Get(latest,"Models") as IEnumerable;
                if(models==null)throw new RecoveryRequestException("ACC did not return a current model inventory. Check your connection and project access.");
                foreach(object model in models)
                {
                    object identity=Get(model,"ModelIdentifier");string lineage=Text(identity,"LineageUrn"),view=Text(identity,"ViewableName"),display=Text(model,"DisplayName");
                    string name=AuditNames.FileName(display,Text(model,"FileName"));
                    if(name==null||string.IsNullOrWhiteSpace(lineage)||string.IsNullOrWhiteSpace(view))continue;
                    if(string.IsNullOrWhiteSpace(display))display=name;
                    bool same=knownIdentity&&string.Equals(lineage,oldLineage,StringComparison.Ordinal);
                    double score=same?2:AuditNames.Same(name,expected.Name)?1:AuditNames.Same(Path.GetFileNameWithoutExtension(name),Path.GetFileNameWithoutExtension(expected.Name))?0.95:ClashModelMatcher.Similarity(name,expected.Name);
                    if(score<0.70)continue;
                    IEnumerable transform=Get(model,"Transform") as IEnumerable;
                    string rebuilt=BuildSource(lookupSource,lineage,view,display);object[] check={rebuilt,null};
                    if(!(bool)urlType.GetMethod("TryFromUrl",new[]{typeof(string),urlType.MakeByRefType()}).Invoke(null,check)||!string.Equals(Text(check[1],"LineageUrn"),lineage,StringComparison.Ordinal)||!string.Equals(Text(check[1],"ViewableName"),view,StringComparison.Ordinal))continue;
                    result.Candidates.Add(new AccRecoveryCandidate{Name=name,View=view,Lineage=lineage,SameIdentity=same,Score=score,Version=Convert.ToInt32(Get(model,"VersionNumber")),Source=rebuilt,Reason=knownIdentity?Reason(same,savedView,view):"The saved entry has no ACC file identity. Confirm this filename, view and version before choosing a replacement.",HasTransform=HasPlacementTransform(transform)});
                }
                if(result.Candidates.Any(c=>c.SameIdentity||c.Score>=0.95))
                {
                    string stem=Path.GetFileNameWithoutExtension(expected.Name);
                    result.Candidates=result.Candidates.Where(c=>c.SameIdentity||AuditNames.Same(Path.GetFileNameWithoutExtension(c.Name),stem)).ToList();
                }
                result.Candidates=result.Candidates.OrderByDescending(c=>c.Score).ThenByDescending(c=>AuditNames.Same(c.View,savedView)).ThenBy(c=>c.Name).Take(30).ToList();
                var original=result.Candidates.Where(c=>c.SameIdentity).ToList();
                if(result.Candidates.Count==0)
                    result.Diagnosis="No matching published model was found in this coordination space. Check ACC processing, coordination-space folders and filters, and your access.";
                else if(!knownIdentity)
                    result.Diagnosis="The saved entry has no reusable ACC identity. Confirm the filename, published view and version below.";
                else if(original.Count==0)
                    result.Diagnosis="The original file identity was not returned. Confirm the intended replacement below before reloading.";
                else if(original.Any(c=>string.Equals(c.View,savedView,StringComparison.Ordinal)))
                    result.Diagnosis="The recorded ACC file and view are available. The model may have been omitted from this federation or failed to load.";
                else
                    result.Diagnosis="The ACC file still exists, but the saved 3D view was not returned by the current published inventory. Choose a current view below.";
                return result;
            }
            catch(RecoveryRequestException){throw;}
            catch(TargetInvocationException error){throw new RecoveryRequestException("ACC lookup could not finish. Check Autodesk sign-in, project access and the Coordination Issues add-in version.",error.InnerException);}
            catch(Exception error){throw new RecoveryRequestException("ACC lookup could not finish. Check the connection, project access and Autodesk Coordination add-in version.",error);}
        }
        private static object Get(object value,string property){return value==null?null:value.GetType().GetProperty(property).GetValue(value,null);}
        private static string Text(object value,string property){return Convert.ToString(Get(value,property));}
        private static async Task<object> Await(object marshaled)
        {
            if(marshaled==null)throw new RecoveryRequestException("The Autodesk Coordination service did not start the request.");
            Task task=Get(marshaled,"Task") as Task;if(task==null)throw new RecoveryRequestException("The installed Autodesk Coordination add-in does not support this request.");
            if(await Task.WhenAny(task,Task.Delay(60000))!=task)throw new RecoveryRequestException("ACC lookup timed out. Check the connection and try again.");
            await task;return Get(task,"Result");
        }
    }
}
