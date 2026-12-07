using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Autodesk.Navisworks.Api.Plugins;
using NavisApplication=Autodesk.Navisworks.Api.Application;

[Plugin("BIM.AuditInstalledSmoke","BIMT")]
public sealed class AuditInstalledSmoke : AddInPlugin
{
    public override int Execute(params string[] args)
    {
        StringBuilder log=new StringBuilder();
        try
        {
            string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BIM-Tools","FederationBaselines");
            string[] before=Directory.Exists(folder)?Directory.GetFiles(folder):new string[0];
            CommandHandlerPlugin commands=NavisApplication.Plugins.FindPlugin("BIM.Tools.Commands.BIMT").LoadPlugin() as CommandHandlerPlugin;
            if(commands==null||commands.GetType().Assembly.GetName().Version.ToString()!="1.5.0.0")throw new Exception("Installed command assembly is not 1.5.0.");
            log.AppendLine("PASS Installed BIM Tools command assembly is 1.5.0");
            EventWatcherPluginRecord updates = NavisApplication.Plugins.FindPlugin("BIM.Tools.Updates.BIMT") as EventWatcherPluginRecord;
            if (updates == null || updates.LoadedPlugin == null) throw new Exception("Update watcher did not load at startup.");
            if (!commands.CanExecuteCommand("BIM_OPEN_ABOUT").IsEnabled ||
                commands.CanExecuteCommand("BIM_CHECK_UPDATES").IsVisible)
                throw new Exception("About must replace the direct update action.");
            log.AppendLine("PASS Update watcher loads at startup and About replaces the direct update action");
            if (commands.ExecuteCommand("BIM_OPEN_ABOUT") != 0) throw new Exception("About command failed.");
            Application.DoEvents();
            Form about = Application.OpenForms.Cast<Form>().Single(open => open.Text == "About BIM Tools");
            if (about.Modal || !about.Enabled) throw new Exception("About blocks the host.");
            if (!Descendants(about).OfType<Label>().Any(label => label.Text.Contains("Version 1.5.0")))
                throw new Exception("About does not display the installed version.");
            Button checkUpdates = Descendants(about).OfType<Button>().Single(button => button.Text == "Check for Updates");
            System.Drawing.Point checkOrigin = about.PointToClient(checkUpdates.PointToScreen(System.Drawing.Point.Empty));
            if (!about.ClientRectangle.Contains(new System.Drawing.Rectangle(checkOrigin, checkUpdates.Size)))
                throw new Exception("About update action is clipped.");
            using (System.Drawing.Bitmap screenshot = new System.Drawing.Bitmap(about.Width, about.Height))
            {
                about.DrawToBitmap(screenshot, new System.Drawing.Rectangle(System.Drawing.Point.Empty, about.Size));
                screenshot.Save(Path.Combine(Path.GetDirectoryName(args[0]), "about-" + typeof(Autodesk.Navisworks.Api.Document).Assembly.GetName().Version.Major + ".png"));
            }
            commands.ExecuteCommand("BIM_OPEN_ABOUT");
            if (Application.OpenForms.Cast<Form>().Count(open => open.Text == "About BIM Tools") != 1)
                throw new Exception("About command opened duplicate windows.");
            checkUpdates.PerformClick();
            Application.DoEvents();
            Form updateForm = Application.OpenForms.Cast<Form>().Single(open => open.Text == "BIM Tools · Updates");
            if (updateForm.Modal || !updateForm.Enabled) throw new Exception("Update settings block the host.");
            foreach (string label in new[] { "Check for Updates", "Download / Install", "Later" })
            {
                Button button = Descendants(updateForm).OfType<Button>().Single(control => control.Text == label);
                System.Drawing.Point origin = updateForm.PointToClient(button.PointToScreen(System.Drawing.Point.Empty));
                if (!button.Visible || !updateForm.ClientRectangle.Contains(new System.Drawing.Rectangle(origin, button.Size)))
                    throw new Exception("Update action is clipped: " + label);
            }
            updateForm.Dispose();
            about.Close();
            log.AppendLine("PASS About displays the version and opens modeless update checks with all actions visible");
            EventWatcherPluginRecord watcher=NavisApplication.Plugins.FindPlugin("BIM.FederationAudit.Watcher.BIMT") as EventWatcherPluginRecord;
            if(watcher==null||watcher.LoadedPlugin==null)throw new Exception("Installed automatic watcher did not load at startup.");
            log.AppendLine("PASS Installed Federation Audit watcher loads at startup");
            int modelCount=NavisApplication.ActiveDocument.Models.Count;
            if(commands.ExecuteCommand("BIM_OPEN_FEDERATION_AUDIT")!=0)throw new Exception("Federation Audit command failed.");
            Application.DoEvents();
            Form form=Application.OpenForms.Cast<Form>().Single(f=>f.Text=="BIM Tools · Federation Audit");
            if(form.Controls.Count==0)throw new Exception("Federation Audit window is empty.");
            if(!Descendants(form).OfType<Button>().Any(b=>b.Text=="Watched views…"))throw new Exception("Installed audit window has no watched views action.");
            log.AppendLine("PASS Installed audit window provides watched view management");
            if(!Descendants(form).OfType<Button>().Any(b=>b.Text=="Compare Lists…"))throw new Exception("Installed audit window has no list comparison action.");
            log.AppendLine("PASS Installed audit window provides Compare Lists");
            if(!Descendants(form).OfType<Button>().Any(b=>b.Text=="Reload from ACC…"))throw new Exception("Installed audit window has no model recovery action.");
            form.ClientSize=new System.Drawing.Size(760,540);
            for(int pass=0;pass<4;pass++){form.PerformLayout();Application.DoEvents();}
            var filters=Descendants(form).OfType<FlowLayoutPanel>().Single(panel=>panel.Name=="ModelFilters");
            if(filters.Controls.Count!=4||filters.Controls.Cast<Control>().Any(control=>!filters.ClientRectangle.Contains(control.Bounds)))
                throw new Exception("Installed audit filters are clipped at narrow width.");
            log.AppendLine("PASS Installed Federation Audit includes ACC recovery and all four filters fit at 760×540");
            form.Close();
            if(NavisApplication.ActiveDocument.Models.Count!=modelCount)throw new Exception("Opening audit changed the models.");
            string[] after=Directory.Exists(folder)?Directory.GetFiles(folder):new string[0];
            if(!before.OrderBy(x=>x).SequenceEqual(after.OrderBy(x=>x)))throw new Exception("Opening audit unexpectedly created or replaced a baseline.");
            log.AppendLine("PASS Installed Health command opens the real window without changing models or saving a baseline");
            File.WriteAllText(args[0],log.ToString());return 0;
        }
        catch(Exception error){log.AppendLine(error.ToString());File.WriteAllText(args[0],log.ToString());return 1;}
    }
    private static System.Collections.Generic.IEnumerable<Control> Descendants(Control root)
    {foreach(Control child in root.Controls){yield return child;foreach(Control nested in Descendants(child))yield return nested;}}
}
