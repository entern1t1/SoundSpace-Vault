package com.xz1.musicvault;
import android.app.*;
import android.os.Bundle;
import android.content.*;
import android.content.res.Configuration;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;import android.net.ConnectivityManager;import android.net.Network;
import android.text.InputType;
import android.view.*;
import android.widget.*;
import okhttp3.HttpUrl;
import java.io.*;
import java.util.*;
import java.util.concurrent.*;

public class MainActivity extends Activity {
 static final int PICK=71,SAVE=72,DOWNLOAD_TREE=73;
 static final String DEFAULT_URL="https://app.koofr.net/dav/Koofr/Music/";
 final ExecutorService io=Executors.newSingleThreadExecutor();
 final List<MusicMeta.Track> queue=new ArrayList<>();
 List<DavClient.Item> rows=new ArrayList<>();
 DavClient dav;HttpUrl current;CredentialsStore.Saved activeProfile,pendingProfile,currentProfile;boolean usingPending=false,reconnectNeeded=false,credentialUnreadable=false;ConnectivityManager networkManager;ConnectivityManager.NetworkCallback networkCallback;DavClient.Item pendingDownload;String problem="",log="",query="";
 int tab=0;boolean busy=false,dark;int paper,surface,card,ink,muted,accent,blue;
 LinearLayout root,header,body,navigation;TextView status;ProgressBar progress; TextView batchStatus;ProgressBar batchProgress;BatchEngine.Control bulkControl;BatchPlan scanned,retryPlan;Uri retryTree;int batchDone=0,batchTotal=0;long lastProgress=0;
 interface Work<T>{T run() throws Exception;}
 interface Done<T>{void done(T value);}
 int dp(float n){return Math.round(n*getResources().getDisplayMetrics().density);}
 @Override public void onCreate(Bundle state){super.onCreate(state);
  dark=(getResources().getConfiguration().uiMode&Configuration.UI_MODE_NIGHT_MASK)==Configuration.UI_MODE_NIGHT_YES;
  paper=dark?0xff181b20:0xffeff3f4;card=dark?0xff252a30:0xffffffff;surface=dark?0xff333942:0xffdce6e8;ink=dark?0xfff0f2f4:0xff162930;muted=dark?0xffa8b2bc:0xff576a72;accent=dark?0xff9ad7d4:0xff256f75;blue=dark?0xff255e63:0xff256f75;
  getWindow().setStatusBarColor(paper);getWindow().setNavigationBarColor(paper);getWindow().getDecorView().setSystemUiVisibility(dark?0:View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
  restoreCredentials();
  render();registerReconnect();if(dav!=null)reload();
 }
 LinearLayout col(){LinearLayout x=new LinearLayout(this);x.setOrientation(LinearLayout.VERTICAL);return x;}
 LinearLayout row(){LinearLayout x=new LinearLayout(this);x.setGravity(Gravity.CENTER_VERTICAL);return x;}
 TextView text(String s,int sp,int color){TextView v=new TextView(this);v.setText(s);v.setTextSize(sp);v.setTextColor(color);return v;}
 TextView bold(String s,int sp,int color){TextView v=text(s,sp,color);v.setTypeface(null,Typeface.BOLD);return v;}
 GradientDrawable bg(int color,int radius){GradientDrawable g=new GradientDrawable();g.setColor(color);g.setCornerRadius(dp(radius));return g;}
 LinearLayout.LayoutParams weight(){return new LinearLayout.LayoutParams(0,-2,1);}
 TextView pill(String s,int fill,int color,Runnable fn){TextView v=bold(s,14,color);v.setGravity(Gravity.CENTER);v.setPadding(dp(13),dp(10),dp(13),dp(10));v.setMinHeight(dp(44));v.setBackground(bg(fill,26));v.setOnClickListener(w->{if(!busy)fn.run();});return v;}
 LinearLayout panel(){LinearLayout l=col();l.setBackground(bg(card,26));l.setPadding(dp(15),dp(15),dp(15),dp(15));return l;}
 void addPanel(LinearLayout parent,LinearLayout panel){LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);p.bottomMargin=dp(12);parent.addView(panel,p);}
 LinearLayout section(String title){LinearLayout l=panel();l.addView(bold(title,17,accent));return l;}
 void subtitle(LinearLayout l,String s){TextView v=text(s,13,muted);v.setPadding(0,dp(6),0,dp(6));l.addView(v);}
 void toast(String s){Toast.makeText(this,s,Toast.LENGTH_SHORT).show();}
 String error(Exception e){return e instanceof DavClient.HttpStatusException?e.getMessage():e instanceof java.net.SocketTimeoutException?"连接超时":e instanceof java.net.UnknownHostException?"无法连接服务器":e instanceof IllegalArgumentException?e.getMessage():e instanceof IOException?e.getMessage():"操作失败";}
 <T> void job(String msg,Work<T> work,Done<T> done){
  if(busy)return;busy=true;log=msg;problem="";render();
  io.execute(()->{try{T value=work.run();runOnUiThread(()->{if(isFinishing())return;busy=false;log="";done.done(value);render();});}
   catch(Exception e){runOnUiThread(()->{if(isFinishing())return;busy=false;log="";problem=error(e);if(problem==null)problem="操作失败";render();});}});
 }
 void switchTab(int t){if(!busy){tab=t;problem="";render();}}
 void render(){
  root=col();root.setBackground(bg(paper,0));root.setPadding(dp(16),dp(10),dp(16),dp(8));
  header=row();LinearLayout title=col();title.addView(text("MUSIC VAULT",11,accent));title.addView(bold(tab==0?"曲间云库":tab==1?"导入队列":"设置",29,ink));header.addView(title,weight());if(tab==0&&dav!=null)header.addView(pill("刷新",surface,accent,this::reload));root.addView(header,-1,dp(68));
  batchStatus=null;batchProgress=null;
  if(busy||!problem.isEmpty()){
   LinearLayout m=panel();
   if(busy&&bulkControl!=null){
    batchStatus=text(log,13,muted);batchStatus.setMaxLines(3);m.addView(batchStatus);
    batchProgress=new ProgressBar(this,null,android.R.attr.progressBarStyleHorizontal);batchProgress.setMax(Math.max(1,batchTotal));batchProgress.setIndeterminate(batchTotal==0);batchProgress.setProgress(batchDone);m.addView(batchProgress,-1,dp(6));
    TextView cancel=bold("取消下载任务",14,accent);cancel.setGravity(Gravity.CENTER);cancel.setPadding(dp(10),dp(9),dp(10),dp(9));cancel.setBackground(bg(surface,20));cancel.setOnClickListener(v->cancelBulk());LinearLayout.LayoutParams cp=new LinearLayout.LayoutParams(-1,dp(42));cp.topMargin=dp(8);m.addView(cancel,cp);
   }else{
    m.addView(text(busy?log:problem,13,busy?muted:0xffdd6556));if(busy){ProgressBar p=new ProgressBar(this,null,android.R.attr.progressBarStyleHorizontal);p.setIndeterminate(true);m.addView(p,-1,dp(5));}
   }
   addPanel(root,m);
  }  ScrollView scroll=new ScrollView(this);scroll.setFillViewport(false);scroll.setClipToPadding(false);
  body=col();body.setPadding(0,0,0,dp(10));scroll.addView(body);root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
  if(tab==0)cloud();else if(tab==1)imports();else settings();
  navigation=row();navigation.setPadding(dp(4),dp(4),dp(4),dp(4));navigation.setBackground(bg(card,36));String[] names={"云库","导入","设置"};for(int i=0;i<3;i++){final int n=i;TextView v=pill(names[i],i==tab?blue:card,i==tab?0xfff8ffff:muted,()->switchTab(n));navigation.addView(v,new LinearLayout.LayoutParams(0,dp(48),1));}
  LinearLayout navRow=row();navRow.addView(navigation,new LinearLayout.LayoutParams(0,dp(56),1));TextView plus=pill("+",blue,0xfff8ffff,this::pick);plus.setTextSize(27);LinearLayout.LayoutParams pp=new LinearLayout.LayoutParams(dp(56),dp(56));pp.leftMargin=dp(9);navRow.addView(plus,pp);root.addView(navRow,-1,dp(60));setContentView(root);
 }
 void restoreCredentials(){
  try{activeProfile=CredentialsStore.active(this);}catch(Exception e){credentialUnreadable=true;}
  try{pendingProfile=CredentialsStore.pending(this);}catch(Exception e){credentialUnreadable=true;}
  currentProfile=activeProfile!=null?activeProfile:pendingProfile;usingPending=activeProfile==null&&pendingProfile!=null;
  if(currentProfile!=null)try{dav=currentProfile.client();current=dav.ROOT;}catch(Exception e){credentialUnreadable=true;dav=null;}
  if(credentialUnreadable&&dav==null)problem="原保存密码无法解密；重新输入并保存一次即可。";
 }
 void registerReconnect(){
  try{networkManager=(ConnectivityManager)getSystemService(CONNECTIVITY_SERVICE);if(networkManager==null)return;
   networkCallback=new ConnectivityManager.NetworkCallback(){
    @Override public void onAvailable(Network n){runOnUiThread(()->{if(!isFinishing()&&!isDestroyed()&&reconnectNeeded&&dav!=null&&!busy)reload();});}
    @Override public void onLost(Network n){runOnUiThread(()->{if(dav!=null)reconnectNeeded=true;});}
   };networkManager.registerDefaultNetworkCallback(networkCallback);
  }catch(Exception ignored){}
 }
 boolean authError(Exception e){return e instanceof DavClient.HttpStatusException&&(((DavClient.HttpStatusException)e).status==401||((DavClient.HttpStatusException)e).status==403);}
 boolean transientError(Exception e){if(e instanceof DavClient.HttpStatusException){int code=((DavClient.HttpStatusException)e).status;return code==408||code==429||code>=500;}return e instanceof IOException;}
 static final class Connected{
  final List<DavClient.Item> list; final Exception failure; final boolean verifiedSaved;
  Connected(List<DavClient.Item> l,Exception f,boolean s){list=l;failure=f;verifiedSaved=s;}
 }
 void reload(){
  if(dav==null){switchTab(2);return;}DavClient d=dav;HttpUrl dir=current==null?d.ROOT:current;boolean promote=usingPending;CredentialsStore.Saved profile=currentProfile;reconnectNeeded=false;
  job("正在读取曲库…",()->{
   try{
    List<DavClient.Item> result=d.list(dir);boolean saved=true;
    if(promote&&profile!=null)try{CredentialsStore.saveActive(this,profile);}catch(Exception e){saved=false;}
    return new Connected(result,null,saved);
   }catch(Exception e){return new Connected(null,e,false);}
  },result->{
   if(result.failure!=null){reconnectNeeded=transientError(result.failure);problem=authError(result.failure)?"服务器拒绝了已保存密码，请在设置中修改；不会自动清除。":"曲库暂时无法连接，已保存的密码仍保留，可刷新重试："+error(result.failure);return;}
   current=dir;rows=result.list;reconnectNeeded=false;
   if(promote&&result.verifiedSaved){activeProfile=profile;pendingProfile=null;usingPending=false;credentialUnreadable=false;}
   else if(promote)problem="连接成功，待验证凭据仍已加密保存；请稍后再次刷新完成确认。";
  });
 } void openDirectory(HttpUrl directory){DavClient d=dav;job("正在打开目录…",()->d.list(directory),result->{current=directory;rows=result;query="";});}
 String path(){if(dav==null||current==null)return "";List<String> base=dav.ROOT.pathSegments(),now=current.pathSegments();ArrayList<String> parts=new ArrayList<>();for(int i=base.size()-1;i<now.size();i++)if(!now.get(i).isEmpty())parts.add(now.get(i));return parts.isEmpty()?"音乐库":String.join(" / ",parts);}
 void cloud(){
  if(dav==null){LinearLayout hero=section("你的私人音乐收藏");subtitle(hero,"连接 WebDAV 后，上传的歌曲会按专辑歌手 / 专辑自动整理。鼠音直接读取同一目录。");hero.addView(pill("连接云端",blue,0xffffffff,()->switchTab(2)));addPanel(body,hero);return;}
  if(usingPending){LinearLayout wait=section("连接尚未验证");subtitle(wait,"密码已在本机加密暂存。网络恢复后会自动重试；也可刷新或进入设置确认。未验证前不执行上传、下载或删除。");wait.addView(pill("重试连接",blue,0xffffffff,this::reload));wait.addView(pill("连接设置",surface,accent,()->switchTab(2)));addPanel(body,wait);return;}
  LinearLayout crumb=section(path());int folders=0,tracks=0;for(DavClient.Item i:rows){if(i.folder)folders++;else tracks++;}subtitle(crumb,folders+" 个目录 · "+tracks+" 首歌曲 · 当前目录");if(current!=null&&!dav.samePath(current,dav.ROOT))crumb.addView(pill("‹ 上一级",surface,accent,()->openDirectory(dav.parent(current))));addPanel(body,crumb);LinearLayout bulk=section("整库下载");subtitle(bulk,"按原文件名的数字编号全局排序，保存全部歌曲及对应歌词、译文和封面，不转码。");bulk.addView(pill("一键下载全部歌曲",blue,0xffffffff,this::scanDownload));if(retryPlan!=null&&!retryPlan.files.isEmpty())bulk.addView(pill("重试未完成 "+retryPlan.files.size()+" 个文件",surface,accent,this::retryDownload));addPanel(body,bulk);
  if(rows.isEmpty()){LinearLayout empty=section("这里还没有音乐");subtitle(empty,"导入本地音乐，由曲间云库创建歌手和专辑目录。");empty.addView(pill("导入歌曲",blue,0xffffffff,this::pick));addPanel(body,empty);return;}
  for(DavClient.Item i:rows){LinearLayout item=panel();LinearLayout r=row();TextView symbol=bold(i.folder?"▤":"♪",23,accent);symbol.setGravity(Gravity.CENTER);symbol.setBackground(bg(surface,15));r.addView(symbol,dp(45),dp(45));LinearLayout meta=col();meta.setPadding(dp(12),0,dp(6),0);TextView name=bold(i.name,15,ink);name.setMaxLines(2);meta.addView(name);meta.addView(text(i.folder?"专辑或歌手目录":"音频文件",12,muted));r.addView(meta,weight());r.addView(text(i.folder?"›":"⋯",22,muted));item.addView(r);item.setOnClickListener(v->{if(!busy){if(i.folder)openDirectory(i.url);else fileMenu(i);}});item.setOnLongClickListener(v->{if(!busy&&!i.folder)fileMenu(i);return true;});addPanel(body,item);}
 }
 void fileMenu(DavClient.Item item){
  new AlertDialog.Builder(this).setTitle(item.name).setItems(new String[]{"下载原文件","删除云端文件"},(dialog,which)->{if(which==0){pendingDownload=item;Intent intent=new Intent(Intent.ACTION_CREATE_DOCUMENT);intent.setType("application/octet-stream");intent.addCategory(Intent.CATEGORY_OPENABLE);intent.putExtra(Intent.EXTRA_TITLE,item.name);startActivityForResult(intent,SAVE);}else new AlertDialog.Builder(this).setTitle("从云端删除？").setMessage(item.name+" 将从云端曲库删除，鼠音刷新后不再显示。本地原文件不受影响。").setNegativeButton("取消",null).setPositiveButton("删除",(d,w)->{DavClient client=dav;HttpUrl dir=current;job("正在删除指定歌曲…",()->{client.delete(item);return client.list(dir);},result->{rows=result;toast("云端文件已删除");});}).show();}).show();
 }
 EditText field(String hint,String val,int type){EditText v=new EditText(this);v.setTextColor(ink);v.setHintTextColor(muted);v.setTextSize(14);v.setSingleLine(true);v.setInputType(type);v.setHint(hint);v.setText(val);v.setPadding(dp(14),dp(10),dp(14),dp(10));v.setBackground(bg(surface,16));LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,dp(49));p.topMargin=dp(9);v.setLayoutParams(p);return v;}
 String draftUrl="",draftUser="";
 CredentialsStore.Saved reusable(String url,String user){
  if(activeProfile!=null&&activeProfile.matches(url,user))return activeProfile;
  if(pendingProfile!=null&&pendingProfile.matches(url,user))return pendingProfile;
  return null;
 }
 void clearConnection(){
  if(!CredentialsStore.hasRecord(this)&&dav==null){toast("没有保存的连接");return;}
  new AlertDialog.Builder(this).setTitle("清除本机保存的 WebDAV？").setMessage("清除后需重新输入密码；不会删除云端音乐、本地文件或导入队列。").setNegativeButton("取消",null).setPositiveButton("清除",(d,w)->{
   job("正在清除保存连接…",()->{CredentialsStore.clear(this);return true;},v->{activeProfile=pendingProfile=currentProfile=null;dav=null;current=null;rows=new ArrayList<>();retryPlan=null;retryTree=null;scanned=null;usingPending=false;reconnectNeeded=false;credentialUnreadable=false;draftUrl="";draftUser="";tab=2;toast("已清除本机连接");});
  }).show();
 }
 void settings(){
  LinearLayout l=section("WebDAV 云端存储");subtitle(l,"使用与曲间相同的 Koofr 音乐目录。支持其他 HTTPS WebDAV 服务；不读取或修改书库。");
  android.content.SharedPreferences p=CredentialsStore.prefs(this);
  String defaultUrl=activeProfile!=null?activeProfile.url:pendingProfile!=null?pendingProfile.url:p.getString("url",p.getString(CredentialsStore.PENDING+"url",DEFAULT_URL));
  String defaultUser=activeProfile!=null?activeProfile.user:pendingProfile!=null?pendingProfile.user:p.getString("user",p.getString(CredentialsStore.PENDING+"user",""));
  EditText url=field("音乐库完整 HTTPS 地址",draftUrl.isEmpty()?defaultUrl:draftUrl,InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_URI);
  EditText user=field("账户 / 邮箱",draftUser.isEmpty()?defaultUser:draftUser,InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS);
  TextView hint=text("",13,accent);hint.setPadding(0,dp(7),0,dp(6));
  EditText password=field("WebDAV 应用专用密码","",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);
  password.setSaveEnabled(false);password.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
  Runnable updateHint=()->{CredentialsStore.Saved saved=reusable(url.getText().toString().trim(),user.getText().toString().trim());if(saved!=null){password.setHint("留空，使用已保存密码");hint.setText(saved==pendingProfile?"密码已加密暂存，等待验证；留空可重试。":"密码已加密保存；同一地址和账号留空即使用原密码。");}else{password.setHint("请输入应用专用密码");hint.setText(credentialUnreadable?"原密码不可恢复，重新输入一次即可。":"修改地址或账号时必须重新输入密码，旧密码不会发送到不同地址。");}};
  android.text.TextWatcher watch=new android.text.TextWatcher(){public void beforeTextChanged(CharSequence x,int a,int b,int c){}public void onTextChanged(CharSequence x,int a,int b,int c){updateHint.run();}public void afterTextChanged(android.text.Editable e){}};
  url.addTextChangedListener(watch);user.addTextChangedListener(watch);l.addView(url);l.addView(user);l.addView(password);l.addView(hint);updateHint.run();
  subtitle(l,"密码仅保存在本机 Android Keystore 加密存储。新增连接时若音乐目录不存在，可创建该目录；网络失败不会清除原有密码。");
  l.addView(pill("连接并保存",blue,0xffffffff,()->{
   draftUrl=url.getText().toString().trim();draftUser=user.getText().toString().trim();String pw=password.getText().toString();CredentialsStore.Saved reuse=reusable(draftUrl,draftUser);
   if(pw.isEmpty()&&reuse!=null)pw=reuse.password;
   if(draftUser.isEmpty()||pw.isEmpty()){toast("请填写账号和应用专用密码");return;}
   String clean=CredentialsStore.canonical(draftUrl);if(clean.isEmpty()){toast("请输入有效 HTTPS 曲库完整地址");return;}
   final CredentialsStore.Saved submitted=new CredentialsStore.Saved(clean,draftUser,pw);final DavClient candidate;
   try{candidate=submitted.client();}catch(Exception e){toast(error(e));return;}
   boolean sameActive=activeProfile!=null&&activeProfile.matches(clean,draftUser)&&activeProfile.password.equals(pw);
   final boolean stage=!sameActive;password.setText("");
   job("正在加密保存并测试 WebDAV…",()->{
    if(stage)CredentialsStore.savePending(this,submitted);
    try{candidate.connect(true);List<DavClient.Item> list=candidate.list(candidate.ROOT);
     CredentialsStore.saveActive(this,submitted);return new Connected(list,null,true);
    }catch(Exception e){return new Connected(null,e,false);}
   },result->{
    if(result.failure!=null){
     if(stage)pendingProfile=submitted;
     if(activeProfile==null&&!authError(result.failure)){dav=candidate;current=candidate.ROOT;currentProfile=submitted;usingPending=true;rows=new ArrayList<>();reconnectNeeded=transientError(result.failure);}
     else if(activeProfile!=null&&sameActive)reconnectNeeded=transientError(result.failure);
     problem=(authError(result.failure)?"服务器拒绝密码，请改正。":error(result.failure)+"；可稍后重试。")+(stage?" 本机已加密暂存这次提交；原已验证连接未被替换。":" 已保存密码未清除。");
     return;
    }
    if(dav==null||!dav.ROOT.equals(candidate.ROOT)){retryPlan=null;retryTree=null;scanned=null;}
    activeProfile=currentProfile=submitted;pendingProfile=null;usingPending=false;credentialUnreadable=false;reconnectNeeded=false;dav=candidate;current=candidate.ROOT;rows=result.list;draftUrl="";draftUser="";tab=0;toast("曲库连接成功，密码已加密保存");
   });
  }));
  if(CredentialsStore.hasRecord(this)||dav!=null)l.addView(pill("清除本机保存的连接",surface,muted,this::clearConnection));
  if(dav!=null)subtitle(l,"当前目录："+dav.ROOT.toString()+(usingPending?"（待验证）":""));addPanel(body,l);
  LinearLayout about=section("文件规则");subtitle(about,"保留原始音质、扩展名和内嵌标签；识别专辑歌手与专辑并建立目录。找不到标签时使用待分类路径。上传前可修改分类和文件名，不覆盖同名文件。");subtitle(about,"曲间云库 1.0.2 · 一键整库下载");addPanel(body,about);
 } void pick(){Intent intent=new Intent(Intent.ACTION_OPEN_DOCUMENT);intent.addCategory(Intent.CATEGORY_OPENABLE);intent.setType("audio/*");intent.putExtra(Intent.EXTRA_ALLOW_MULTIPLE,true);try{startActivityForResult(intent,PICK);}catch(Exception e){toast("无法打开文件选择器");}}
 @Override protected void onActivityResult(int code,int result,Intent data){super.onActivityResult(code,result,data);if(result!=RESULT_OK||data==null){if(code==DOWNLOAD_TREE)scanned=null;return;}
  if(code==DOWNLOAD_TREE){Uri tree=data.getData();BatchPlan plan=scanned;scanned=null;if(tree==null||plan==null||dav==null)return;try{int flags=data.getFlags()&(Intent.FLAG_GRANT_READ_URI_PERMISSION|Intent.FLAG_GRANT_WRITE_URI_PERMISSION);getContentResolver().takePersistableUriPermission(tree,flags);}catch(Exception ignored){}confirmDestination(plan,tree);return;}
  if(code==PICK){ArrayList<Uri> uris=new ArrayList<>();if(data.getClipData()!=null){for(int i=0;i<data.getClipData().getItemCount();i++)uris.add(data.getClipData().getItemAt(i).getUri());}else if(data.getData()!=null)uris.add(data.getData());if(uris.isEmpty())return;tab=1;for(Uri u:uris){try{getContentResolver().takePersistableUriPermission(u,Intent.FLAG_GRANT_READ_URI_PERMISSION);}catch(Exception ignored){}}
   job("正在读取歌曲标签…",()->{ArrayList<MusicMeta.Track> values=new ArrayList<>();int bad=0;HashSet<Uri> seen=new HashSet<>();for(MusicMeta.Track t:queue)seen.add(t.uri);for(Uri u:uris){if(!seen.add(u))continue;try{values.add(MusicMeta.read(this,u));}catch(Exception e){bad++;}}return new ImportResult(values,bad);},r->{queue.addAll(r.tracks);if(r.skipped>0)problem=r.skipped+" 个文件无法识别或超限，已跳过。";});
  }else if(code==SAVE&&pendingDownload!=null&&data.getData()!=null){Uri destination=data.getData();DavClient.Item item=pendingDownload;pendingDownload=null;DavClient client=dav;job("正在下载原始音频…",()->{try(OutputStream out=getContentResolver().openOutputStream(destination,"w")){if(out==null)throw new IOException("无法写入所选位置");client.download(item,out);}return true;},unused->toast("原始文件已保存"));}
 }
 static String size(long bytes){if(bytes<0)return "未知";if(bytes<1024)return bytes+" B";double b=bytes;String[] units={"B","KiB","MiB","GiB","TiB"};int i=0;while(b>=1024&&i<units.length-1){b/=1024;i++;}return String.format(Locale.ROOT,"%.1f %s",b,units[i]);}
 String summary(BatchPlan plan){return plan.songs+" 首歌曲 · "+(plan.files.size()-plan.songs)+" 个歌词/封面等附件 · "+plan.files.size()+" 个文件\n预计空间："+size(plan.knownBytes)+(plan.unknown>0?" + "+plan.unknown+" 个未知大小文件":"");}
 void cancelBulk(){BatchEngine.Control c=bulkControl;if(c==null)return;c.cancel();log="正在安全取消…";if(batchStatus!=null)batchStatus.setText(log);}
 void batchUpdate(BatchEngine.Control ctl,String message,int done,int total){
  if(ctl!=bulkControl||isFinishing()||isDestroyed())return;
  if(!ctl.cancelled())log=message;batchDone=done;batchTotal=total;
  if(batchStatus!=null)batchStatus.setText(log);
  if(batchProgress!=null){batchProgress.setIndeterminate(total<=0);if(total>0){batchProgress.setMax(total);batchProgress.setProgress(done);}}
 }
 void finishBulk(BatchEngine.Control ctl){if(ctl!=bulkControl)return;busy=false;bulkControl=null;log="";batchDone=batchTotal=0;}
 void scanDownload(){
  if(dav==null||usingPending){toast("请先验证云端连接");switchTab(2);return;}if(busy)return;
  final DavClient client=dav;final BatchEngine.Control ctl=new BatchEngine.Control();bulkControl=ctl;busy=true;log="正在扫描当前连接的整个音乐库…";problem="";batchDone=batchTotal=0;lastProgress=0;render();
  io.execute(()->{
   try{BatchPlan plan=client.scanAll(ctl,(dirs,songs,files)->runOnUiThread(()->batchUpdate(ctl,"扫描曲库中：已检查 "+dirs+" 个目录，找到 "+songs+" 首歌曲",0,0)));
    runOnUiThread(()->{if(isFinishing()||isDestroyed()||ctl!=bulkControl)return;finishBulk(ctl);render();if(ctl.cancelled()){toast("已取消扫描");return;}if(plan.songs==0){toast("云端曲库暂无歌曲");return;}new AlertDialog.Builder(this).setTitle("下载整个音乐库？").setMessage(summary(plan)+"\n\n按原文件名编号跨目录排序；无编号排在最后。保留分类与原名，同名本地文件不覆盖。\n请选择手机保存文件夹。").setNegativeButton("取消",null).setPositiveButton("选择文件夹",(d,w)->chooseTree(plan)).show();});
   }catch(Exception e){runOnUiThread(()->{if(isFinishing()||isDestroyed()||ctl!=bulkControl)return;finishBulk(ctl);if(!ctl.cancelled())problem="扫描失败："+error(e)+"；可重新扫描。";render();if(ctl.cancelled())toast("已取消扫描");});}
  });
 }
 void chooseTree(BatchPlan plan){
  scanned=plan;Intent intent=new Intent(Intent.ACTION_OPEN_DOCUMENT_TREE);intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION|Intent.FLAG_GRANT_WRITE_URI_PERMISSION|Intent.FLAG_GRANT_PERSISTABLE_URI_PERMISSION|Intent.FLAG_GRANT_PREFIX_URI_PERMISSION);
  try{startActivityForResult(intent,DOWNLOAD_TREE);}catch(Exception e){scanned=null;toast("无法打开系统文件夹选择器");}
 }
 void confirmDestination(BatchPlan plan,Uri tree){
  // Root-space lookup can be unavailable for some providers; avoid blocking the UI.
  job("正在检查所选文件夹…",()->{new SafTarget(getContentResolver(),tree);return SafTarget.available(getContentResolver(),tree);},available->{
   String remaining=available>=0?size(available):"存储提供方未报告可用空间";
   String warning=available>=0&&available<plan.knownBytes?"\n注意：目标可用空间少于整个曲库估算大小。已有同名文件会跳过；空间不足的失败项可重试。":"";
   new AlertDialog.Builder(this).setTitle("开始下载？").setMessage(summary(plan)+"\n目标："+SafTarget.folderName(tree)+"\n可用空间："+remaining+warning+"\n\n建议使用手机内部存储；请保持应用运行，可随时取消。").setNegativeButton("取消",null).setPositiveButton("开始下载",(d,w)->executeDownload(plan,tree)).show();
  });
 }
 void retryDownload(){
  if(retryPlan==null||retryPlan.files.isEmpty())return;BatchPlan plan=retryPlan;Uri tree=retryTree;
  if(tree==null){chooseTree(plan);return;}
  new AlertDialog.Builder(this).setTitle("重试未完成的文件").setMessage(summary(plan)+"\n可在原文件夹重试，也可以重新选择其他文件夹。").setNegativeButton("取消",null).setNeutralButton("选择其他文件夹",(d,w)->chooseTree(plan)).setPositiveButton("原文件夹重试",(d,w)->confirmDestination(plan,tree)).show();
 }
 void executeDownload(BatchPlan plan,Uri tree){
  if(busy||dav==null)return;final DavClient client=dav;final BatchEngine.Control ctl=new BatchEngine.Control();bulkControl=ctl;busy=true;problem="";log="正在准备下载…";batchDone=0;batchTotal=plan.files.size();lastProgress=0;render();
  io.execute(()->{
   try{SafTarget target=new SafTarget(getContentResolver(),tree);
    BatchEngine.Result r=BatchEngine.run(plan,client::downloadBatch,target,ctl,(done,total,bytes,entry,stage)->{
     long now=android.os.SystemClock.elapsedRealtime();if(done<total&&now-lastProgress<180&&!stage.equals("失败，可重试"))return;lastProgress=now;
     String text=stage+" · "+done+"/"+total+" 个文件 · 本次写入 "+size(bytes)+"\n"+entry.path;
     runOnUiThread(()->batchUpdate(ctl,text,done,total));
    });
    runOnUiThread(()->{if(isFinishing()||isDestroyed()||ctl!=bulkControl)return;finishBulk(ctl);retryPlan=r.retry.isEmpty()?null:BatchPlan.retry(r.retry);retryTree=retryPlan==null?null:tree;
     String s=(r.cancelled?"已取消":"整库下载完成")+"：保存 "+r.saved+" · 跳过 "+r.skipped+" · 失败 "+r.failed+(retryPlan!=null?" · 待重试 "+retryPlan.files.size():"");
     problem=retryPlan!=null?s+"。失败内容可点“重试未完成”。":"";render();
     String detailed=s+(r.errors.isEmpty()?"":"\n\n"+String.join("\n",r.errors));new AlertDialog.Builder(this).setTitle(r.cancelled?"下载已取消":"下载结果").setMessage(detailed).setPositiveButton("完成",null).show();
    });
   }catch(Exception e){runOnUiThread(()->{if(isFinishing()||isDestroyed()||ctl!=bulkControl)return;finishBulk(ctl);retryPlan=plan;retryTree=tree;problem="无法完成下载："+error(e)+"；可以重试。";render();});}
  });
 } static class ImportResult{final List<MusicMeta.Track> tracks;final int skipped;ImportResult(List<MusicMeta.Track> t,int n){tracks=t;skipped=n;}}
 void imports(){
  LinearLayout summary=section(queue.size()+" 首待管理歌曲");int pending=0;for(MusicMeta.Track t:queue)if(!t.status.equals("已上传"))pending++;subtitle(summary,"预览分类后再上传；本地文件不会被修改或删除。");LinearLayout actions=row();actions.addView(pill("选择歌曲",surface,accent,this::pick),new LinearLayout.LayoutParams(0,dp(46),1));LinearLayout.LayoutParams right=new LinearLayout.LayoutParams(0,dp(46),1);right.leftMargin=dp(8);actions.addView(pill("上传 "+pending+" 首",blue,0xffffffff,this::confirmUpload),right);summary.addView(actions);if(!queue.isEmpty())summary.addView(pill("清除已上传记录",card,muted,()->{queue.removeIf(t->t.status.equals("已上传"));render();}));addPanel(body,summary);
  if(queue.isEmpty()){LinearLayout empty=section("从本地导入");subtitle(empty,"支持 MP3、FLAC、M4A、WAV、OGG、OPUS 等；可一次选择多首。");addPanel(body,empty);return;}
  for(MusicMeta.Track t:queue){LinearLayout box=panel();LinearLayout r=row();TextView symbol=bold("♪",25,accent);symbol.setGravity(Gravity.CENTER);symbol.setBackground(bg(surface,16));r.addView(symbol,dp(48),dp(48));LinearLayout details=col();details.setPadding(dp(12),0,0,0);TextView title=bold(t.title,16,ink);title.setMaxLines(2);details.addView(title);details.addView(text(t.artist+" · "+t.album,13,muted));details.addView(text(t.status,12,t.status.equals("已上传")?accent:muted));r.addView(details,weight());box.addView(r);subtitle(box,"云端路径："+t.path());if(!t.status.equals("已上传")){if(t.artist.equals(MusicMeta.UNKNOWN_ARTIST)||t.album.equals(MusicMeta.UNKNOWN_ALBUM))subtitle(box,"标签不完整，建议手动确认分类。");LinearLayout ops=row();ops.addView(pill("编辑分类",surface,accent,()->edit(t)),new LinearLayout.LayoutParams(0,dp(44),1));ops.addView(pill("移出队列",card,muted,()->{queue.remove(t);render();}),new LinearLayout.LayoutParams(0,dp(44),1));box.addView(ops);}addPanel(body,box);}
 }
 void edit(MusicMeta.Track t){LinearLayout layout=col();layout.setPadding(dp(20),dp(8),dp(20),dp(10));EditText artist=field("专辑歌手",t.artist,InputType.TYPE_CLASS_TEXT);EditText album=field("专辑",t.album,InputType.TYPE_CLASS_TEXT);EditText name=field("文件名",t.filename,InputType.TYPE_CLASS_TEXT);layout.addView(artist);layout.addView(album);layout.addView(name);
  AlertDialog dlg=new AlertDialog.Builder(this).setTitle("编辑云端分类").setView(layout).setMessage("仅修改云端路径，原始音频及其内嵌标签不变。").setNegativeButton("取消",null).setPositiveButton("保存",null).create();dlg.setOnShowListener(w->dlg.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{String a=artist.getText().toString().trim(),b=album.getText().toString().trim(),n=name.getText().toString().trim();if(!MusicMeta.validSegment(a)||!MusicMeta.validSegment(b)||!MusicMeta.audio(n)||!MusicMeta.extension(n).equalsIgnoreCase(t.ext)||!MusicMeta.safeFile(n).equalsIgnoreCase(n)){toast("请输入有效目录和原扩展名的文件名");return;}t.artist=a;t.album=b;t.filename=n;t.status="待上传";dlg.dismiss();render();}));dlg.show();
 }
 void confirmUpload(){
  if(dav==null||usingPending){toast("请先验证 WebDAV 连接");switchTab(2);return;}
  ArrayList<MusicMeta.Track> remaining=new ArrayList<>();for(MusicMeta.Track t:queue)if(!t.status.equals("已上传"))remaining.add(t);
  if(remaining.isEmpty()){toast("没有待上传的歌曲");return;}
  new AlertDialog.Builder(this).setTitle("上传 "+remaining.size()+" 首歌曲？").setMessage("将按预览的歌手 / 专辑分类上传至当前连接的音乐库，自动创建缺失目录，不覆盖已有同名文件。").setNegativeButton("取消",null).setPositiveButton("上传",(d,w)->upload(remaining)).show();
 }
 void upload(List<MusicMeta.Track> tracks){DavClient client=dav;job("正在上传原始音频文件…",()->{
  int good=0,failed=0;Map<String,HttpUrl> folders=new HashMap<>();
  for(MusicMeta.Track t:tracks){File cache=null;
   try{
    cache=File.createTempFile("track-",".tmp",getCacheDir());long bytes=0;
    try(InputStream in=getContentResolver().openInputStream(t.uri);OutputStream out=new FileOutputStream(cache)){if(in==null)throw new IOException("无法读取原文件");byte[] buf=new byte[65536];int n;while((n=in.read(buf))!=-1){bytes+=n;if(bytes>DavClient.LIMIT)throw new IOException("歌曲超过512 MiB");out.write(buf,0,n);}}
    if(bytes<=0||(t.bytes>=0&&t.bytes!=bytes))throw new IOException("文件长度不一致或为空");
    String key=t.artist+"/"+t.album;HttpUrl folder=folders.get(key);if(folder==null){folder=client.classificationFolder(t.artist,t.album);folders.put(key,folder);}
    client.upload(folder,t.filename,cache);t.status="已上传";good++;
   }catch(Exception e){t.status="失败："+error(e);failed++;}finally{if(cache!=null)cache.delete();}
  }
  List<DavClient.Item> refreshed=null;try{refreshed=client.list(client.ROOT);}catch(Exception ignored){}
  return new UploadResult(good,failed,refreshed);
 },result->{if(result.rows!=null){current=client.ROOT;rows=result.rows;}String msg="成功 "+result.good+" 首 · 失败 "+result.failed+" 首";if(result.failed>0)problem=msg+"，失败项可编辑后重试。";toast(msg);});}
 static class UploadResult{final int good,failed;final List<DavClient.Item> rows;UploadResult(int g,int f,List<DavClient.Item> r){good=g;failed=f;rows=r;}}
 @Override public void onBackPressed(){if(busy){if(bulkControl!=null)new AlertDialog.Builder(this).setTitle("取消下载任务？").setMessage("已完成文件会保留，未完成文件可重试。").setNegativeButton("继续下载",null).setPositiveButton("取消任务",(d,w)->cancelBulk()).show();else toast("操作进行中，请稍候");return;}if(tab!=0){switchTab(0);return;}if(dav!=null&&current!=null&&!dav.samePath(current,dav.ROOT)){openDirectory(dav.parent(current));return;}super.onBackPressed();}
 @Override protected void onDestroy(){if(bulkControl!=null)bulkControl.cancel();if(networkManager!=null&&networkCallback!=null)try{networkManager.unregisterNetworkCallback(networkCallback);}catch(Exception ignored){}io.shutdown();super.onDestroy();}
}
