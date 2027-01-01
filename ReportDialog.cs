// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

static class ReportDialog {
 const AnchorStyles Across=AnchorStyles.Left|AnchorStyles.Right;
 const AnchorStyles Foot=AnchorStyles.Left|AnchorStyles.Bottom;

 // .NET Framework has TrimEnd(char[]) but no zero-argument TrimEnd method
 // in its metadata. Scan only the final line, without copying a long report.
 internal static int LastLineStart(string text){
  if(String.IsNullOrEmpty(text))return 0;
  int end=text.Length;
  while(end>0&&Char.IsWhiteSpace(text[end-1]))end--;
  while(end>0&&text[end-1]!='\n'&&text[end-1]!='\r')end--;
  return end;
 }
 // Forms event handlers execute in their own message loop. Catch failures at
 // the callback boundary so a report issue never stops the audio worker.
 internal static bool TryAction(Stability history,Action action){
  try{action();return true;}
  catch(Exception e){
   try{history.Problem("Diagnostic report",e);}catch(Exception){}
   return false;
  }
 }
 static void Guard(Stability history,Action action){
  if(TryAction(history,action))return;
  try{
   ReportHistory.Flush();
   MessageBox.Show("The report action failed. SoundFlip is still running. Try Refresh or reopen Report."+
    (ReportHistory.Persistent?"\n\nYou can also review the events in\n%LOCALAPPDATA%\\G522Switch\\SoundFlip-history.log":""),
    "SoundFlip  ·  Diagnostic report",MessageBoxButtons.OK,MessageBoxIcon.Warning);
  }catch(Exception){}
 }
 static Label Caption(Form window,string text,Font font,Color color,int x,int y,int width,int height,AnchorStyles anchor){
  var caption=new Label{Text=text,UseMnemonic=false,Font=font,ForeColor=color,
   TextAlign=ContentAlignment.MiddleLeft,Anchor=anchor,AutoEllipsis=true};
  caption.SetBounds(x,y,width,height);window.Controls.Add(caption);return caption;
 }
 static Button ActionButton(Stability history,Form window,string text,Font font,int x,int y,int width,AnchorStyles anchor,Action action,bool primary=false){
  var button=new Button{Text=text,Font=font,FlatStyle=FlatStyle.Flat,Anchor=anchor,
   BackColor=primary?Design.Cyan:Design.Panel,ForeColor=primary?Design.Bg:Design.White,
   Cursor=Cursors.Hand,UseVisualStyleBackColor=false};
  button.FlatAppearance.BorderColor=primary?Design.Cyan:Design.Border;
  button.FlatAppearance.MouseOverBackColor=primary?Design.Green:Color.FromArgb(38,46,68);
  button.FlatAppearance.MouseDownBackColor=primary?Design.White:Design.Border;
  button.SetBounds(x,y,width,38);
  button.Click+=delegate{Guard(history,action);};window.Controls.Add(button);return button;
 }
 // Save precisely the report the user reviewed. The history may change
 // during a modal save dialog. Never put report contents into a mail URL.
 static void Save(Form window,string preview,Label notice){
  using(var picker=new SaveFileDialog{
   Title="Save diagnostic report",Filter="Text report (*.txt)|*.txt",
   DefaultExt="txt",AddExtension=true,OverwritePrompt=true,CheckPathExists=true,
   ValidateNames=true,RestoreDirectory=true,
   FileName="SoundFlip-report-"+DateTime.Now.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+".txt"}){
   try{
    if(picker.ShowDialog(window)!=DialogResult.OK)return;
    if(!String.Equals(Path.GetExtension(picker.FileName),".txt",StringComparison.OrdinalIgnoreCase)){
     MessageBox.Show(window,"Choose a file name ending in .txt.","Save diagnostic report");
     return;
    }
    File.WriteAllText(picker.FileName,preview,new UTF8Encoding(true));
    notice.Text="TXT saved. Attach the file to your email and describe what happened.";
   }catch(Exception){
    MessageBox.Show(window,"Could not save this report. Choose another folder or use Copy report.","SoundFlip");
   }
  }
 }
 public static void Show(Stability history){
  Guard(history,delegate{Open(history);});
 }
 static void Open(Stability history){
  var owner=Form.ActiveForm;
  bool owned=owner!=null&&owner.Visible&&owner.WindowState!=FormWindowState.Minimized;
  using(var title=new Font("Segoe UI",24,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var body=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel))
  using(var bold=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var mono=new Font("Consolas",14,FontStyle.Regular,GraphicsUnit.Pixel))
  using(var window=new Form()){
   window.Text="SoundFlip  ·  Diagnostic report";
   window.AutoScaleMode=AutoScaleMode.None;window.BackColor=Design.Bg;
   window.StartPosition=owned?FormStartPosition.CenterParent:FormStartPosition.CenterScreen;
   window.ShowInTaskbar=!owned;window.MinimizeBox=false;
   if(owned)window.Icon=owner.Icon;
   window.ClientSize=new Size(760,520);
   window.MinimumSize=new Size(window.Width,window.Height-130);
   bool decorate=true;
   window.Paint+=delegate(object sender,PaintEventArgs e){
    if(!decorate||window.ClientSize.Width<1)return;
    decorate=TryAction(history,delegate{
     int w=window.ClientSize.Width;
     using(var line=new LinearGradientBrush(new Rectangle(0,0,w,3),Design.Cyan,Design.Pink,0f))
      e.Graphics.FillRectangle(line,0,0,w,3);
     e.Graphics.DrawImage(Design.Logo,24,20,48,48);
    });
   };
   Caption(window,"Diagnostic report",title,Design.White,84,15,330,32,AnchorStyles.Top|AnchorStyles.Left);
   Caption(window,"No audio is recorded. Nothing is sent automatically.",body,Design.Muted,
    86,47,380,23,AnchorStyles.Top|AnchorStyles.Left);
   var stamp=Caption(window,"Recent events",bold,Design.Cyan,22,81,490,26,AnchorStyles.Top|Across);
   var panel=new Panel{BackColor=Design.Panel,Anchor=Across|AnchorStyles.Top|AnchorStyles.Bottom};
   panel.SetBounds(24,113,712,255);
   var preview=new TextBox{ReadOnly=true,Multiline=true,WordWrap=false,ScrollBars=ScrollBars.Both,
    BorderStyle=BorderStyle.None,Font=mono,MaxLength=0,BackColor=Design.Panel,ForeColor=Design.White,
    AccessibleName="Diagnostic report preview",Anchor=AnchorStyles.Top|AnchorStyles.Bottom|Across};
   preview.SetBounds(12,10,688,235);panel.Controls.Add(preview);
   var notice=Caption(window,"Review this report before sharing. Attach the saved TXT or paste the copied text into your email.",
    body,Design.White,22,382,716,25,Foot|AnchorStyles.Right);
   Caption(window,"Bug reports and feature ideas   ·   "+Support.Email,body,Design.Muted,
    22,408,716,23,Foot|AnchorStyles.Right);
   Action refresh=delegate{
    string text=null;
    bool full=TryAction(history,delegate{text=history.Report();});
    if(!full)text="Session summary unavailable. Recent events follow.\r\n\r\n"+ReportHistory.Read();
    preview.Text=text;
    stamp.Text=(full?"Recent events":"Events only")+"   ·   Updated "+DateTime.Now.ToString("HH:mm:ss");
    // Scrolling is optional. A usable preview can still be saved or copied.
    TryAction(history,delegate{
     preview.SelectionStart=LastLineStart(preview.Text);
     preview.ScrollToCaret();
    });
   };
   const AnchorStyles topRight=AnchorStyles.Top|AnchorStyles.Right;
   ActionButton(history,window,"Mark issue now",bold,484,25,144,topRight,delegate{
    history.Note("User marked an issue");refresh();
    notice.Text="Added a time marker. Save the TXT and attach it to your email.";
   });
   ActionButton(history,window,"Refresh",bold,638,25,98,topRight,delegate{
    refresh();notice.Text="Preview updated. Save or copy this version to include the latest events.";
   });
   ActionButton(history,window,"Clear history",bold,606,74,130,topRight,delegate{
    if(MessageBox.Show(window,"Clear local diagnostic history? Any TXT reports you saved separately will remain.",
       "Clear diagnostic history",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    if(!TryAction(history,history.Clear)){
     refresh();MessageBox.Show(window,"Could not clear the local history.","SoundFlip");return;
    }
    refresh();notice.Text="History cleared. SoundFlip will continue logging new events locally.";
   });
   window.Controls.Add(panel);
   ActionButton(history,window,"Save TXT",bold,24,456,125,Foot,delegate{Save(window,preview.Text,notice);},true);
   ActionButton(history,window,"Copy report",bold,159,456,138,Foot,delegate{
    try{
     Clipboard.SetText(preview.Text);notice.Text="Report copied. Paste it into your email and describe what happened.";
    }catch(Exception){
     preview.Focus();preview.SelectAll();notice.Text="Press Ctrl+C to copy the selected report.";
    }
   });
   ActionButton(history,window,"Email developer",bold,307,456,160,Foot,delegate{
    notice.Text="Attach the saved TXT or paste the report into your draft before sending.";
    try{Process.Start(new ProcessStartInfo(Support.Contact(true)){UseShellExecute=true});}
    catch(Exception){MessageBox.Show(window,"Open your email app and send the report to "+Support.Email+".","SoundFlip");}
   });
   window.CancelButton=ActionButton(history,window,"Close",bold,640,456,96,AnchorStyles.Bottom|AnchorStyles.Right,delegate{window.Close();});
   window.Shown+=delegate{Guard(history,refresh);};
   if(owned)window.ShowDialog(owner);else window.ShowDialog();
  }
 }
}
