using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using BIM.Tools.UI;

namespace BIM.Tools.Health
{
    internal sealed class AccRecoveryForm:Form
    {
        private readonly AuditFile _expected;
        private readonly System.Action<AccRecoveryCandidate,bool> _reload;
        private readonly Label _status;
        private readonly DataGridView _grid;
        private readonly TextBox _details;
        private readonly CheckBox _remember;
        private readonly Button _load;
        internal AccRecoveryForm(AuditFile expected,System.Action<AccRecoveryCandidate,bool> reload,Func<AuditFile,System.Threading.Tasks.Task<AccRecoveryResult>> lookup=null,string contextSource=null)
        {
            _expected=expected.Copy();_reload=reload;Text="Federation Audit · Reload from ACC";Font=new Font("Segoe UI",9F);AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
            ClientSize=new Size(850,570);MinimumSize=new Size(700,500);StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;BackColor=BimTheme.Paper;
            TableLayoutPanel root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=5};root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.Percent,65));root.RowStyles.Add(new RowStyle(SizeType.Percent,35));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _status=new Label{Dock=DockStyle.Fill,AutoSize=true,ForeColor=BimTheme.Brand,Margin=new Padding(3,3,3,12),Text="Searching ACC for "+expected.Name+"…"};root.Controls.Add(_status,0,0);
            _grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=Color.White};
            foreach(string text in new[]{"Current ACC file","Published 3D view","Version","Match"})_grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=text,SortMode=DataGridViewColumnSortMode.NotSortable});
            _grid.Columns[0].FillWeight=42;_grid.Columns[1].FillWeight=30;_grid.Columns[2].FillWeight=10;_grid.Columns[3].FillWeight=18;root.Controls.Add(_grid,0,1);
            _details=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White};root.Controls.Add(_details,0,2);
            _remember=new CheckBox{Text="Remember the confirmed replacement after it reloads successfully",AutoSize=true,Checked=true,Margin=new Padding(3,10,3,10)};root.Controls.Add(_remember,0,3);
            FlowLayoutPanel actions=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,FlowDirection=FlowDirection.RightToLeft,WrapContents=true};
            Button close=new Button{Text="Close",AutoSize=true,Padding=new Padding(10,5,10,5)};close.Click+=delegate{Close();};
            _load=new Button{Text="Reload selected model",AutoSize=true,Padding=new Padding(10,5,10,5),Enabled=false,BackColor=BimTheme.Brand,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
            _load.Click+=delegate{AccRecoveryCandidate candidate=Selected();if(candidate==null||candidate.HasTransform)return;bool remember=_remember.Checked;Close();_reload(candidate,remember);};actions.Controls.Add(close);actions.Controls.Add(_load);root.Controls.Add(actions,0,4);Controls.Add(root);CancelButton=close;
            _grid.CurrentCellChanged+=delegate{ShowCandidate();};Layout+=delegate{_grid.ColumnHeadersHeight=Font.Height+14;_grid.RowTemplate.Height=Font.Height+8;_status.MaximumSize=new Size(Math.Max(300,ClientSize.Width-40),0);_remember.MaximumSize=new Size(Math.Max(300,ClientSize.Width-40),0);};
            Shown+=async delegate
            {
                BimWindowLayout.FitToWorkingArea(this);
                try{AccRecoveryResult result=await (lookup==null?AccRecovery.FindAsync(_expected,contextSource):lookup(_expected));if(!IsDisposed)Present(result);}
                catch(Exception error){if(!IsDisposed){_status.Text="ACC lookup could not finish.";_details.Text=error.Message;}}
            };
        }
        internal void Present(AccRecoveryResult result)
        {
            _status.Text="Saved model: "+_expected.Name+"\r\nSaved 3D view: "+result.SavedView+"\r\n"+result.Diagnosis;
            _grid.Rows.Clear();foreach(AccRecoveryCandidate candidate in result.Candidates)
            {int row=_grid.Rows.Add(candidate.Name,candidate.View,candidate.Version,candidate.SameIdentity?"Same ACC file":"Confirm replacement");_grid.Rows[row].Tag=candidate;}
            ShowCandidate();
        }
        private AccRecoveryCandidate Selected(){return _grid.CurrentRow==null?null:_grid.CurrentRow.Tag as AccRecoveryCandidate;}
        private void ShowCandidate()
        {
            AccRecoveryCandidate item=Selected();_load.Enabled=item!=null&&!item.HasTransform;
            _details.Text=item==null?"Select the intended current file and published view. Reloading adds it to the current Navisworks federation; it does not change the ACC View.":item.Name+"\r\n3D view: "+item.View+" · version "+item.Version+"\r\n\r\n"+item.Reason+"\r\n\r\n"+(item.HasTransform?"This model has a coordination transform. Use Autodesk's Coordination append workflow to preserve its placement.":"Confirm the view and model type before reloading. Other expected models in the saved list are retained.");
        }
    }
}
