using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace Biandan {
 public sealed partial class App {
  DateTime nextUpdateCheckUtc;
  internal WindowsRelease AvailableUpdate{get;private set;}
  internal bool CheckingUpdate{get;private set;}
  internal string UpdateStatus{get;private set;}

  void LoadUpdateCheck(){
   DateTime last;
   AvailableUpdate=WindowsRelease.NewerTag(Preferences.Values.S("availableWindowsRelease"),WindowsRelease.Installed);
   if(!DateTime.TryParseExact(Preferences.Values.S("windowsReleaseCheckedUtc"),"o",CultureInfo.InvariantCulture,
      DateTimeStyles.RoundtripKind,out last)||last.Kind!=DateTimeKind.Utc||last>DateTime.UtcNow)return;
   nextUpdateCheckUtc=last.AddDays(1);
   UpdateStatus=AvailableUpdate==null?"已检查 GitHub 正式版":"发现 "+AvailableUpdate.Tag+" 正式版";
  }

  async void CheckUpdateIfDue(){
   if(Smoke||Quitting||CheckingUpdate||DateTime.UtcNow<nextUpdateCheckUtc)return;
   await CheckForUpdateAsync();
  }

  internal async Task CheckForUpdateAsync(){
   if(CheckingUpdate)return;
   CheckingUpdate=true;
   nextUpdateCheckUtc=DateTime.UtcNow.AddDays(1);
   UpdateStatus="正在检查 GitHub…";
   if(Desktop!=null)Desktop.RefreshUpdateControls();
   try{
    var release=await WindowsRelease.CheckAsync();
    if(Quitting)return;
    AvailableUpdate=release;
    UpdateStatus=release==null?"已是最新正式版":"发现 "+release.Tag+" 正式版";
    RememberUpdateCheck(release);
   }catch(HttpRequestException){UpdateStatus="暂时无法连接 GitHub，请稍后重试。";}
   catch(TaskCanceledException){UpdateStatus="检查更新超时，请稍后重试。";}
   catch(ArgumentException){UpdateStatus="无法读取 GitHub 发布信息，请稍后重试。";}
   catch(InvalidOperationException){UpdateStatus="无法读取 GitHub 发布信息，请稍后重试。";}
   catch(FormatException){UpdateStatus="无法读取 GitHub 发布信息，请稍后重试。";}
   finally{
    CheckingUpdate=false;
    if(!Quitting&&Desktop!=null)Desktop.RefreshUpdateControls();
   }
  }

  void RememberUpdateCheck(WindowsRelease release){
   Preferences.Values["availableWindowsRelease"]=release==null?"":release.Tag;
   Preferences.Values["windowsReleaseCheckedUtc"]=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);
   if(release!=null&&Preferences.GetBool("notifications",true)&&Preferences.Values.S("notifiedWindowsRelease")!=release.Tag){
    Notify("便单 "+release.Tag+" 可更新","打开设置中的「关于与更新」查看发布说明和下载。");
    Preferences.Values["notifiedWindowsRelease"]=release.Tag;
   }
   try{Preferences.Save();}
   catch(IOException){}
   catch(UnauthorizedAccessException){}
  }
 }
}
