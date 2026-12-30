using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using MusicVault;

namespace MusicVault{
 public sealed class MockCredentialHandler:HttpMessageHandler{
  public static int Requests;
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token){
   Requests++;
   if(r.RequestUri.Host=="offline.invalid")throw new HttpRequestException("simulated offline");
   string wanted=Convert.ToBase64String(Encoding.UTF8.GetBytes("synthetic-user:synthetic-pass"));
   var code=r.RequestUri.Host=="credential-ok.invalid"&&r.Headers.Authorization!=null&&r.Headers.Authorization.Parameter==wanted?(HttpStatusCode)207:HttpStatusCode.Unauthorized;
   return Task.FromResult(new HttpResponseMessage(code){Content=new StringContent("<d:multistatus xmlns:d='DAV:'></d:multistatus>",Encoding.UTF8,"application/xml")});
  }
 }
 public static class MockCredentialUiTest{
  static int checks;
  static void Check(bool b,string message){if(!b)throw new ApplicationException(message);checks++;}
  static T Find<T>(AppUI app,string id) where T:class{return (T)app.Window.FindName(id);}
  static void Pump(int ms){DispatcherFrame frame=new DispatcherFrame();var timer=new DispatcherTimer(DispatcherPriority.Background);timer.Interval=TimeSpan.FromMilliseconds(ms);timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);}
  static void Wait(AppUI app){DateTime until=DateTime.UtcNow.AddSeconds(6);while(!Find<Button>(app,"Connect").IsEnabled&&DateTime.UtcNow<until)Pump(50);Pump(50);Check(Find<Button>(app,"Connect").IsEnabled,"connection action completes");}
  static void Click(AppUI app,string id){Find<Button>(app,id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
  static void Fields(AppUI ui,string url,string pass){Find<TextBox>(ui,"Url").Text=url;Find<TextBox>(ui,"User").Text="synthetic-user";Find<PasswordBox>(ui,"Password").Password=pass;}
  [STAThread] public static int Main(string[] args){
   if(Directory.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"isolated-ui-profile")))throw new IOException("use fresh isolated test project");
   AppUI ui=null;
   try{
    new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
    ui=new AppUI(false);Fields(ui,"https://credential-ok.invalid/Music/","synthetic-pass");Click(ui,"Connect");Wait(ui);
    Check(Account.Load()!=null&&Account.Load().Password=="synthetic-pass","UI Connect saves active DPAPI");Check(Find<PasswordBox>(ui,"Password").Password=="","password field cleared");
    ui.Window.Close();ui=new AppUI(false);
    Check(Find<TextBox>(ui,"Url").Text=="https://credential-ok.invalid/Music/","reopened URL restored");Check(Find<PasswordBox>(ui,"Password").Password=="","reopened password hidden");
    Click(ui,"NavSettings");Check(Find<TextBlock>(ui,"CredentialHint").Text.Contains("已 DPAPI 加密保存"),"saved reuse hint");int before=MockCredentialHandler.Requests;Click(ui,"Connect");Wait(ui);Check(MockCredentialHandler.Requests>before,"same identity blank password actually connects via mock auth");
    Fields(ui,"https://credential-ok.invalid/Other/","");before=MockCredentialHandler.Requests;Click(ui,"Connect");Pump(100);Check(MockCredentialHandler.Requests==before,"different URL blank blocked, no old password sent");
    Fields(ui,"https://offline.invalid/Music/","new-synthetic-pass");Click(ui,"Connect");Wait(ui);Check(Account.Load().Url=="https://credential-ok.invalid/Music/"&&Account.Load().Password=="synthetic-pass","failed candidate did not replace verified profile");Check(Account.LoadPending().Url=="https://offline.invalid/Music/","offline candidate saved pending");
    ui.Window.Close();ui=new AppUI(false);Check(Find<TextBox>(ui,"Url").Text=="https://credential-ok.invalid/Music/","restart prefers verified connection");
    ui.Window.Close();ui=null;Account.Clear();
    ui=new AppUI(false);Fields(ui,"https://offline.invalid/Music/","first-synthetic-pass");Click(ui,"Connect");Wait(ui);Check(Account.Load()==null&&Account.LoadPending().Password=="first-synthetic-pass","first offline pending only");
    ui.Window.Close();ui=new AppUI(false);Check(Find<TextBox>(ui,"Url").Text=="https://offline.invalid/Music/","restart restores first offline pending URL");Click(ui,"NavSettings");Check(Find<TextBlock>(ui,"CredentialHint").Text.Contains("待验证"),"pending clearly distinguished");
    Console.WriteLine(checks+" actual WPF UI connection/DPAPI persistence/restart/mock checks passed; network blocked by test interceptor.");return 0;
   }catch(Exception e){Console.WriteLine(e.GetType().Name+": "+e.Message);return 1;}finally{if(ui!=null)ui.Window.Close();Account.Clear();}
  }
 }
}
