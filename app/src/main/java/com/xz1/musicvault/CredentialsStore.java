package com.xz1.musicvault;
import android.content.*;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.Base64;
import java.security.*;
import javax.crypto.*;
import javax.crypto.spec.GCMParameterSpec;
import java.nio.charset.StandardCharsets;
final class CredentialsStore {
 static final String ALIAS="xz1-musicvault-webdav";
 static javax.crypto.SecretKey key()throws Exception{KeyStore ks=KeyStore.getInstance("AndroidKeyStore");ks.load(null);if(!ks.containsAlias(ALIAS)){KeyGenerator kg=KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES,"AndroidKeyStore");kg.init(new KeyGenParameterSpec.Builder(ALIAS,KeyProperties.PURPOSE_ENCRYPT|KeyProperties.PURPOSE_DECRYPT).setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());kg.generateKey();}return (javax.crypto.SecretKey)ks.getKey(ALIAS,null);}
 static void save(Context c,String url,String user,String password)throws Exception{Cipher ci=Cipher.getInstance("AES/GCM/NoPadding");ci.init(Cipher.ENCRYPT_MODE,key());byte[] data=ci.doFinal(password.getBytes(StandardCharsets.UTF_8));c.getSharedPreferences("dav",0).edit().putString("url",url).putString("user",user).putString("iv",Base64.encodeToString(ci.getIV(),Base64.NO_WRAP)).putString("cipher",Base64.encodeToString(data,Base64.NO_WRAP)).apply();}
 static DavClient load(Context c)throws Exception{SharedPreferences p=c.getSharedPreferences("dav",0);String url=p.getString("url","");if(url.isEmpty())return null;Cipher ci=Cipher.getInstance("AES/GCM/NoPadding");ci.init(Cipher.DECRYPT_MODE,key(),new GCMParameterSpec(128,Base64.decode(p.getString("iv",""),Base64.NO_WRAP)));String pass=new String(ci.doFinal(Base64.decode(p.getString("cipher",""),Base64.NO_WRAP)),StandardCharsets.UTF_8);return new DavClient(url,p.getString("user",""),pass);}
}
