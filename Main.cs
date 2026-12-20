using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Net;
using Timer=System.Windows.Forms.Timer;

namespace CrifikPlaydeck {
partial class MainWindow:Surface {
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,int a,int b);
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 const int W=1120,H=726;
 float zoom=1;
 Config cfg;
 string Tr(string ru,string en){return cfg.English?en:ru;}
 string cpu=Hardware.CPU(),gpu=Hardware.GPU(),notice="",update="",waiting="";
 long waitTill;
 bool scanning,checking,readBusy,closing,hudAuto,hotkey;
 int tab,scroll,hover=-1,filter,dirty,appOffset;
 string query="";
 TextBox search=new TextBox();
 Entry selected;
 List<Entry> games=new List<Entry>();
 List<Running> active=new List<Running>();
 HashSet<string> sessions=new HashSet<string>();
 Dictionary<string,int> sessionTime=new Dictionary<string,int>();
 List<Tuple<Rectangle,Action>> targets=new List<Tuple<Rectangle,Action>>();
 Queue<int>[] history={new Queue<int>(),new Queue<int>(),new Queue<int>(),new Queue<int>()};
 Timer tick=new Timer{Interval=1000},ani=new Timer{Interval=22},clear=new Timer{Interval=4500};
 Stopwatch clock=Stopwatch.StartNew(),transition=new Stopwatch();
 long lastTick,lastPoll=-10000,lastRead=-10000,lastCheck;
 float phase=1;
 Watcher watcher=new Watcher();
 Sensors sensors=new Sensors();
 Meter meter=new Meter();
 Images art=new Images();
 NotifyIcon tray;Hud hud=new Hud();
 ReleaseUpdate pending;
 int updateId;
 public MainWindow(Config settings){
  cfg=settings;SetColors();
  Text="Crifik Playdeck";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);FormBorderStyle=FormBorderStyle.None;
  var area=Screen.PrimaryScreen.WorkingArea;
  zoom=Math.Min(1f,Math.Min((area.Width-12f)/W,(area.Height-12f)/H));
  ClientSize=new Size((int)(W*zoom),(int)(H*zoom));StartPosition=FormStartPosition.CenterScreen;
  BackColor=bg;DoubleBuffered=true;KeyPreview=true;
  search.Visible=false;search.BackColor=panel;search.ForeColor=light;search.BorderStyle=BorderStyle.None;
  search.Font=new Font("Segoe UI",15*zoom,GraphicsUnit.Pixel);search.SetBounds((int)(286*zoom),(int)(106*zoom),(int)(237*zoom),(int)(24*zoom));
  search.TextChanged+=delegate{query=search.Text.Trim();scroll=0;Invalidate();};Controls.Add(search);
  Shown+=delegate{
   tray=new NotifyIcon{Icon=Icon,Text="Crifik Playdeck",Visible=true};
   tray.DoubleClick+=delegate{Wake();};MenuText();hotkey=RegisterHotKey(Handle,777,0x4006,0x4F);
   Scan();tick.Start();RefreshData();if(cfg.Update)Check();
  };
  tick.Tick+=delegate{RefreshData();};
  ani.Tick+=delegate{phase=Math.Min(1,transition.ElapsedMilliseconds/310f);if(phase>=1||!Visible||WindowState==FormWindowState.Minimized){ani.Stop();phase=1;}Invalidate();};
  clear.Tick+=delegate{notice="";clear.Stop();Invalidate();};
  MouseMove+=(s,e)=>{int i=Pick(e.Location);if(i!=hover){hover=i;Cursor=i>=0?Cursors.Hand:Cursors.Default;Invalidate();}};
  MouseLeave+=delegate{hover=-1;Invalidate();};
  MouseDown+=(s,e)=>{
   if(e.Button!=MouseButtons.Left)return;
   int i=Pick(e.Location);
   if(i>=0){var a=targets[i].Item2;hover=-1;try{a();}catch(Exception ex){Note(ex.Message);}Invalidate();}
   else if(e.Y<78*zoom){ReleaseCapture();SendMessage(Handle,161,2,0);}
  };
  MouseWheel+=(s,e)=>{int dir=Math.Sign(e.Delta);if(tab==1)scroll-=dir*4;if(tab==2)scroll-=dir;if(tab==3)appOffset-=dir;Invalidate();};
  KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){if(search.Text!="")search.Clear();else if(tab!=0)Go(0);else MinimizeTray();e.SuppressKeyPress=true;}
   if(e.Control&&e.KeyCode==Keys.F){Go(1);search.Focus();e.SuppressKeyPress=true;}};
  FormClosing+=delegate{closing=true;tick.Stop();watcher.Restore();Save();};
  FormClosed+=delegate{
   if(hotkey)UnregisterHotKey(Handle,777);if(tray!=null)tray.Dispose();
   hud.Dispose();art.Dispose();tick.Dispose();ani.Dispose();clear.Dispose();
   if(!readBusy)sensors.Dispose();
   if(pending!=null)try{pending.Install(Application.ExecutablePath);}catch(Exception e){MessageBox.Show(Tr("Обновление не установлено. ","Update failed. ")+e.Message,Text);}
  };
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312&&m.WParam.ToInt32()==777){ToggleHud();return;}
  base.WndProc(ref m);
 }
 void MenuText(){
  if(tray==null)return;var m=new ContextMenuStrip();
  m.Items.Add(Tr("Открыть","Open"),null,delegate{Wake();});
  m.Items.Add(Tr("Оверлей","Overlay"),null,delegate{ToggleHud();});
  m.Items.Add(Tr("Выйти","Quit"),null,delegate{Close();});
  var old=tray.ContextMenuStrip;tray.ContextMenuStrip=m;if(old!=null)old.Dispose();
 }
 public void MinimizeTray(){Hide();art.Dispose();apps.Clear();ani.Stop();phase=1;}
 public void Wake(){if(tab==3)LoadApps();Show();WindowState=FormWindowState.Normal;Activate();lastRead=-10000;Animate();}
 void SetColors(){
  Theme(cfg.Theme);
  if(cfg.RGB!=0){accent=C(cfg.RGB);deep=Color.FromArgb(accent.R/2,accent.G/2,accent.B/2);}
 }
 void CustomColor(){
  using(var box=new ColorDialog{FullOpen=true,Color=accent}){
   if(box.ShowDialog()!=DialogResult.OK)return;
   Color c=box.Color;
   if(c.R*299+c.G*587+c.B*114<115000)c=Color.FromArgb(120+c.R/2,120+c.G/2,120+c.B/2);
   cfg.RGB=c.ToArgb();SetColors();PlaceHud();Save();Animate();
  }
 }
 void PlaceHud(){hud.Place(Screen.FromHandle(Handle).Bounds,cfg.Position,cfg.Theme,accent);hud.Data=meter;hud.Invalidate();}
 void ToggleHud(){hudAuto=false;if(hud.Visible)hud.Hide();else{PlaceHud();hud.Show();lastRead=-10000;}Invalidate();}
 void Post(Action a){try{if(!closing)BeginInvoke(new Action(()=>{if(!closing)a();}));}catch(InvalidOperationException){}}
 void Note(string s){notice=s;clear.Stop();clear.Start();Invalidate();}
 void Save(){if(!cfg.Save()&&!closing)Note(Tr("Не удалось сохранить настройки","Settings could not be saved"));dirty=0;}
 void Animate(){phase=1;if(cfg.Motion&&Visible){phase=0;transition.Restart();ani.Start();}Invalidate();}
 void Go(int i){tab=i;hover=-1;scroll=appOffset=0;search.Visible=i==1;if(i==3)LoadApps();Animate();}
 void Scan(){
  if(scanning)return;scanning=true;var added=cfg.Added.ToArray();
  Task.Run(()=>{try{var found=Catalog.Scan(added);Post(()=>{scanning=false;LoadList(found);Animate();});}
  catch(Exception e){Post(()=>{scanning=false;Note(e.Message);});}});
 }
 void LoadList(List<Entry> found){
  games=found.OrderByDescending(x=>cfg.Of(x.Id).Star).ThenByDescending(x=>cfg.Of(x.Id).Last).ThenByDescending(x=>x.Played).ThenBy(x=>x.Title).ToList();
  var visible=games.Where(x=>!cfg.Of(x.Id).Hidden);
  selected=visible.FirstOrDefault(x=>x.Id==cfg.Selected)??visible.FirstOrDefault();watcher.Clear();lastPoll=-10000;
 }
 void SelectGame(Entry game){cfg.Selected=game.Id;selected=game;Save();Go(0);}
 void Add(){
  using(var f=new OpenFileDialog{Filter="Windows EXE|*.exe",CheckFileExists=true}){
   if(f.ShowDialog()!=DialogResult.OK)return;
   var e=Entry.Manual(f.FileName);
   if(f.FileName.Equals(Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return;
   var installed=games.FirstOrDefault(x=>x.Matches(f.FileName));
   if(installed!=null)e=installed;else if(!cfg.Added.Contains(f.FileName))cfg.Added.Add(f.FileName);
   cfg.Of(e.Id).Hidden=false;cfg.Selected=e.Id;Save();Go(0);Scan();
  }
 }
 void Cover(){
  using(var f=new OpenFileDialog{Filter="PNG, JPEG|*.jpg;*.jpeg;*.png"}){
   if(f.ShowDialog()!=DialogResult.OK)return;
   if(art.Load(f.FileName,240,120)==null){Note(Tr("Ошибка изображения","Invalid image"));return;}
   cfg.Of(selected.Id).Custom=f.FileName;Save();Animate();
  }
 }
 string Profile(int i){return i==1?Tr("Производительность","Performance"):i==2?Tr("Эко","Eco"):Tr("Баланс","Balanced");}
 void Mode(){
  var menu=new ContextMenuStrip();
  for(int j=0;j<3;j++){int i=j;var item=new ToolStripMenuItem(Profile(i)+"   ·   "+new[]{Tr("Без изменений","Unchanged"),Tr("Выше обычного","Above normal"),Tr("Ниже обычного","Below normal")}[i]){Checked=cfg.Of(selected.Id).Profile==i};
   item.Click+=delegate{cfg.Of(selected.Id).Profile=i;cfg.Enabled=true;Apply();Save();Animate();};menu.Items.Add(item);}
  menu.Closed+=delegate{menu.Dispose();};menu.Show(Cursor.Position);
 }
 void More(){
  var menu=new ContextMenuStrip();var r=cfg.Of(selected.Id);
  menu.Items.Add(Tr("Выбрать обложку…","Choose cover…"),null,delegate{Cover();});
  if(r.Custom!=null)menu.Items.Add(Tr("Вернуть обложку","Reset cover"),null,delegate{r.Custom=null;Save();Invalidate();});
  menu.Items.Add(Tr("Открыть папку","Open folder"),null,delegate{try{Process.Start("explorer.exe","\""+selected.Folder+"\"");}catch(Exception e){Note(e.Message);}});
  menu.Items.Add(Tr("Скрыть из библиотеки","Hide from library"),null,delegate{r.Hidden=true;Save();LoadList(games);Go(1);});
  menu.Closed+=delegate{menu.Dispose();};menu.Show(Cursor.Position);
 }
 void Launch(){
  if(selected==null){Add();return;}
  if(sessions.Contains(selected.Id)||waiting==selected.Id)return;
  selected.Launch();waiting=selected.Id;waitTill=clock.ElapsedMilliseconds+90000;lastPoll=-10000;
  Note(Tr("Ожидаем запуск игры…","Waiting for the game…"));
 }
 void Apply(){
  if(!watcher.Apply(active,x=>cfg.Enabled?cfg.Of(x.Id).Profile:0))
   if(!profileWarning){Note(Tr("Игра не разрешила изменить приоритет","The game refused the priority change"));profileWarning=true;}
 }
 bool profileWarning;
 void Detect(){
  var visible=games.Where(x=>!cfg.Of(x.Id).Hidden).ToArray();
  active=watcher.Poll(visible);
  var now=new HashSet<string>(active.Select(x=>x.Game.Id));
  foreach(var id in now.Where(x=>!sessions.Contains(x))){
   sessionTime[id]=0;cfg.Of(id).Last=DateTime.UtcNow.Ticks;dirty++;
   if(waiting==id){waiting="";if(cfg.AutoHide)MinimizeTray();}
  }
  if(now.Count>0&&sessions.Count==0&&cfg.AutoHud&&!hud.Visible){ToggleHud();hudAuto=true;}
  if(now.Count==0&&sessions.Count>0){if(hudAuto)ToggleHud();Save();profileWarning=false;}
  if(!now.SetEquals(sessions))Invalidate();
  sessions=now;Apply();
 }
 void RefreshData(){
  long now=clock.ElapsedMilliseconds;int dt=(int)((now-lastTick)/1000);
  if(dt>0){
   lastTick+=dt*1000;
   if(dt<=10&&sessions.Count>0){
    foreach(var id in sessions){sessionTime[id]+=dt;cfg.AddTime(id,DateTime.Now,dt);}
    dirty+=dt;if(dirty>=60)Save();
   }
  }
  if(waiting!=""&&now>waitTill){waiting="";Note(Tr("Процесс игры не найден","Game process not detected"));}
  if(now-lastPoll>=(waiting!=""?1800:4900)&&!scanning){lastPoll=now;Detect();}
  bool window=Visible&&WindowState!=FormWindowState.Minimized;
  if((window&&(tab==0||tab==4)||hud.Visible)&&!readBusy&&now-lastRead>=1900){
   lastRead=now;readBusy=true;
   Task.Run(()=>{Meter m;try{m=sensors.Read();}catch{m=new Meter();}
    Post(()=>{readBusy=false;UpdateMeter(m);if(window&&tab==0&&phase>=1&&targets.Count>0)Invalidate(new Rectangle((int)(226*zoom),(int)(354*zoom),(int)(875*zoom),(int)(115*zoom)));
    else if(window&&(tab==0||tab==4))Invalidate();if(hud.Visible){hud.Data=m;hud.Play=sessions.Count==0?"":Time(sessionTime[sessions.First()]);hud.Invalidate();}});
   });
  }
  if(window&&(tab==2||tab==0)&&sessions.Count>0&&now/1000%10==0)Invalidate();
  if(cfg.Update&&now-lastCheck>28800000)Check();
 }
 void UpdateMeter(Meter m){
  meter=m;if(!string.IsNullOrEmpty(m.Device))gpu=m.Device;
  int i=0;foreach(int n in new[]{m.CPU,m.GPU,m.RAM,m.Hot}){
   var q=history[i++];if(n<0)continue;q.Enqueue(n);if(q.Count>36)q.Dequeue();
  }
 }
 static byte[] Get(string url,int max){
  for(int i=0;i<5;i++){
   var req=(HttpWebRequest)WebRequest.Create(url);req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=18000;req.UserAgent="CrifikPlaydeck/"+ReleaseUpdate.Display;
   using(var res=(HttpWebResponse)req.GetResponse()){
    if(res.StatusCode==HttpStatusCode.OK){
     using(var ms=new MemoryStream())using(var stream=res.GetResponseStream()){
      var buf=new byte[32768];int n;while((n=stream.Read(buf,0,buf.Length))>0){if(ms.Length+n>max)throw new IOException();ms.Write(buf,0,n);}return ms.ToArray();
     }
    }
    var dest=new Uri(req.RequestUri,res.Headers["Location"]);
    if(dest.Scheme!="https"||!(dest.Host=="github.com"||dest.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))throw new IOException();
    url=dest.AbsoluteUri;
   }
  }
  throw new IOException();
 }
 void Check(){
  if(checking||pending!=null)return;
  int serial=++updateId;lastCheck=clock.ElapsedMilliseconds;checking=true;
  Task.Run(()=>{ReleaseUpdate u=null;bool failed=false;try{u=ReleaseUpdate.Fetch(Get);}catch{failed=true;}
   Post(()=>{if(serial!=updateId)return;checking=false;pending=u;update=failed?"error":u==null?"ok":"ready";
    if(u!=null)tray.ShowBalloonTip(4500,Text,Tr("Новая версия установится при выходе","Update will install on exit"),ToolTipIcon.Info);
    Invalidate();});
  });
 }
 [STAThread]static void Main(){
  SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  bool first;
  using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Crifik.CrifikPlaydeck.UI",out first)){
   if(!first){ev.Set();return;}
   using(var win=new MainWindow(Config.Read())){
    var reg=ThreadPool.RegisterWaitForSingleObject(ev,(s,t)=>win.Post(win.Wake),null,-1,false);
    Application.Run(win);reg.Unregister(null);
   }
  }
 }
}
}
