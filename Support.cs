// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Windows.Forms;

static class Support {
 public const string Email="kingstoncz@gmail.com";
 public const string Profile="https://paypal.me/najscz";
 public const string ProjectUrl="https://github.com/NajsCZ/SoundFlip";
 internal static readonly string[] Currencies={"USD","EUR","CZK"};
 internal const int DefaultCurrencyIndex=0;
 public static string Donate(string code,string input){
  string value=(input??"").Trim().Replace(',','.');
  decimal amount;
  if(!Regex.IsMatch(value,@"\A[0-9]{1,8}(?:\.[0-9]{1,2})?\z")||
     !decimal.TryParse(value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out amount)||amount<=0)
   throw new ArgumentException("Enter a positive amount with up to two decimal places.");
  if(Array.IndexOf(Currencies,code)<0)throw new ArgumentException("Unsupported currency");
  return Profile+"/"+amount.ToString("0.##",CultureInfo.InvariantCulture)+code;
 }
 public static string Contact(bool bug){
  return "mailto:"+Email+"?subject="+Uri.EscapeDataString("SoundFlip 3.0.0 - "+(bug?"Bug report":"Feature idea"));
 }
 public static bool CopyProjectLink(Action<string> copy){
  try{copy(ProjectUrl);return true;}
  catch(Exception){return false;}
 }
 public static void ShowProjectLink(Form owner,string message){
  using(var f=new Form()){
   f.FormBorderStyle=FormBorderStyle.FixedDialog;f.AutoScaleMode=AutoScaleMode.None;
   f.BackColor=Design.Bg;f.Icon=owner.Icon;f.Text="SoundFlip | Share app";
   f.MaximizeBox=f.MinimizeBox=f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.CenterParent;
   f.ClientSize=new Size(470,217);
   LabelAt(f,"Share SoundFlip",20,34,22,true);
   LabelAt(f,message,62,27,15);
   var link=new TextBox{ReadOnly=true,Text=ProjectUrl,AccessibleName="SoundFlip GitHub link",
    Font=new Font("Segoe UI",16,FontStyle.Regular,GraphicsUnit.Pixel),
    BackColor=Design.Panel,ForeColor=Design.White,BorderStyle=BorderStyle.FixedSingle};
   link.SetBounds(24,99,422,30);f.Controls.Add(link);
   f.CancelButton=Add(f,"Close",327,153,119,delegate{f.Close();},true);
   f.Shown+=delegate{link.Focus();link.SelectAll();};
   f.ShowDialog(owner);
  }
 }
 static void Open(Form f,string url){
  try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});f.Close();}
  catch(Exception){MessageBox.Show(f,"No browser or email app could open this link. You can copy the address instead.","SoundFlip");}
 }
 static void LabelAt(Form f,string t,int y,int h,int size,bool title=false){
  var l=new Label{Text=t,UseMnemonic=false,ForeColor=title?Design.White:Design.Muted,
   Font=new Font("Segoe UI",size,title?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)};
  l.SetBounds(23,y,424,h);f.Controls.Add(l);
 }
 static Button Add(Form f,string text,int x,int y,int w,Action action,bool primary=false){
  var b=new Button{FlatStyle=FlatStyle.Flat,Text=text,Cursor=Cursors.Hand,
   BackColor=primary?Design.Cyan:Design.Panel,ForeColor=primary?Design.Bg:Design.White,
   Font=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel)};
  b.FlatAppearance.BorderSize=0;b.SetBounds(x,y,w,40);
  b.Click+=delegate{action();};f.Controls.Add(b);return b;
 }
 public static void Dialog(Form owner,bool donation){
  using(var f=new Form()){
   f.FormBorderStyle=FormBorderStyle.FixedDialog;f.AutoScaleMode=AutoScaleMode.None;
   f.BackColor=Design.Bg;f.Icon=owner.Icon;f.Text=donation?"SoundFlip | PayPal":"SoundFlip | Contact";
   f.MaximizeBox=f.MinimizeBox=f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.CenterParent;
   f.ClientSize=new Size(470,donation?294:246);
   LabelAt(f,donation?"Support SoundFlip":"Contact the developer",22,34,22,true);
   LabelAt(f,donation?"Choose an amount and currency. Review the recipient and confirm your contribution on PayPal.":"This email address is exclusively for bug reports and feature ideas. Please include your headset model and Windows version.",65,66,15);
   LabelAt(f,donation?"Recipient: "+Profile:Email,donation?111:137,30,15,true);
   if(donation){
    var amount=new TextBox{Font=new Font("Segoe UI",18,FontStyle.Regular,GraphicsUnit.Pixel),
     MaxLength=11,BackColor=Design.Panel,ForeColor=Design.White,BorderStyle=BorderStyle.FixedSingle};
    amount.SetBounds(24,166,260,32);
    var currency=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,
     Font=new Font("Segoe UI",17,FontStyle.Regular,GraphicsUnit.Pixel)};
    currency.Items.AddRange(Currencies);
    currency.SelectedIndex=DefaultCurrencyIndex;
    currency.SetBounds(298,165,148,34);
    f.Controls.Add(amount);f.Controls.Add(currency);
    f.AcceptButton=Add(f,"Continue to PayPal",24,228,422,delegate{
     try{Open(f,Donate((string)currency.SelectedItem,amount.Text));}
     catch(ArgumentException e){MessageBox.Show(f,e.Message,"SoundFlip");amount.Focus();amount.SelectAll();}
    },true);
    f.Shown+=delegate{amount.Focus();};
   }else{
    Add(f,"Report a bug",24,182,134,delegate{Open(f,Contact(true));},true);
    Add(f,"Suggest a feature",166,182,157,delegate{Open(f,Contact(false));});
    Button copy=null;copy=Add(f,"Copy email",331,182,115,delegate{
     try{Clipboard.SetText(Email);copy.Text="Copied";}catch{MessageBox.Show(Email);}
    });
   }
   f.KeyPreview=true;f.KeyDown+=delegate(object src,KeyEventArgs e){if(e.KeyCode==Keys.Escape)f.Close();};
   f.ShowDialog(owner);
  }
 }
}
