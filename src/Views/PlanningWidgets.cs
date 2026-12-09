using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Biandan {
 public sealed partial class WidgetView {
  static readonly string[] laneTitles={"重要且紧急","重要不紧急","紧急不重要","不重要不紧急"};
  static readonly string[] laneFills={"#FFF1E8","#EAF6FC","#FFF7DA","#EEF7E8"};
  static readonly string[] laneInk={"#A94727","#23698A","#916510","#3B7250"};

  Button AddWidgetTask(DateTime date){
   var button=U.IconButton("\uE710","新建待办",()=>new TaskEditor(this,repo,null,date).ShowDialog());
   button.IsEnabled=repo.CanWrite;
   AutomationProperties.SetName(button,"新建待办");
   return button;
  }

  FrameworkElement ProgressWidget(){
   var items=repo.Items().Where(item=>!item.Abandoned&&(item.OnDate(J.Today)||item.Overdue)).ToList();
   int done=items.Count(item=>item.Completed);
   var panel=U.Stack();
   var header=U.Grid("*,Auto");
   U.Place(header,U.Text("今日完成  "+DateTime.Today.ToString("M 月 d 日"),13,"#6E5638",true));
   U.Place(header,AddWidgetTask(DateTime.Today),1);
   panel.Children.Add(header);
   panel.Children.Add(ProgressRing(done,items.Count));
   U.Gap(panel,7);
   foreach(var item in items.Where(task=>!task.Completed).OrderByDescending(task=>task.Task.B("important")).Take(2))
    panel.Children.Add(Row(item));
   if(items.Count==done)panel.Children.Add(U.Text(done==0?"今天没有待办":"今天的待办已完成",12,"#7B6548"));
   return panel;
  }

  static FrameworkElement ProgressRing(int done,int total){
   const double radius=42, center=48;
   var ring=new Grid{Width=96,Height=96,HorizontalAlignment=HorizontalAlignment.Center};
   ring.Children.Add(new Ellipse{Width=84,Height=84,Stroke=U.C("#F5E5C5"),StrokeThickness=6});
   double fraction=total==0?0:(double)done/total;
   if(fraction>=1)ring.Children.Add(new Ellipse{Width=84,Height=84,Stroke=U.C("#C88A20"),StrokeThickness=6});
   else if(fraction>0){
    double angle=fraction*Math.PI*2;
    var arc=new ArcSegment(new Point(center+radius*Math.Sin(angle),center-radius*Math.Cos(angle)),new Size(radius,radius),0,fraction>.5,SweepDirection.Clockwise,true);
    var figure=new PathFigure{StartPoint=new Point(center,center-radius)};
    figure.Segments.Add(arc);
    var geometry=new PathGeometry();
    geometry.Figures.Add(figure);
    ring.Children.Add(new Path{Data=geometry,Stroke=U.C("#C88A20"),StrokeThickness=6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
   }
   var count=U.Text(done+" / "+total,21,"#513D24",true);
   count.HorizontalAlignment=HorizontalAlignment.Center;
   count.VerticalAlignment=VerticalAlignment.Center;
   ring.Children.Add(count);
   AutomationProperties.SetName(ring,"今日已完成 "+done+" 项，共 "+total+" 项");
   return ring;
  }

  FrameworkElement QuadrantWidget(){
   var tasks=WidgetTasks(DateTime.Today,DateTime.Today.AddDays(6)).Where(item=>!item.Completed).ToLookup(MainView.Quadrant);
   var panel=U.Stack();
   var heading=U.Grid("*,Auto");
   U.Place(heading,U.Text("近 7 天待办",13,"#6E5638",true));
   U.Place(heading,AddWidgetTask(DateTime.Today),1);
   panel.Children.Add(heading);
   var layout=U.Grid("*,8,*","Auto,8,Auto");
   for(int i=0;i<4;i++){
    var cells=U.Stack();
    cells.Children.Add(U.Text(laneTitles[i]+"  "+tasks[i].Count()+" 项",11,laneInk[i],true));
    foreach(var task in tasks[i].Take(2))cells.Children.Add(Row(task));
    var card=U.Card(cells,laneFills[i],10,new Thickness(9,7,9,8));
    card.MinHeight=104;
    U.Place(layout,card,(i%2)*2,(i/2)*2);
   }
   panel.Children.Add(layout);
   return panel;
  }

  IEnumerable<TaskItem> WidgetTasks(DateTime first,DateTime last){
   var start=J.Date(first);
   var end=J.Date(last);
   return repo.Items().Where(item=>!item.Abandoned&&!item.Undated&&
    string.CompareOrdinal(item.Start,end)<=0&&string.CompareOrdinal(item.End,start)>=0);
  }

  FrameworkElement WeekWidget(){
   DateTime start=MainView.WeekStart(selected),end=start.AddDays(6);
   var panel=U.Stack();
   var heading=U.Grid("*,Auto,Auto,Auto");
   U.Place(heading,U.Text(start.ToString("M 月 d 日")+" – "+end.ToString("M 月 d 日"),13,"#6E5638",true));
   U.Place(heading,U.IconButton("\uE76B","上周",()=>{selected=selected.AddDays(-7);Render();}),1);
   U.Place(heading,U.IconButton("\uE76C","下周",()=>{selected=selected.AddDays(7);Render();}),2);
   U.Place(heading,AddWidgetTask(selected),3);
   panel.Children.Add(heading);
   U.Gap(panel,10);
   var days=U.Grid("*,*,*,*,*,*,*");
   for(int i=0;i<7;i++){
    DateTime day=start.AddDays(i);
    var label=U.Text(day.ToString("M/d"),11,day==DateTime.Today?"#8D560B":"#7B6548",day==DateTime.Today);
    label.HorizontalAlignment=HorizontalAlignment.Center;
    U.Place(days,label,i);
   }
   panel.Children.Add(days);
   U.Gap(panel,6);
   var tasks=WidgetTasks(start,end).OrderBy(item=>item.Completed).ThenBy(item=>item.Start).ThenBy(item=>item.Time).ToList();
   foreach(var task in tasks.Take(5)){
    var band=U.Grid("*,*,*,*,*,*,*");
    var item=task;
    int first=Enumerable.Range(0,7).First(day=>item.OnDate(J.Date(start.AddDays(day))));
    int last=Enumerable.Range(first,7-first).Last(day=>item.OnDate(J.Date(start.AddDays(day))));
    var bar=U.Button("",()=>new TaskDetail(this,repo,item).ShowDialog(),"Secondary");
    bar.Content=U.Text(item.Title,10,"#6E5638");
    bar.FontSize=10;bar.Padding=new Thickness(4,2,4,2);bar.MinHeight=25;
    bar.Margin=new Thickness(1,0,1,4);
    bar.Background=U.C(item.Completed?"#FCFAF4":"#FFF3DB");
    bar.ToolTip=item.Title;
    AutomationProperties.SetName(bar,"本周日程："+item.Title);
    U.Place(band,bar,first,0,last-first+1);
    panel.Children.Add(band);
   }
   if(tasks.Count==0)panel.Children.Add(U.Text("本周没有日程",12,"#7B6548"));
   if(tasks.Count>5)panel.Children.Add(U.Text("另外还有 "+(tasks.Count-5)+" 项",11,"#7B6548"));
   return panel;
  }
 }
}
