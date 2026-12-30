using System;
using System.IO;
using System.Text;
using System.Xml.Linq;
using System.Security.Cryptography;
using MusicVault;
public static class CredentialTest{
 static int checks;static void Check(bool b,string message){if(!b)throw new Exception(message);checks++;}
 static Account Make(string u,string p){return new Account{Url=u,User="synthetic@example.invalid",Password=p};}
 public static int Main(string[] args){
  if(args.Length!=1)throw new Exception("isolated test directory required");
  string dir=Path.GetFullPath(args[0]);if(!dir.Contains("isolated-credential-test-")||Directory.Exists(dir))throw new IOException("use new isolated test directory");
  Directory.CreateDirectory(dir);
  try{
   string u="https://example.invalid/Music/";var old=Make(u,"synthetic-old-1234");
   // Actual legacy format, encrypted using CurrentUser DPAPI, never production profile.
   string cp=Path.Combine(dir,"connection.xml");byte[] cipher=ProtectedData.Protect(Encoding.UTF8.GetBytes(old.Password),null,DataProtectionScope.CurrentUser);
   new XElement("connection",new XElement("url",u),new XElement("user",old.User),new XElement("password",Convert.ToBase64String(cipher))).Save(cp);
   var restored=Account.LoadAt(dir,false);Check(restored.Password==old.Password,"legacy upgrade load");Check(restored.Matches("https://EXAMPLE.invalid/Music","synthetic@example.invalid"),"same canonical identity blank reuse");Check(!restored.Matches("https://example.invalid/Other/","synthetic@example.invalid"),"changed path blocked");Check(!restored.Matches("https://other.invalid/Music/","synthetic@example.invalid"),"changed host blocked");Check(!restored.Matches(u,"other@example.invalid"),"changed account blocked");
   var pending=Make("https://example.invalid/Other/","synthetic-pending-5678");pending.SaveAt(dir,true);
   Check(Account.LoadAt(dir,false).Password==old.Password,"pending leaves approved active");Check(Account.LoadAt(dir,true).Password==pending.Password,"pending survives new load after simulated offline failure");
   Check(!File.ReadAllText(cp).Contains(old.Password)&&!File.ReadAllText(Path.Combine(dir,"connection.pending.xml")).Contains(pending.Password),"no plaintext in XML");
   pending.SaveAt(dir,false);Check(Account.LoadAt(dir,false).Password==pending.Password,"verified promotion persisted");Check(Account.LoadAt(dir,true)==null,"pending removed on promotion");
   Account.ClearAt(dir);Check(Account.LoadAt(dir,false)==null&&Account.LoadAt(dir,true)==null,"explicit clear");
   old.SaveAt(dir,true);Check(Account.LoadAt(dir,false)==null&&Account.LoadAt(dir,true).Password==old.Password,"first offline submitted password remembered, not verified");
   Account.ClearAt(dir);Check(Account.LoadAt(dir,true)==null,"explicit clear pending");
   Console.WriteLine(checks+" isolated DPAPI credential migration/pending/reuse/clear checks passed");return 0;
  }finally{Account.ClearAt(dir);Directory.Delete(dir);}
 }
}
