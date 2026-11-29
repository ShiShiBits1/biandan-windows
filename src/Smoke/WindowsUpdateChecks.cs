using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Biandan {
 public sealed partial class App {
  void VerifyWindowsUpdates(){
   var installed=new Version(1,6,5);
   const string tag="v1.6.10";
   const string package="Biandan-Windows-x64-1.6.10.zip";
   var asset=J.Obj("name",package,"state","uploaded","size",9450000,
    "browser_download_url",WindowsRelease.RepositoryUrl+"/releases/download/"+tag+"/"+package);
   var data=J.Obj("tag_name",tag,"draft",false,"prerelease",false,"assets",new[]{asset});
   var release=WindowsRelease.FromResponse(data,installed);
   if(release==null||release.Tag!=tag||release.PackageUrl!=asset.S("browser_download_url")||
      release.PageUrl!=WindowsRelease.RepositoryUrl+"/releases/tag/"+tag)
    throw new InvalidOperationException("A numerically newer release and its package must be detected.");
   foreach(var invalid in new[]{"v1.6.5","v1.6.4","v1.6","v1.6.5.0","v1.7.0-beta","v1.06.50","v01.7.0"}){
    data["tag_name"]=invalid;
    if(WindowsRelease.FromResponse(data,installed)!=null)
     throw new InvalidOperationException("The updater accepted an old or unsupported tag.");
   }
   data["tag_name"]=tag;
   foreach(var flag in new[]{"draft","prerelease"}){
    data[flag]=true;
    if(WindowsRelease.FromResponse(data,installed)!=null)
     throw new InvalidOperationException("The updater accepted a draft or prerelease.");
    data[flag]=false;
   }
   asset["browser_download_url"]="https://example.com/"+package;
   if(WindowsRelease.FromResponse(data,installed)!=null)
    throw new InvalidOperationException("The updater accepted an unrelated asset URL.");
   asset["browser_download_url"]=release.PackageUrl;
   asset["state"]="new";
   if(WindowsRelease.FromResponse(data,installed)!=null)
    throw new InvalidOperationException("The updater accepted an incomplete asset.");

   try{
    Desktop.Navigate("settings");
    Desktop.UpdateLayout();
    var controls=VisualControls<Button>(Desktop).ToList();
    if(!controls.Any(button=>Equals(button.Content,"GitHub 项目"))||
       !controls.Any(button=>Equals(button.Content,"检查更新"))||
       controls.Any(button=>button.IsVisible&&Equals(button.Content,"下载新版")))
     throw new InvalidOperationException("The About card does not show the expected version controls.");
    AvailableUpdate=release;
    Desktop.RefreshUpdateControls();
    Desktop.UpdateLayout();
    if(!VisualControls<Button>(Desktop).Any(button=>button.IsVisible&&Equals(button.Content,"更新 "+tag))||
       !VisualControls<Button>(Desktop).Any(button=>Equals(button.Content,"下载新版")&&button.Visibility==Visibility.Visible))
     throw new InvalidOperationException("The available update was not shown on the main window and in settings.");
   }finally{
    AvailableUpdate=null;
    Desktop.RefreshUpdateControls();
    Desktop.Navigate("today");
   }
  }
 }
}
