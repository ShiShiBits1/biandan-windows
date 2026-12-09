using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Biandan {
 public sealed partial class MainView {
  bool calendarYear;

  void SetCalendarYear(){
   if(calendarYear)return;
   calendarYear=true;
   app.Preferences.Set("calendarYear",true);
   RenderPage();
  }

  void OpenYearDate(DateTime date){
   calendarDate=calendarMonth=date;
   SetCalendarWeek(false);
  }

  void RenderCalendarYear(){
   int year=calendarDate.Year;
   subtitle.Text=year+" 年";

   var frame=U.Grid("*","Auto,*");
   var toolbar=U.Grid("*,Auto");
   U.Place(toolbar,CalendarModes());
   var navigation=U.Stack(true);
   var previous=PlanningPalette.Icon("\uE76B","上一年",()=>MoveCalendarYear(year-1));
   var next=PlanningPalette.Icon("\uE76C","下一年",()=>MoveCalendarYear(year+1));
   previous.IsEnabled=year>2;
   next.IsEnabled=year<9998;
   navigation.Children.Add(previous);
   navigation.Children.Add(next);
   navigation.Children.Add(PlanningPalette.Button("今年",()=>{calendarDate=DateTime.Today;RenderPage();},true));
   U.Place(toolbar,navigation,1);
   toolbar.Margin=new Thickness(0,0,0,13);
   U.Place(frame,toolbar);

   var months=U.Grid("*,10,*,10,*","Auto,Auto,Auto,Auto");
   for(int index=0;index<12;index++){
    var month=new DateTime(year,index+1,1);
    var calendar=new MonthCalendar(repo,month,calendarDate,OpenYearDate,true,true);
    AutomationProperties.SetName(calendar,month.ToString("yyyy 年 M 月"));
    var card=U.Card(calendar,"#FFFDF8",14,new Thickness(11,8,11,9));
    card.Margin=new Thickness(0,0,0,10);
    U.Place(months,card,(index%3)*2,index/3);
   }
   var scrolling=new ScrollViewer{Content=months,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   PlanningPalette.StyleScrollbars(scrolling);
   U.Place(frame,scrolling,0,1);
   body.Content=frame;
  }

  void MoveCalendarYear(int year){
   calendarDate=new DateTime(year,1,1);
   RenderPage();
  }
 }
}
