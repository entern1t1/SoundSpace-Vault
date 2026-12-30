package com.xz1.musicvault;
import android.content.*;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.security.keystore.KeyPermanentlyInvalidatedException;
import android.util.Base64;
import java.io.IOException;
import java.security.*;
import javax.crypto.*;
import javax.crypto.spec.GCMParameterSpec;
import java.nio.charset.StandardCharsets;
import okhttp3.HttpUrl;

/** Active verified and pending, explicitly entered credentials; password never stored in plaintext. */
final class CredentialsStore {
 static final String ALIAS="xz1-musicvault-webdav";
 static final String PENDING="pending_";
 static SharedPreferences prefs(Context c){return c.getSharedPreferences("dav",Context.MODE_PRIVATE);}
 static final class Saved{
  final String url,user,password;
  Saved(String u,String n,String p){url=u;user=n;password=p;}
  boolean matches(String u,String n){return user.equals(n)&&canonical(url).equals(canonical(u));}
  DavClient client(){return new DavClient(url,user,password);}
 }
 static String canonical(String raw){
  if(raw==null)return "";HttpUrl u=HttpUrl.parse(raw.trim());if(u==null||!u.isHttps()||!u.username().isEmpty()||!u.password().isEmpty()||u.fragment()!=null||u.query()!=null)return "";
  return (u.encodedPath().endsWith("/")?u:u.newBuilder().addPathSegment("").build()).toString();
 }
 private static synchronized SecretKey key(boolean create)throws Exception{
  KeyStore ks=KeyStore.getInstance("AndroidKeyStore");ks.load(null);
  if(!ks.containsAlias(ALIAS)){if(!create)throw new GeneralSecurityException("本机密钥已失效，请重新输入密码一次");KeyGenerator kg=KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES,"AndroidKeyStore");kg.init(new KeyGenParameterSpec.Builder(ALIAS,KeyProperties.PURPOSE_ENCRYPT|KeyProperties.PURPOSE_DECRYPT).setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).setUserAuthenticationRequired(false).build());kg.generateKey();}
  Key k=ks.getKey(ALIAS,null);if(!(k instanceof SecretKey))throw new GeneralSecurityException("本机密钥不可用，请重新输入密码一次");return (SecretKey)k;
 }
 static Saved active(Context c)throws Exception{return read(c,"");}
 static Saved pending(Context c)throws Exception{return read(c,PENDING);}
 static boolean hasRecord(Context c){SharedPreferences p=prefs(c);return !p.getString("url","").isEmpty()||!p.getString(PENDING+"url","").isEmpty();}
 private static Saved read(Context c,String prefix)throws Exception{
  SharedPreferences p=prefs(c);String url=p.getString(prefix+"url",""),user=p.getString(prefix+"user","");
  if(url.isEmpty())return null;String iv=p.getString(prefix+"iv",""),cipher=p.getString(prefix+"cipher","");
  if(iv.isEmpty()||cipher.isEmpty()||user.isEmpty())throw new GeneralSecurityException("原保存凭据不完整，请重新输入密码一次");
  Cipher ci=Cipher.getInstance("AES/GCM/NoPadding");ci.init(Cipher.DECRYPT_MODE,key(false),new GCMParameterSpec(128,Base64.decode(iv,Base64.NO_WRAP)));
  String pass=new String(ci.doFinal(Base64.decode(cipher,Base64.NO_WRAP)),StandardCharsets.UTF_8);if(pass.isEmpty())throw new GeneralSecurityException("原保存密码为空，请重新输入密码一次");return new Saved(url,user,pass);
 }
 private static SharedPreferences.Editor removePending(SharedPreferences.Editor e){return e.remove(PENDING+"url").remove(PENDING+"user").remove(PENDING+"iv").remove(PENDING+"cipher");}
 private static void write(Context c,Saved s,String prefix,boolean promote)throws Exception{
  if(canonical(s.url).isEmpty()||s.user.isEmpty()||s.password.isEmpty())throw new IllegalArgumentException("连接信息不完整");
  Cipher ci=Cipher.getInstance("AES/GCM/NoPadding");
  try{ci.init(Cipher.ENCRYPT_MODE,key(true));}catch(KeyPermanentlyInvalidatedException invalid){
   // Only when the system explicitly reports permanent invalidation and the user submitted a password.
   synchronized(CredentialsStore.class){KeyStore ks=KeyStore.getInstance("AndroidKeyStore");ks.load(null);ks.deleteEntry(ALIAS);}
   ci.init(Cipher.ENCRYPT_MODE,key(true));
  }
  byte[] data=ci.doFinal(s.password.getBytes(StandardCharsets.UTF_8));
  SharedPreferences.Editor e=prefs(c).edit().putString(prefix+"url",canonical(s.url)).putString(prefix+"user",s.user).putString(prefix+"iv",Base64.encodeToString(ci.getIV(),Base64.NO_WRAP)).putString(prefix+"cipher",Base64.encodeToString(data,Base64.NO_WRAP));
  if(promote)removePending(e);if(!e.commit())throw new IOException("密码未能安全保存，请检查手机存储后重试");
 }
 static void savePending(Context c,Saved s)throws Exception{write(c,s,PENDING,false);}
 static void saveActive(Context c,Saved s)throws Exception{write(c,s,"",true);}
 static void clear(Context c)throws Exception{
  if(!prefs(c).edit().clear().commit())throw new IOException("无法清除保存连接，请重试");
  // Ciphertext is already gone. Remove the private app key, where available.
  try{KeyStore ks=KeyStore.getInstance("AndroidKeyStore");ks.load(null);if(ks.containsAlias(ALIAS))ks.deleteEntry(ALIAS);}catch(Exception ignored){}
 }
}
