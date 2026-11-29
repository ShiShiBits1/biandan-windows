using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Biandan {
 public sealed partial class MainView {
  Button updateNotice,checkUpdate,downloadUpdate;
  TextBlock updateFeedback;

  Button BuildUpdateNotice(){
   updateNotice=U.Button("发现新版本",()=>OpenReleasePage(),"Secondary");
   updateNotice.Margin=new Thickness(0,0,8,0);
   updateNotice.ToolTip="查看 GitHub 发布说明";
   RefreshUpdateControls();
   return updateNotice;
  }

  FrameworkElement BuildAboutCard(){
   var panel=U.Stack();
   panel.Children.Add(U.Text("关于与更新",15,"#6E5638",true));
   U.Gap(panel,10);
   panel.Children.Add(U.Text("Windows "+WindowsRelease.Installed.ToString(3)+"  ·  MCP "+BundledBackend.Version,13,"#513D24",true));
   U.Gap(panel,5);
   var attribution=U.Text("独立开发的第三方客户端，账号授权及云端能力由便单服务提供。",11,"#897859");
   attribution.TextWrapping=TextWrapping.Wrap;
   panel.Children.Add(attribution);
   var shortcuts=U.Text("快捷键  Ctrl + N 新建待办   Ctrl + K 全局搜索   F5 同步",11,"#897859");
   shortcuts.TextWrapping=TextWrapping.Wrap;
   panel.Children.Add(shortcuts);
   U.Gap(panel,12);
   updateFeedback=U.Text("",12,"#7B6548");
   updateFeedback.TextWrapping=TextWrapping.Wrap;
   AutomationProperties.SetName(updateFeedback,"版本检查状态");
   panel.Children.Add(updateFeedback);
   U.Gap(panel,8);

   var actions=new WrapPanel();
   var project=U.Button("GitHub 项目",()=>OpenProjectUrl(WindowsRelease.RepositoryUrl),"Secondary");
   checkUpdate=U.Button("检查更新",async()=>await app.CheckForUpdateAsync(),"Secondary");
   downloadUpdate=U.Button("下载新版",()=>{
    var release=app.AvailableUpdate;
    if(release!=null)OpenProjectUrl(release.PackageUrl);
   },"Primary");
   foreach(var button in new[]{project,checkUpdate,downloadUpdate}){
    button.Margin=new Thickness(0,0,8,5);
    actions.Children.Add(button);
   }
   panel.Children.Add(actions);
   RefreshUpdateControls();
   return U.Card(panel,"#FFFAF0",16,new Thickness(22));
  }

  internal void RefreshUpdateControls(){
   var release=app.AvailableUpdate;
   var visible=release!=null?Visibility.Visible:Visibility.Collapsed;
   if(updateNotice!=null){
    updateNotice.Visibility=visible;
    if(release!=null)updateNotice.Content="更新 "+release.Tag;
   }
   if(updateFeedback==null)return;
   updateFeedback.Text=app.UpdateStatus??(release!=null?"发现 "+release.Tag+" 正式版":"尚未检查更新");
   checkUpdate.IsEnabled=!app.CheckingUpdate;
   downloadUpdate.Visibility=visible;
  }

  void OpenReleasePage(){
   var release=app.AvailableUpdate;
   if(release!=null)OpenProjectUrl(release.PageUrl);
  }

  void OpenProjectUrl(string url){
   try{using(Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}}
   catch(Win32Exception){U.Error(this,new InvalidOperationException("无法打开系统浏览器。"));}
   catch(InvalidOperationException){U.Error(this,new InvalidOperationException("无法打开系统浏览器。"));}
  }
 }
}
