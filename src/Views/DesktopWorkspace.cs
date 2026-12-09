using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Biandan {
 public sealed partial class MainView {
  readonly Dictionary<string,Button> workspaceTabs=new Dictionary<string,Button>();
  string lastListPage="today";
  DateTime habitDate=DateTime.Today;
  Border habitWeekCard;
  TaskDetailPane taskInspector;
  Border inspectorCard;

  static bool IsTaskListPage(string key){
   return key.StartsWith("list:",StringComparison.Ordinal)||
    key=="today"||key=="upcoming"||key=="all"||key=="important"||key=="collected"||key=="completed"||key=="habits";
  }

  FrameworkElement BuildWorkspaceTabs(){
   var navigation=U.Stack(true);
   AutomationProperties.SetName(navigation,"主导航");
   AddWorkspaceTab(navigation,"lists","清单","\uE8FD");
   AddWorkspaceTab(navigation,"calendar","日历","\uE8BF");
   AddWorkspaceTab(navigation,"quadrants","四象限","\uECA5");
   AddWorkspaceTab(navigation,"habits","打卡","\uE8F2");
   AddWorkspaceTab(navigation,"focus","番茄钟","\uE916");

   var border=new Border{
    Child=navigation,Margin=new Thickness(26,0,26,8),Padding=new Thickness(0,6,0,0),
    BorderBrush=U.C("#EFE1C8"),BorderThickness=new Thickness(0,1,0,0)
   };
   return border;
  }

  void AddWorkspaceTab(Panel navigation,string key,string label,string glyph){
   var content=U.Stack(true);
   content.Children.Add(U.Icon(glyph,15,"#6E5638"));
   var text=U.Text(label,13,"#513D24",true);
   text.Margin=new Thickness(8,0,0,0);
   content.Children.Add(text);
   var button=U.Button("",()=>Navigate(key=="lists"?lastListPage:key));
   button.Content=content;
   button.MinWidth=88;
   button.MinHeight=36;
   button.Padding=new Thickness(14,7,14,7);
   button.Margin=new Thickness(0,0,7,0);
   button.VerticalAlignment=VerticalAlignment.Center;
   AutomationProperties.SetName(button,label);
   workspaceTabs.Add(key,button);
   navigation.Children.Add(button);
  }

  void UpdateWorkspaceTabs(){
   var active=page=="habits"?page:IsTaskListPage(page)?"lists":page;
   foreach(var entry in workspaceTabs){
    bool selected=entry.Key==active;
    entry.Value.Background=selected?WindowLighting.NavigationFill:Brushes.Transparent;
    AutomationProperties.SetItemStatus(entry.Value,selected?"当前视图":"");
   }
  }

  void AddNavSection(string label,bool first=false){
   if(sidebarCollapsed){
    if(!first)nav.Children.Add(new Separator{Margin=new Thickness(7,11,7,7)});
    return;
   }
   var heading=U.Text(label,11,"#7B6548",true);
   heading.Margin=new Thickness(13,first?2:16,0,6);
   nav.Children.Add(heading);
  }

  FrameworkElement BuildHabitWeek(){
   habitWeekCard=U.Card(null,"#FFFDF8",14,new Thickness(12,8,12,9));
   UpdateHabitWeek();
   return habitWeekCard;
  }

  void UpdateHabitWeek(){
   if(habitWeekCard==null)return;
   var bar=U.Grid("Auto,*,Auto");
   var previous=U.IconButton("\uE76B","上周打卡",()=>SelectHabitDate(habitDate.AddDays(-7)));
   var next=U.IconButton("\uE76C","下周打卡",()=>SelectHabitDate(habitDate.AddDays(7)));
   AutomationProperties.SetName(previous,"上周打卡");
   AutomationProperties.SetName(next,"下周打卡");
   U.Place(bar,previous);
   U.Place(bar,next,2);
   var dates=U.Grid("*,*,*,*,*,*,*");
   var first=WeekStart(habitDate);
   for(int i=0;i<7;i++){
    DateTime date=first.AddDays(i);
    var button=U.Button(Weekdays[i]+"  "+date.ToString("M/d"),()=>SelectHabitDate(date));
    button.Padding=new Thickness(2,7,2,7);
    button.Margin=new Thickness(1,0,1,0);
    button.FontSize=12;
    button.Background=date==habitDate?WindowLighting.NavigationFill:Brushes.Transparent;
    AutomationProperties.SetName(button,date.ToString("M 月 d 日")+"打卡");
    AutomationProperties.SetItemStatus(button,date==habitDate?"已选":"");
    U.Place(dates,button,i);
   }
   U.Place(bar,dates,1);
   habitWeekCard.Child=bar;
  }

  void SelectHabitDate(DateTime date){
   if(date==habitDate)return;
   habitDate=date;
   UpdateHabitWeek();
   RenderPage();
  }

  static string TaskCardDate(TaskItem item){
   Func<string,string> format=value=>{
    DateTime date;
    if(value==J.Today)return "今天";
    return DateTime.TryParse(value,out date)?date.ToString("M月d日"):value;
   };
   string dateLabel=format(item.Start);
   if(!string.IsNullOrEmpty(item.End)&&item.End!=item.Start)dateLabel+=" → "+format(item.End);
   return string.IsNullOrEmpty(item.Time)?dateLabel+" 全天":dateLabel+" "+item.Time.Substring(0,Math.Min(5,item.Time.Length));
  }

  static void AddSubtaskPreview(StackPanel panel,TaskItem item,IList<string> subtasks){
   var completed=item.Occurrence.Strings("completed_subtask_indices");
   for(int i=0;i<Math.Min(2,subtasks.Count);i++){
    bool done=completed.Contains(i.ToString());
    var line=U.Text((done?"✓  ":"•  ")+subtasks[i],11,"#79684F");
    line.Margin=new Thickness(0,3,0,0);
    if(done)line.TextDecorations=TextDecorations.Strikethrough;
    panel.Children.Add(line);
   }
   var progress=new ProgressBar{
    Minimum=0,Maximum=subtasks.Count,Value=item.Occurrence.I("completed_count"),
    Height=3,Margin=new Thickness(0,6,3,0),Foreground=U.C("#C88A20"),Background=U.C("#F8EED9")
   };
   AutomationProperties.SetName(progress,"子任务完成进度");
   panel.Children.Add(progress);
  }

  void OpenTaskInspector(TaskItem item){
   if(taskInspector!=null&&taskInspector.OccurrenceId==item.OccurrenceId)return;

   var heading=U.Grid("*,Auto");
   var title=U.Text("待办详情",13,"#6E5638",true);
   title.VerticalAlignment=VerticalAlignment.Center;
   U.Place(heading,title);
   var close=U.IconButton("\uE8BB","关闭任务详情 (Esc)",CloseTaskInspector);
   AutomationProperties.SetName(close,"关闭任务详情");
   U.Place(heading,close,1);
   heading.Margin=new Thickness(0,0,0,12);

   taskInspector=new TaskDetailPane(this,repo,item);
   var content=U.Grid("*","Auto,*");
   U.Place(content,heading);
   U.Place(content,taskInspector,0,1);
   inspectorCard=U.Card(content,"#FFFDF8",16,new Thickness(16,12,14,14));
   RenderPage();
  }

  void CloseTaskInspector(){
   taskInspector=null;
   inspectorCard=null;
   RenderPage();
  }

  void RenderTaskRail(List<TaskItem> items){
   if(taskInspector!=null&&!items.Any(item=>item.OccurrenceId==taskInspector.OccurrenceId&&!item.Syncing)){
    taskInspector=null;
    inspectorCard=null;
   }
   if(taskInspector==null||BulkSelecting){RenderRail();return;}
   if(!ReferenceEquals(rail.Content,inspectorCard))rail.Content=inspectorCard;
   taskInspector.Refresh();
  }
 }
}
