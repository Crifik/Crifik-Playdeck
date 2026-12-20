using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CrifikPlaydeck {
partial class MainWindow {
 int Pick(Point pt){return targets.FindLastIndex(a=>a.Item1.Contains((int)(pt.X/zoom),(int)(pt.Y/zoom)));}
 bool Hit(int x,int y,int w,int h,Action a){if(a==null)return false;targets.Add(Tuple.Create(new Rectangle(x,y,w,h),a));return targets.Count-1==hover;}
 void Button(string label,int x,int y,int w,int h,Action a,bool main=false,string glyph=null){
  bool over=Hit(x,y,w,h,a);
  Box(x,y,w,h,10,main?(over?light:accent):over?C(0x32354a):C(0x212433),main?accent:edge);
  Color fg=main?bg:a==null?muted:light;if(glyph!=null)Glyph(glyph,x+22,y+h/2,fg,16);
  T(label,x+(glyph==null?0:19),y+h/2-1,w-(glyph==null?0:19),14,fg,true,1);
 }
 void IconBtn(string icon,int x,int y,Action a,bool on=false){
  bool hi=Hit(x,y,36,36,a);
  Box(x,y,36,36,10,hi?deep:A(bg,190),hi?accent:A(light,45));Glyph(icon,x+18,y+18,on?accent:light,16);
 }
 string Time(long seconds){
  if(seconds<60)return seconds+Tr(" с"," s");
  if(seconds<3600)return seconds/60+Tr(" мин"," min");
  return seconds/3600+Tr(" ч "," h ")+(seconds/60%60)+Tr(" мин"," min");
 }
 void Side(){
  using(var b=new SolidBrush(C(0x10111c)))g.FillRectangle(b,0,0,206,H);
  L(205,0,205,H,edge);
  Glow(60,26,125,A(deep,39));g.DrawIcon(Icon,new Rectangle(20,21,42,42));
  T("CRIFIK",70,31,117,13,light,true);T("PLAYDECK",69,50,128,19,accent,true);
  T(Tr("МЕНЮ","MENU"),25,105,154,11,muted,true);
  string[] names={Tr("Главная","Home"),Tr("Библиотека","Library"),Tr("Статистика","Play time"),Tr("Приложения","Apps"),Tr("Система","Hardware"),Tr("Настройки","Settings")};
  string[] icons={"\uE80F","\uECA5","\uE9D2","\uE71D","\uE950","\uE713"};
  for(int j=0;j<names.Length;j++){
   int i=j,y=126+i*52;
   bool hi=Hit(13,y,179,44,()=>Go(i));
   if(tab==i||hi)Box(13,y,179,44,11,tab==i?A(accent,34):panel,tab==i?A(accent,53):edge);
   if(tab==i)L(14,y+13,14,y+31,accent,3);
   Glyph(icons[i],39,y+22,tab==i?accent:hi?light:sub,18);
   T(names[i],59,y+21,128,15,tab==i?light:hi?light:sub,tab==i);
  }
  int top=H-200;
  bool h=Hit(16,top,174,79,ToggleHud);
  Box(16,top,174,79,13,h?edge:panel,h?accent:edge);
  Glyph("\uE7F4",40,top+23,hud.Visible?mint:accent,17);T(Tr("Оверлей","Overlay"),56,top+22,103,14,light,true);Dot(170,top+23,4,hud.Visible?mint:muted);
  T(hotkey?"Ctrl + Shift + O":Tr("Нажмите здесь","Click to toggle"),31,top+52,142,13,sub);
  L(22,H-94,183,H-94,edge);
  Dot(32,H-60,4,sessions.Count>0?mint:accent);
  T(sessions.Count>0?Tr("В игре","Playing"):Tr("Готов к игре","Ready to play"),46,H-61,145,14,light,true);
  T("Crifik Playdeck   /   "+ReleaseUpdate.Display,24,H-33,171,12,muted);
  T(names[tab],231,40,430,26,light,true);
  if(tab==0||tab==1){
   Button(Tr("Добавить игру","Add game"),758,21,165,39,Add,false,"\uE710");
   IconBtn("\uE72C",933,22,scanning?null:(Action)Scan,scanning);
  }
  bool over=Hit(987,19,46,43,MinimizeTray);L(1003,42,1016,42,over?accent:sub,2);
  over=Hit(1045,19,48,43,Close);L(1064,34,1076,46,over?pink:sub,2);L(1076,34,1064,46,over?pink:sub,2);
 }
 void Artwork(Entry e,int x,int y,int w,int h,bool hero,bool zoomIn){
  var r=new Rectangle(x,y,w,h);var state=g.Save();
  using(var p=Round(r,hero?20:13))g.SetClip(p,CombineMode.Intersect);
  string custom=cfg.Of(e.Id).Custom;
  var b=art.Load(custom,w,h)??art.Load(hero?e.Hero??e.Art:e.Art,w,h);
  if(b!=null){
   int d=zoomIn?4:0;
   if(d==0)g.DrawImageUnscaled(b,x,y);else g.DrawImage(b,x-d,y-d,w+2*d,h+2*d);
  }else{
   Color c=themes[(e.Id.GetHashCode()&0x7fffffff)%4];
   Grad(r,C(0x111429),deep,18);Glow(x+w*3/4,y+h/2,h,A(c,200));
   for(int i=0;i<20;i++)L(x+w/3+i*21,y+h,x+w/3+i*21+h*.75f,y,A(light,31),2);
   Glyph("\uE7FC",x+w*3/4,y+h/2,light,29);
   if(!hero)T(e.Title,x+12,y+h/2,w*2/3,15,light,true);
  }
  if(hero){
   Grad(r,C(0x0d0e1a),A(bg,0),0);
   Grad(r,A(bg,0),A(bg,155),90);
   Glow(x+35,y+h,300,A(deep,75));
  }
  g.Restore(state);
 }
 void Card(Entry e,int x,int y,int w,int h){
  bool hi=Hit(x,y,w,h,()=>SelectGame(e));
  int up=hi&&cfg.Motion?3:0;y-=up;
  Box(x,y,w,h,14,hi?C(0x212339):panel,hi?accent:edge);
  Artwork(e,x+1,y+1,w-2,h-57,false,hi&&cfg.Motion);
  T(e.Title,x+10,y+h-38,w-20,14,light,true);
  T(e.Store,x+11,y+h-17,78,12,sub);
  var rec=cfg.Of(e.Id);bool run=sessions.Contains(e.Id);
  T(run?Tr("В игре","Playing"):Time(rec.Seconds),x+70,y+h-17,w-82,12,run?mint:sub,false,2);
  if(rec.Star||hi){
   bool ov=Hit(x+w-37,y+5,31,31,()=>{rec.Star=!rec.Star;Save();Invalidate();});
   Dot(x+w-21,y+21,14,A(bg,200));Glyph(rec.Star?"\uE735":"\uE734",x+w-21,y+21,ov||rec.Star?accent:light,14);
  }
 }
 void Chart(int x,int y,int w,int h,int index,Color col){
  int[] a=history[index].ToArray();if(a.Length==0)return;
  if(a.Length==1){Dot(x+w,y+h-(int)(h*Math.Min(100,a[0])/100f),3,col);return;}
  var pts=a.Select((v,i)=>new PointF(x+w-(a.Length-1-i)*w/(a.Length-1f),y+h-Math.Min(100,v)*h/100f)).ToArray();
  using(var p=new Pen(col,2){LineJoin=LineJoin.Round})
  using(var br=new LinearGradientBrush(new Rectangle(x,y,w,h+1),A(col,108),A(col,0),90)){
   g.FillPolygon(br,pts.Concat(new[]{new PointF(x+w,y+h),new PointF(pts[0].X,y+h)}).ToArray());g.DrawLines(p,pts);
  }
 }
 void Metrics(int top,bool partialPaint=false){
  int[] ns={meter.CPU,meter.GPU,meter.RAM,meter.Hot};
  var colors=new[]{accent,mint,C(0x60baff),C(0xff9a70)};
  for(int j=0;j<4;j++){
   int x=232+218*j;
   bool hi=partialPaint?(hover>=0&&hover<targets.Count&&targets[hover].Item1.X==x&&targets[hover].Item1.Y==top):Hit(x,top,206,102,()=>Go(4));var col=colors[j];
   Box(x,top,206,102,14,hi?C(0x1e2030):panel,hi?col:edge);
   Dot(x+19,top+21,4,col);
   T(new[]{"CPU","GPU","RAM",Tr("ТЕМП. GPU","GPU TEMP")}[j],x+30,top+20,166,12,sub,true);
   T(Val(ns[j],j==3?"°C":"%"),x+12,top+56,102,25,light,true);
   Chart(x+110,top+35,81,35,j,col);
   T(new[]{cpu,gpu,meter.Total>0?meter.Used.ToString("0.0")+" / "+meter.Total.ToString("0.0")+" GB":"—","CPU   "+Val(meter.Chip,"°C")}[j],x+14,top+84,181,12,sub);
  }
 }
 void HomePage(){
  var e=selected;
  if(e==null){
   Box(232,83,860,259,20,panel,edge);Glow(730,200,170,A(accent,45));
   T(scanning?Tr("Ищем игры…","Scanning…"):Tr("Добавьте первую игру","Add your first game"),256,174,812,26,light,true,1);
   Button(Tr("Выбрать EXE","Select EXE"),559,223,206,44,Add,true);
  }else{
   Artwork(e,232,83,860,259,true,false);
   var rec=cfg.Of(e.Id);
   Box(260,110,93,26,9,A(bg,180),A(light,50));Dot(276,123,3,mint);T(e.Store.ToUpperInvariant(),286,122,66,11,light,true);
   T(e.Title,255,177,798,e.Title.Length>38?22:e.Title.Length>24?29:39,light,true);
   Glyph("\uE823",270,220,sub,15);T(Time(rec.Seconds)+Tr("  в Crifik Playdeck","  in Crifik Playdeck"),284,219,480,14,light);
   bool playing=sessions.Contains(e.Id);
   Button(playing?Tr("В игре","Playing"):waiting==e.Id?Tr("Запуск…","Starting…"):Tr("Играть","Play"),260,265,157,49,playing||waiting==e.Id?null:(Action)Launch,true,"\uE768");
   Button(cfg.Enabled?Profile(rec.Profile):Tr("Без профиля","No profile"),428,265,215,49,Mode,false,"\uE9D9");
   IconBtn(rec.Star?"\uE735":"\uE734",1000,103,()=>{rec.Star=!rec.Star;Save();},rec.Star);
   IconBtn("\uE712",1045,103,More);
  }
  Metrics(360);
  T(Tr("Мои игры","My games"),231,496,302,20,light,true);
  bool h=Hit(917,473,175,46,()=>Go(1));
  T(Tr("Все игры","All games")+"  ("+games.Count(x=>!cfg.Of(x.Id).Hidden)+")    →",905,497,185,14,h?light:accent,true,2);
  int index=0;
  foreach(var game in games.Where(x=>x!=selected&&!cfg.Of(x.Id).Hidden).OrderByDescending(x=>cfg.Of(x.Id).Star).ThenByDescending(x=>cfg.Of(x.Id).Last).Take(4)){
   Card(game,232+218*index++,527,206,172);
  }
 }
 void LibraryPage(){
  Box(232,93,311,44,11,panel,edge);Glyph("\uE721",257,115,sub,17);
  T("Ctrl + F",438,75,92,11,muted,false,2);
  var filters=new[]{Tr("Все","All"),Tr("Избранное","Favorites"),"Steam","Epic",Tr("Вручную","Local")};
  int x=557;
  for(int j=0;j<5;j++){int i=j,w=new[]{67,134,96,81,117}[j];Button(filters[i],x,94,w,42,()=>{filter=i;scroll=0;},filter==i);x+=w+9;}
  var list=games.Where(e=>!cfg.Of(e.Id).Hidden&&(filter==0||filter==1&&cfg.Of(e.Id).Star||filter==2&&e.Store=="Steam"||filter==3&&e.Store=="Epic"||filter==4&&e.Store=="Local")&&e.Title.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).OrderByDescending(e=>cfg.Of(e.Id).Star).ThenBy(e=>e.Title).ToList();
  int max=Math.Max(0,((list.Count+3)/4-3)*4);scroll=Math.Min(max,Math.Max(0,scroll));
  for(int j=0;j<12&&j+scroll<list.Count;j++)Card(list[j+scroll],232+218*(j%4),157+174*(j/4),206,163);
  if(list.Count==0)T(Tr("Нет подходящих игр","No games found"),232,358,850,20,sub,true,1);
  if(max>0){
   int height=480*12/(max+12);L(1104,163,1104,642,edge,4);int top=163+(480-height)*scroll/max;L(1104,top,1104,top+height,accent,4);
  }
  T(Tr("Найдено: ","Found: ")+list.Count+"      /      "+Tr("Колесо мыши для прокрутки","Scroll with the mouse wheel"),232,694,545,12,sub);
  Button("↑",1000,678,40,32,()=>scroll-=12);Button("↓",1051,678,40,32,()=>scroll+=12);
 }

 void Stats(){
  var recs=cfg.Games.Values;
  T(cfg.Remember?Tr("История хранится на этом ПК","History saved on this device"):Tr("Только текущий запуск • сохранение выключено","This launch only • saving is off"),232,91,700,15,sub);
  Button(Tr("Очистить","Clear"),961,76,131,36,()=>{
   if(MessageBox.Show(Tr("Очистить игровое время и даты сеансов?","Clear play time and dates?"),Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   foreach(var r in recs){r.Last=r.Seconds=0;r.Days.Clear();}
   foreach(string id in sessions)sessionTime[id]=0;
   if(cfg.Remember&&!Config.Forget())Note(Tr("Не удалось удалить историю","History could not be removed"));Save();Invalidate();
  });
  Box(232,130,860,236,16,panel,edge);
  T(Tr("Всего в играх","Total play time"),253,162,210,15,sub);
  T(Time(recs.Sum(x=>x.Seconds)),250,211,235,27,light,true);
  T(Tr("Последние 7 дней","Last 7 days"),253,274,218,14,sub);
  long[] days=new long[7];long peak=1;
  for(int j=0;j<7;j++){
   var key=DateTime.Today.AddDays(j-6).ToString("yyyy-MM-dd");
   days[j]=recs.Sum(x=>x.Days.ContainsKey(key)?x.Days[key]:0);peak=Math.Max(peak,days[j]);
  }
  T(Time(days.Sum()),250,312,236,23,accent,true);
  for(int j=0;j<7;j++){
   int x=496+j*82,height=(int)(days[j]*125/peak);
   Box(x,156,52,157,9,bg,bg);
   if(height>=4)Box(x+4,307-height,44,height,Math.Min(6,height/2),j==6?mint:accent,panel);
   T(Time(days[j]),x-12,291-height,76,11,light,true,1);
   T(DateTime.Today.AddDays(j-6).ToString("dd.MM"),x-9,337,70,12,sub,false,1);
  }
  T(Tr("По играм","By game"),232,401,330,21,light,true);
  var list=games.Where(x=>cfg.Of(x.Id).Seconds>0).OrderByDescending(x=>cfg.Of(x.Id).Seconds).ToList();
  if(list.Count==0)T(Tr("Запустите игру, пока Crifik Playdeck открыт. Здесь появится игровое время.","Play while Crifik Playdeck is open to see your play time here."),232,512,860,16,sub,false,1);
  scroll=Math.Max(0,Math.Min(scroll,list.Count-4));
  for(int i=0;i<4&&i+scroll<list.Count;i++){
   var e=list[i+scroll];int y=432+i*66;var r=cfg.Of(e.Id);
   bool hi=Hit(232,y,860,57,()=>SelectGame(e));Box(232,y,860,57,11,panel,hi?accent:edge);
   T(e.Title,253,y+28,455,16,light,true);T(new DateTime(r.Last,DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy"),719,y+28,140,14,sub);
   T(Time(r.Seconds),876,y+28,190,16,mint,true,2);
  }
 }
 class AppItem{public int Id;public long Start,Bytes;public string Name;}
 List<AppItem> apps=new List<AppItem>();
 void LoadApps(){
  apps.Clear();
  int self=Process.GetCurrentProcess().Id;
  foreach(var p in Process.GetProcesses())using(p)try{
   if(p.Id==self||p.MainWindowHandle==IntPtr.Zero||string.IsNullOrEmpty(p.MainWindowTitle)||active.Any(x=>x.Id==p.Id))continue;
   if(new[]{"explorer","dwm","shellexperiencehost","applicationframehost","systemsettings","taskmgr","securityhealthsystray","searchhost","startmenuexperiencehost","winlogon","sihost","csrss","lockapp"}.Contains(p.ProcessName.ToLowerInvariant()))continue;
   apps.Add(new AppItem{Id=p.Id,Start=p.StartTime.ToUniversalTime().Ticks,Name=p.ProcessName,Bytes=p.WorkingSet64});
  }catch{}
  apps=apps.OrderByDescending(x=>x.Bytes).ToList();
 }
 void CloseApp(AppItem item){
  if(MessageBox.Show(Tr("Попросить приложение закрыться? Сначала сохраните свою работу.","Request a normal close? Save your work first.")+"\n\n"+item.Name+"  ·  PID "+item.Id,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  using(var p=new Running{Id=item.Id,Born=item.Start}.Open()){
   if(p.ProcessName!=item.Name||!p.CloseMainWindow())Note(Tr("Закройте приложение вручную","Close the app manually"));
   else Note(Tr("Запрос отправлен. Обновите список через несколько секунд.","Close requested. Refresh the list in a few seconds."));
  }
 }
 void AppsPage(){
  T(Tr("Открытые окна • память основного процесса","Open windows • main process memory"),232,98,620,16,sub);
  Button(Tr("Обновить","Refresh"),920,77,172,42,LoadApps,false,"\uE72C");
  T(Tr("ЗАКРЫТИЕ ТОЛЬКО С ПОДТВЕРЖДЕНИЕМ","CLOSE ONLY AFTER CONFIRMATION"),232,145,730,12,accent,true);
  appOffset=Math.Max(0,Math.Min(appOffset,apps.Count-8));
  for(int i=0;i<8&&appOffset+i<apps.Count;i++){
   var a=apps[appOffset+i];int y=171+i*62;
   Box(232,y,860,55,11,panel,edge);
   T(a.Name,252,y+26,340,16,light,true);T("PID "+a.Id,609,y+26,135,13,sub);
   T((a.Bytes/1048576)+" MB",746,y+26,144,14,mint,true,2);
   Button(Tr("Закрыть","Close"),933,y+9,143,36,()=>CloseApp(a));
  }
  if(apps.Count==0)T(Tr("Нет доступных окон","No available windows"),232,241,860,16,sub,false,1);
  T((apps.Count==0?0:appOffset+1)+" – "+Math.Min(apps.Count,appOffset+8)+"   /   "+apps.Count,232,690,500,13,muted);
  Button("↑",1000,673,40,32,()=>appOffset-=8);Button("↓",1051,673,40,32,()=>appOffset+=8);
 }
 void SystemPage(){
  Metrics(96);
  string[] titles={Tr("Процессор","Processor"),Tr("Видеокарта","Graphics adapter"),Tr("Оперативная память","Physical memory")};
  string[] detail={cpu,gpu,meter.Total>0?meter.Total.ToString("0.0")+" GB":"—"};
  string[] right={Val(meter.Chip,"°C"),Val(meter.Hot,"°C"),Val(meter.RAM,"%")};
  for(int i=0;i<3;i++){
   int y=222+i*100;Box(232,y,860,88,14,panel,edge);
   T(titles[i],255,y+24,680,14,sub);
   T(detail[i],254,y+56,689,18,light,true);
   T(right[i],935,y+43,130,22,mint,true,2);
  }
  T(Tr("О датчиках","Sensor sources"),233,553,740,19,light,true);
  T(Tr("Нагрузка и память • Windows, драйвер NVIDIA или мониторинг оборудования.","Usage and memory • Windows, NVIDIA driver or hardware monitoring software."),233,593,860,15,sub);
  T(Tr("Для температуры CPU запустите MSI Afterburner или LibreHardwareMonitor с датчиками.","For CPU temperature, run MSI Afterburner or LibreHardwareMonitor with sensors enabled."),233,623,860,15,sub);
  T(Tr("Прочерк означает, что показатель недоступен. При нескольких GPU показания могут различаться.","A dash means unavailable. Multiple GPUs may report different metrics."),233,653,860,14,muted);
 }
 void Toggle(int y,string label,bool value,Action action){
  bool over=Hit(232,y,860,46,()=>{action();Save();Invalidate();});
  Box(232,y,860,46,10,over?C(0x1d1f2e):panel,over?accent:edge);
  T(label,250,y+22,725,14,light,true);
  Box(1020,y+11,48,24,12,value?accent:edge,edge);
  Dot(value?1056:1032,y+23,8,value?bg:light);
 }
 void Preferences(){
  T(Tr("Цвет интерфейса","Accent color"),232,104,219,16,light,true);
  for(int j=0;j<themes.Length;j++){
   int i=j,x=465+48*i;
   bool hi=Hit(x-18,85,36,36,()=>{cfg.RGB=0;Theme(i);cfg.Theme=i;PlaceHud();Save();Animate();});
   if(hi||(cfg.Theme==i&&cfg.RGB==0))Dot(x,103,17,light);Dot(x,103,15,bg);Dot(x,103,12,themes[i]);
  }
  Button("RGB  +",653,83,104,40,CustomColor,cfg.RGB!=0);
  Button("Русский",827,83,128,40,()=>{cfg.English=false;MenuText();Save();Animate();},!cfg.English);
  Button("English",966,83,126,40,()=>{cfg.English=true;MenuText();Save();Animate();},cfg.English);
  Toggle(146,Tr("Анимации интерфейса","Interface animations"),cfg.Motion,()=>{cfg.Motion=!cfg.Motion;Animate();});
  Toggle(200,Tr("Применять профили приоритета игр","Apply game priority profiles"),cfg.Enabled,()=>{cfg.Enabled=!cfg.Enabled;Apply();});
  Toggle(254,Tr("Сворачивать в трей после запуска игры из библиотеки","Minimize to tray after launching a game"),cfg.AutoHide,()=>cfg.AutoHide=!cfg.AutoHide);
  Toggle(308,Tr("Включать оверлей при обнаружении игры","Automatically show overlay in games"),cfg.AutoHud,()=>cfg.AutoHud=!cfg.AutoHud);
  string[] corners={Tr("Сверху слева","Top left"),Tr("Сверху справа","Top right"),Tr("Снизу слева","Bottom left"),Tr("Снизу справа","Bottom right")};
  T(Tr("Положение оверлея","Overlay position"),236,385,306,15,sub);
  Button(corners[cfg.Position%4]+"   ›",852,365,240,40,()=>{cfg.Position=(cfg.Position+1)%4;PlaceHud();Save();});
  Toggle(419,Tr("Запоминать настройки, пути и историю игр только на этом ПК","Save settings, paths and play history on this device only"),cfg.Remember,()=>{
   if(cfg.Remember){
    if(MessageBox.Show(Tr("Удалить сохранённые настройки и историю с диска? В памяти они останутся до выхода.","Delete saved settings and history from disk? Current data stays in memory until exit."),Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    if(!Config.Forget()){Note(Tr("Не удалось очистить данные","Could not delete saved files"));return;}
   }
   cfg.Remember=!cfg.Remember;
  });
  Toggle(473,Tr("Автообновление с GitHub • при запуске и каждые 8 часов","Check GitHub at startup and every 8 hours"),cfg.Update,()=>{
   cfg.Update=!cfg.Update;if(cfg.Update)Check();else{pending=null;checking=false;updateId++;update="";}
  });
  T(Tr("Без сохранения все изменения действуют до выхода. Запрос к GitHub раскрывает ему IP подключения.","Without saving, changes last until exit. A GitHub request exposes your connection IP to GitHub."),234,542,862,13,sub);
  string state=checking?Tr("Проверяем…","Checking…"):pending!=null?Tr("Установка при выходе","Installs on exit"):update=="error"?Tr("Проверка не удалась","Update check failed"):update=="ok"?Tr("Актуальная версия","Up to date"):"";
  T("Crifik Playdeck   v"+ReleaseUpdate.Display+"    "+state,233,597,534,16,accent,true);
  Button(Tr("Проверить на GitHub","Check GitHub"),851,576,241,42,checking||pending!=null?null:(Action)Check);
  Button(Tr("Вернуть скрытые игры","Unhide all games"),232,644,236,43,()=>{foreach(var r in cfg.Games.Values)r.Hidden=false;Save();LoadList(games);Go(1);});
  Button("GitHub  ↗",851,644,241,43,()=>Process.Start(ReleaseUpdate.Repository));
 }
 protected override void OnPaint(PaintEventArgs e){
  Setup(e.Graphics);
  if(tab==0&&phase>=1&&e.ClipRectangle.Y>=350*zoom&&e.ClipRectangle.Bottom<=472*zoom&&e.ClipRectangle.X>=221*zoom&&targets.Count>0){
   g.ScaleTransform(zoom,zoom);
   using(var b=new SolidBrush(bg))g.FillRectangle(b,221,350,884,122);
   Metrics(360,true);return;
  }
  g.Clear(bg);g.ScaleTransform(zoom,zoom);targets.Clear();
  Side();g.TranslateTransform(0,(float)(11*Math.Pow(1-phase,3)));
  switch(tab){case 0:HomePage();break;case 1:LibraryPage();break;case 2:Stats();break;case 3:AppsPage();break;case 4:SystemPage();break;case 5:Preferences();break;}
  if(notice!=""){Box(259,640,806,49,12,C(0x26243c),accent);T(notice,273,663,776,14,light,true,1);}
  using(var p=new Pen(edge))g.DrawRectangle(p,0,0,W-1,H-1);
 }
}
}
