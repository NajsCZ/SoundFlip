// SPDX-License-Identifier: MIT
using System;
using System.Windows.Forms;

// Both the title-bar X and Form.Close() can produce UserClosing.
// Only an ordinary window close should leave the message loop running.
sealed class TrayLifetime {
 readonly Action hideWindow, closeWindow;
 bool exitRequested;

 public TrayLifetime(Action hideWindow, Action closeWindow){
  this.hideWindow=hideWindow;
  this.closeWindow=closeWindow;
 }
 public void OnClosing(FormClosingEventArgs e, bool trayReady){
  if(exitRequested||!trayReady||e.CloseReason!=CloseReason.UserClosing)return;
  e.Cancel=true;
  hideWindow();
 }
 public void Exit(){
  if(exitRequested)return;
  exitRequested=true;
  closeWindow();
 }
}
