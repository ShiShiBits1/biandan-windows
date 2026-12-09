using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Biandan {
 public sealed partial class App {
  void VerifyDesktopWorkspace(string directory){
   Desktop.Navigate("upcoming");
   foreach(var view in new[]{
    Tuple.Create("日历","日历视图"),Tuple.Create("四象限","四象限"),
    Tuple.Create("打卡","习惯打卡"),Tuple.Create("番茄钟","专注时刻"),
    Tuple.Create("清单","最近七天")
   }){
    var tab=VisualControls<Button>(Desktop).Single(button=>AutomationProperties.GetName(button)==view.Item1);
    tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Desktop.UpdateLayout();
    if(AutomationProperties.GetItemStatus(tab)!="当前视图"||!DesktopContainsPageTitle(view.Item2))
     throw new InvalidOperationException("The workspace tab did not open "+view.Item2);
   }

   Desktop.Navigate("today");
   Desktop.UpdateLayout();
   var results=VisualControls<TaskResultsList>(Desktop).Single();
   var first=results.Items.OfType<string>().First();
   var item=Repo.Items().Single(task=>task.OccurrenceId==first);
   var container=(ListBoxItem)results.ItemContainerGenerator.ContainerFromItem(first);
   var open=VisualControls<Button>(container).Single(button=>AutomationProperties.GetName(button)=="打开待办："+item.Title);
   open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Desktop.UpdateLayout();
   var pane=VisualControls<TaskDetailPane>(Desktop).Single();
   if(pane.OccurrenceId!=first||!ReferenceEquals(results,VisualControls<TaskResultsList>(Desktop).Single())||
      Desktop.OwnedWindows.OfType<TaskDetail>().Any(window=>window.IsVisible))
    throw new InvalidOperationException("Opening a task must show the matching inline pane while retaining the list.");
   U.Capture(Desktop,Path.Combine(directory,"21-workspace-detail.png"));

   var close=VisualControls<Button>(Desktop).Single(button=>AutomationProperties.GetName(button)=="关闭任务详情");
   close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Desktop.UpdateLayout();
   if(VisualControls<TaskDetailPane>(Desktop).Any()||
      !VisualControls<MonthCalendar>(Desktop).Any(calendar=>AutomationProperties.GetName(calendar)=="右侧小日历"))
    throw new InvalidOperationException("Closing inline details must restore the date filter calendar.");
  }

  void VerifyWorkspacePlanning(string directory){
   Action<string> click=name=>{
    var button=VisualControls<Button>(Desktop).Single(control=>AutomationProperties.GetName(control)==name);
    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Desktop.UpdateLayout();
   };

   Desktop.Navigate("calendar");
   Desktop.UpdateLayout();
   click("年历");
   if(VisualControls<MonthCalendar>(Desktop).Count()!=12)
    throw new InvalidOperationException("The year view must display all 12 months.");
   U.Capture(Desktop,Path.Combine(directory,"22-calendar-year.png"));
   click(DateTime.Today.ToString("yyyy 年 M 月 d 日"));
   if(VisualControls<MonthCalendar>(Desktop).Single().Selected!=DateTime.Today)
    throw new InvalidOperationException("A date in the year view must open that day in the month view.");

   click("周计划");
   click("周视图：列表");
   if(VisualControls<Button>(Desktop).Count(button=>AutomationProperties.GetName(button).EndsWith("日新建待办"))!=7)
    throw new InvalidOperationException("The weekly list must provide an entry per day.");
   click("周视图：宫格");
   if(VisualControls<Button>(Desktop).Count(button=>AutomationProperties.GetName(button).EndsWith("日新建待办"))!=7)
    throw new InvalidOperationException("The weekly grid must provide an entry per day.");
   U.Capture(Desktop,Path.Combine(directory,"23-calendar-week-grid.png"));
   click("周视图：时间轴");
   click("月历");

   Desktop.Navigate("quadrants");
   Desktop.UpdateLayout();
   var range=VisualControls<Button>(Desktop).Single(button=>AutomationProperties.GetName(button)=="四象限范围：近 7 天");
   range.ContextMenu.Items.OfType<MenuItem>().Single(item=>Equals(item.Header,"近 14 天")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
   Desktop.UpdateLayout();
   if(!VisualControls<Button>(Desktop).Any(button=>AutomationProperties.GetName(button)=="四象限范围：近 14 天"))
    throw new InvalidOperationException("The quadrants must retain the explicitly chosen range.");

   Desktop.Navigate("habits");
   Desktop.UpdateLayout();
   click("下周打卡");
   DateTime tomorrow=DateTime.Today.AddDays(1);
   var editor=new TaskEditor(Desktop,Repo,null,tomorrow,initialHabit:true);
   editor.Show();
   try{
    editor.UpdateLayout();
    Controls<TextBox>(editor).Single(input=>AutomationProperties.GetName(input)=="待办名称").Text="打卡页面测试";
    Controls<CheckBox>(editor).Single(check=>Equals(check.Content,"时间提醒")).IsChecked=true;
    editor.UpdateLayout();
    VisualControls<Button>(editor).Single(button=>Equals(button.Content,"明天")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    var request=editor.BuildCreate();
    if(!request.B("habit")||request.D("repeat_rule").S("mode")!="daily"||
       request.S("start_date")!=J.Date(tomorrow)||request.S("reminder_date")!=J.Date(tomorrow))
     throw new InvalidOperationException("Creating a habit must prefill a daily recurrence and support reminder shortcuts.");
    U.Capture(editor,Path.Combine(directory,"24-habit-editor.png"));
   }finally{editor.Close();}
   Desktop.Navigate("today");
  }

  async Task VerifyWorkspaceStopwatch(){
   var original=Repo.Focus.ToList();
   Desktop.Navigate("focus");
   try{
    Desktop.UpdateLayout();
    VisualControls<Button>(Desktop).Single(button=>Equals(button.Content,"正计时")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    VisualControls<Button>(Desktop).Single(button=>Equals(button.Content,"开始一段专注")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if(!FocusCountUp||!FocusStarted.HasValue||FocusEnd.HasValue)
     throw new InvalidOperationException("Stopwatch mode must begin timing without a deadline.");
    FocusStarted=DateTime.Now.AddMinutes(-51);
    Desktop.TickFocus();
    Desktop.UpdateLayout();
    if(!VisualControls<TextBlock>(Desktop).Any(text=>text.Text.StartsWith("00:51:",StringComparison.Ordinal)))
     throw new InvalidOperationException("The stopwatch must render elapsed time.");
    await SaveFocusAsync();
    if(FocusStarted.HasValue||Repo.Focus.Count!=original.Count+1||
       !Repo.Focus.Any(record=>record.I("good_count")==2&&record.I("minutes")==51))
     throw new InvalidOperationException("Saving the stopwatch must record one tomato per completed period.");
   }finally{
    DiscardFocus();
    Repo.Focus=original;
    Repo.Persist();
    Desktop.Navigate("focus");Desktop.UpdateLayout();
    VisualControls<Button>(Desktop).Single(button=>Equals(button.Content,"倒计时")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Desktop.Navigate("today");
   }
  }

  void VerifyBulkToolbarLayout(){
   double width=Desktop.Width,height=Desktop.Height;
   try{
    Desktop.Width=Desktop.MinWidth;Desktop.Height=Desktop.MinHeight;Desktop.UpdateLayout();
    var start=VisualControls<Button>(Desktop).Single(b=>Equals(b.Content,"多选"));
    var label=VisualControls<TextBlock>(Desktop).Single(t=>t.Text=="待完成");
    var labelOrigin=label.TranslatePoint(new Point(),Desktop);
    var startOrigin=start.TranslatePoint(new Point(),Desktop);
    if(startOrigin.Y>=labelOrigin.Y+label.ActualHeight||startOrigin.X<labelOrigin.X+label.DesiredSize.Width)
     throw new InvalidOperationException("The selection entry must share the section heading without overlapping its title.");
    start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Desktop.UpdateLayout();
    var results=VisualControls<TaskResultsList>(Desktop).Single();
    Rect bounds=new Rect(results.TranslatePoint(new Point(),Desktop),results.RenderSize);
    var actions=VisualControls<Button>(Desktop).Where(b=>b.IsVisible&&new[]{"全选","移到清单","改日期","批量删除","退出多选"}.Contains(b.Content as string)).ToArray();
    if(actions.Length!=5)throw new InvalidOperationException("The selection toolbar lost actions at the minimum window width.");
    foreach(var button in actions){
     var rect=new Rect(button.TranslatePoint(new Point(),Desktop),button.RenderSize);
     if(rect.Left<bounds.Left-1||rect.Right>bounds.Right+1||rect.Top<labelOrigin.Y+label.ActualHeight-1||rect.Bottom>bounds.Top)
      throw new InvalidOperationException("Selection actions must fit below the heading and above the task viewport.");
    }
    actions.Single(b=>Equals(b.Content,"退出多选")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   }finally{Desktop.Width=width;Desktop.Height=height;Desktop.UpdateLayout();}
  }

  void VerifyTaskListVirtualization(){
   const string prefix="virtual-list-smoke-";
   const int count=1200;
   try{
    for(int i=0;i<count;i++){
     string id=prefix+i;
     Repo.Tasks.Add(J.Obj("task_id",id,"title",id,"list_id","1","undated",true,"remark",i==311?"smoke-remark-match":""));
     Repo.Occurrences.Add(J.Obj("task_id",id,"occurrence_id",id,"status",i==0?"completed":"pending"));
    }
    Repo.Publish();
    Desktop.Navigate("all");Desktop.UpdateLayout();VerifyBulkToolbarLayout();
    var list=VisualControls<TaskResultsList>(Desktop).Single();
    if(list.Items.Count<count-1||!VirtualizingPanel.GetIsVirtualizing(list)||VisualControls<ListBoxItem>(list).Count()>100)
     throw new InvalidOperationException("The all-tasks page must realize only the scrolling viewport.");
    var completed=list.Items.OfType<Expander>().First();
    if(completed.IsExpanded||list.Items.Contains(prefix+"0"))throw new InvalidOperationException("A collapsed section materialized completed occurrences.");
    completed.IsExpanded=true;
    if(!list.Items.Contains(prefix+"0"))throw new InvalidOperationException("Expanding the completed section lost its occurrences.");

    var input=Controls<TextBox>(Desktop).Single(box=>AutomationProperties.GetName(box)=="快速添加待办");
    input.Text="draft";input.Focus();input.Select(1,2);
    bool focused=input.IsKeyboardFocused;
    var viewer=VisualControls<ScrollViewer>(list).First();
    viewer.ScrollToVerticalOffset(600);Desktop.UpdateLayout();
    double offset=viewer.VerticalOffset;
    var row=VisualControls<SwipeTaskRow>(list).First();
    Repo.Publish();Desktop.UpdateLayout();
    if(offset<500||offset!=viewer.VerticalOffset||!VisualControls<SwipeTaskRow>(list).Contains(row)||
       !ReferenceEquals(input,Controls<TextBox>(Desktop).Single(box=>AutomationProperties.GetName(box)=="快速添加待办"))||
       input.Text!="draft"||input.SelectionStart!=1||input.SelectionLength!=2||focused&&!input.IsKeyboardFocused)
     throw new InvalidOperationException("Refreshing a list must preserve its realized rows, scroll anchor, and quick-entry selection.");
    input.Clear();
    var anchor=(string)list.Items[(int)viewer.VerticalOffset];
    var inserted=J.Obj("task_id",prefix+"insert","title","new item","list_id","1","undated",true,"important",true);
    var occurrence=J.Obj("task_id",prefix+"insert","occurrence_id",prefix+"insert","status","pending");
    Repo.Tasks.Add(inserted);Repo.Occurrences.Add(occurrence);Repo.Publish();Desktop.UpdateLayout();
    if(!Equals(list.Items[(int)viewer.VerticalOffset],anchor))throw new InvalidOperationException("Inserting before the viewport changed its first occurrence.");
    Repo.Tasks.Remove(inserted);Repo.Occurrences.Remove(occurrence);Repo.Publish();Desktop.UpdateLayout();
    var container=(ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(anchor);
    var more=VisualControls<Button>(container).Single(b=>Equals(b.ToolTip,"更多操作"));
    bool buttonFocused=more.Focus();
    Repo.Tasks.First(task=>task.S("task_id")==anchor)["title"]=prefix+"updated title";
    Repo.Publish();Desktop.UpdateLayout();
    if(!VisualControls<TextBlock>(container).Any(t=>t.Text==prefix+"updated title")||
       buttonFocused&&!VisualControls<Button>(container).Single(b=>Equals(b.ToolTip,"更多操作")).IsKeyboardFocused)
     throw new InvalidOperationException("Updating a visible occurrence must refresh its title and retain the focused action.");

    Exception failure=null;
    Dispatcher.BeginInvoke(new Action(async delegate{
     Window dialog=Desktop.OwnedWindows.Cast<Window>().Single(w=>w.Title=="全局搜索");
     try{
      var query=VisualControls<TextBox>(dialog).Single();
      var results=VisualControls<TaskResultsList>(dialog).Single();
      query.Text=prefix;
      await Task.Delay(220);dialog.UpdateLayout();
      if(results.Items.Count!=count||VisualControls<ListBoxItem>(results).Count()>100)
       throw new InvalidOperationException("Search must virtualize all matching occurrences.");
      var scroll=VisualControls<ScrollViewer>(results).First();scroll.ScrollToVerticalOffset(550);dialog.UpdateLayout();
      double initial=scroll.VerticalOffset;Repo.Publish();dialog.UpdateLayout();
      if(initial<500||scroll.VerticalOffset!=initial||query.Text!=prefix)throw new InvalidOperationException("Refreshing search lost the result position or text.");
      query.Text="smoke-remark-match";await Task.Delay(220);dialog.UpdateLayout();
      if(results.Items.Count!=1||!Equals(results.Items[0],prefix+"311")||scroll.VerticalOffset!=0)
       throw new InvalidOperationException("A replacement query must show the new matches from the top.");
     }catch(Exception error){failure=error;}
     finally{dialog.Close();}
    }),DispatcherPriority.ApplicationIdle);
    VisualControls<Button>(Desktop).Single(b=>AutomationProperties.GetName(b)=="全局搜索").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if(failure!=null)throw failure;
   }finally{
    Repo.Tasks.RemoveAll(t=>t.S("task_id").StartsWith(prefix,StringComparison.Ordinal));
    Repo.Occurrences.RemoveAll(o=>o.S("task_id").StartsWith(prefix,StringComparison.Ordinal));
    Repo.Publish();Desktop.Navigate("today");
   }
  }
 }
}
