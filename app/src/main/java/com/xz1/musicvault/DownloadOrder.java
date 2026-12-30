package com.xz1.musicvault;
import java.util.*;
import java.util.regex.*;
/** Read-only ordinal: derived from the original file name, not a display title or remote folder. */
final class DownloadOrder {
 static final int DOWNLOAD=0,TITLE=1,ARTIST=2,RECENT=3;
 static final String[] LABELS={"下载顺序","曲名","歌手 / 专辑","最近收听"};
 static final Pattern BRACKET=Pattern.compile("^\\s*[\\[（(【]\\s*([0-9]{1,6})\\s*[\\]）)】]\\s*[-–—－._、，,．]?\\s*(\\S.*)$");
 static final Pattern PUNCT=Pattern.compile("^\\s*([0-9]{1,6})\\s*([.．、_，,）)])(\\s*)(\\S.*)$");
 static final Pattern DASH=Pattern.compile("^\\s*([0-9]{1,6})(?:\\s*[-–—－]\\s+|\\s+[-–—－]\\s*)(\\S.*)$");
 static final Pattern COMPACT=Pattern.compile("^\\s*([0-9]{1,3})[-–—－]([^0-9\\s].*)$");
 static final Pattern SPACE=Pattern.compile("^\\s*([0-9]{1,3})\\s+(\\S.*)$");
 static final Pattern JOINED=Pattern.compile("^\\s*([0-9]{1,3})([\\u3400-\\u9fff].*)$");
 static final Pattern ARTIST_SEPARATOR=Pattern.compile("\\s+[-–—－]\\s+|[—－]");
 static final Pattern ONLY_NUMERIC=Pattern.compile("[\\p{Nd}\\p{Punct}，、．\\s]+");
 static final class Prefix{final int number;final boolean explicit;final String rest;Prefix(int n,boolean e,String r){number=n;explicit=e;rest=r;}}
 static final Prefix NONE=new Prefix(-1,false,"");
 static String norm(String value){return value==null?"":value.trim();}
 static int mode(int value){return value>=DOWNLOAD&&value<=RECENT?value:DOWNLOAD;}
 static String stem(String filename){String value=norm(filename);int dot=value.lastIndexOf('.');if(dot>0){String e=value.substring(dot+1).toLowerCase(Locale.ROOT);if(Arrays.asList("mp3","flac","wav","wave","m4a","aac","ogg","opus","wma","ape","alac","aiff","aif","wv","dsf","dff","mka","amr").contains(e))value=value.substring(0,dot).trim();}
  Matcher m=ARTIST_SEPARATOR.matcher(value);int start=-1,end=-1;while(m.find()){start=m.start();end=m.end();}
  if(start<0&&value.indexOf('-')==value.lastIndexOf('-')){start=value.indexOf('-');end=start+1;}
  if(start>0&&end<value.length())return value.substring(0,start).trim();return value;
 }
 static Prefix make(String n,String rest,boolean explicit){String clean=rest.trim();if(clean.isEmpty())return NONE;try{int value=Integer.parseInt(n);return value>0?new Prefix(value,explicit,clean):NONE;}catch(NumberFormatException e){return NONE;}}
 static Prefix parse(String filename){String text=stem(filename);if(text.isEmpty())return NONE;
  Matcher m=BRACKET.matcher(text);if(m.matches())return make(m.group(1),m.group(2),true);
  m=PUNCT.matcher(text);if(m.matches()){String sign=m.group(2),gap=m.group(3),rest=m.group(4);if(gap.isEmpty()&&Character.isDigit(rest.charAt(0))&&(sign.equals(".")||sign.equals("．")||sign.equals(",")||sign.equals("，")))return NONE;return make(m.group(1),rest,true);}
  m=DASH.matcher(text);if(m.matches())return make(m.group(1),m.group(2),true);
  m=COMPACT.matcher(text);if(m.matches())return make(m.group(1),m.group(2),false);
  m=SPACE.matcher(text);if(m.matches()&&!ONLY_NUMERIC.matcher(m.group(2)).matches())return make(m.group(1),m.group(2),false);
  m=JOINED.matcher(text);if(m.matches())return make(m.group(1),m.group(2),false);return NONE;
 }
 static int ordinal(String name,String title,boolean keepNumber){Prefix p=parse(name);if(p.number<1)return -1;
  // Explicit punctuation is a file ordinal even if the listener chooses to show it.
  // Ambiguous whitespace/joined titles can be marked as real titles via the existing override.
  if(!p.explicit&&keepNumber)return -1;return p.number;
 }
 static int compareText(String a,String b){String x=norm(a),y=norm(b);int c=String.CASE_INSENSITIVE_ORDER.compare(x,y);return c!=0?c:x.compareTo(y);}
}
